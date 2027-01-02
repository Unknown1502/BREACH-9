using System;
using System.Collections.Generic;
using Breach.Core;
using UnityEngine;

namespace Breach.Gameplay
{
    public enum AmbushPattern
    {
        Doorway,
        Flank,
        BruiserRush,
        Crossfire,
        Reinforcement
    }

    // Difficulty and fairness of ambushes, tuned in the Inspector.
    [Serializable]
    public sealed class AmbushSettings
    {
        public bool Enabled = true;
        [Tooltip("0 picks a new sequence every run; any other value repeats exactly.")]
        public int Seed;
        [Range(0f, 1f)] public float ChancePerRoom = 0.85f;
        [Tooltip("Rooms at the start of a run that never ambush.")]
        [Min(0)] public int QuietRooms = 1;
        [Min(0f)] public float DelayMinSeconds = 2.5f;
        [Min(0f)] public float DelayMaxSeconds = 6f;
        [Min(0f)] public float CooldownSeconds = 8f;
        [Min(1)] public int MaxActiveAmbushes = 1;
        [Min(0f)] public float MinimumDistance = 5f;
        [Tooltip("A visible spawn point closer to the crosshair than this is refused.")]
        [Range(0f, 90f)] public float ViewHalfAngle = 55f;
        [Tooltip("The same limit for telegraphed doorways, and the no-reinforcement cone.")]
        [Range(0f, 90f)] public float FrontHalfAngle = 30f;
        [Tooltip("Time between an enemy appearing and it being allowed to attack.")]
        [Min(0.5f)] public float ReactionWindowSeconds = 0.9f;
        [Min(0f)] public float GiveUpSeconds = 3f;
    }

    public struct AmbushPointInfo
    {
        public Vector3 Position;
        public bool Doorway;
        // Can the camera see a character standing here?
        public bool Visible;
        public bool Reachable;
        // Not inside furniture or another character.
        public bool Clear;
    }

    public struct AmbushSpawn
    {
        public EnemyKind Kind;
        public int Point;
        // Added to the reaction window, so two arrivals never attack on the same beat.
        public float ExtraDelay;
    }

    // Where an ambush may come from. No scene access, so a seed always gives the same answer.
    public static class AmbushRules
    {
        private static readonly List<int> Candidates = new List<int>(64);

        public static float Angle(Vector3 player, Vector3 forward, Vector3 point)
        {
            Vector3 to = point - player;
            to.y = 0f;
            forward.y = 0f;
            return Vector3.Angle(forward, to);
        }

        public static bool IsAllowed(AmbushSettings settings, AmbushPattern pattern, AmbushPointInfo point,
            Vector3 player, Vector3 forward)
        {
            Vector3 to = point.Position - player;
            to.y = 0f;
            if (!point.Reachable || !point.Clear || to.magnitude < settings.MinimumDistance)
            {
                return false;
            }

            float angle = Angle(player, forward, point.Position);
            if (pattern == AmbushPattern.Reinforcement && angle < settings.FrontHalfAngle)
            {
                return false;
            }

            float limit = pattern == AmbushPattern.Doorway ? settings.FrontHalfAngle : settings.ViewHalfAngle;
            return !point.Visible || angle >= limit;
        }

        public static bool IsHard(AmbushPattern pattern)
        {
            return pattern == AmbushPattern.BruiserRush || pattern == AmbushPattern.Crossfire;
        }

        // Tries the patterns in a random order until one has somewhere to come from.
        public static bool TryPlan(AmbushSettings settings, System.Random random, IList<AmbushPointInfo> points,
            Vector3 player, Vector3 forward, IList<AmbushPattern> patterns, List<AmbushSpawn> result,
            out AmbushPattern chosen, float hardBias = 0f)
        {
            result.Clear();
            var order = new List<AmbushPattern>(patterns);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                AmbushPattern held = order[i];
                order[i] = order[j];
                order[j] = held;
            }

            // A roused house tries its hardest patterns first. Every fairness rule below still decides.
            if (hardBias > 0f && random.NextDouble() < hardBias)
            {
                int front = 0;
                for (int i = 0; i < order.Count; i++)
                {
                    if (IsHard(order[i]))
                    {
                        AmbushPattern hard = order[i];
                        order.RemoveAt(i);
                        order.Insert(front++, hard);
                    }
                }
            }

            for (int i = 0; i < order.Count; i++)
            {
                chosen = order[i];
                if (Build(settings, random, points, player, forward, chosen, result))
                {
                    return true;
                }

                result.Clear();
            }

            chosen = AmbushPattern.Reinforcement;
            return false;
        }

        private static bool Build(AmbushSettings settings, System.Random random, IList<AmbushPointInfo> points,
            Vector3 player, Vector3 forward, AmbushPattern pattern, List<AmbushSpawn> result)
        {
            Candidates.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                AmbushPointInfo point = points[i];
                if (!IsAllowed(settings, pattern, point, player, forward))
                {
                    continue;
                }

                float angle = Angle(player, forward, point.Position);
                float distance = Vector3.Distance(point.Position, player);
                bool fits = true;
                switch (pattern)
                {
                    case AmbushPattern.Doorway:
                        fits = point.Doorway;
                        break;
                    case AmbushPattern.Flank:
                        fits = angle >= 45f && angle <= 140f;
                        break;
                    case AmbushPattern.BruiserRush:
                        // Far enough to wind up, near enough to charge.
                        fits = distance <= 11f;
                        break;
                }

                if (fits)
                {
                    Candidates.Add(i);
                }
            }

            if (Candidates.Count == 0)
            {
                return false;
            }

            int first = Candidates[random.Next(Candidates.Count)];
            switch (pattern)
            {
                case AmbushPattern.Doorway:
                    result.Add(new AmbushSpawn { Kind = EnemyKind.Gunman, Point = first });
                    return true;
                case AmbushPattern.Flank:
                    result.Add(new AmbushSpawn { Kind = EnemyKind.Runner, Point = first });
                    return true;
                case AmbushPattern.BruiserRush:
                    result.Add(new AmbushSpawn { Kind = EnemyKind.Bruiser, Point = first });
                    return true;
                case AmbushPattern.Crossfire:
                    return BuildCrossfire(random, points, player, result);
                default:
                    result.Add(new AmbushSpawn { Kind = (EnemyKind)random.Next(3), Point = first });
                    if (Candidates.Count > 1 && random.Next(2) == 0)
                    {
                        int second = Candidates[random.Next(Candidates.Count)];
                        if (second != first && Vector3.Distance(points[first].Position, points[second].Position) >= 2f)
                        {
                            result.Add(new AmbushSpawn
                            {
                                Kind = (EnemyKind)random.Next(3),
                                Point = second,
                                ExtraDelay = 0.6f
                            });
                        }
                    }

                    return true;
            }
        }

        // Two directions that can both be turned to: never straight opposite each other.
        private static bool BuildCrossfire(System.Random random, IList<AmbushPointInfo> points, Vector3 player,
            List<AmbushSpawn> result)
        {
            int count = Candidates.Count;
            int start = random.Next(count);
            for (int a = 0; a < count; a++)
            {
                int first = Candidates[(start + a) % count];
                for (int b = 1; b < count; b++)
                {
                    int second = Candidates[(start + a + b) % count];
                    Vector3 one = points[first].Position - player;
                    Vector3 two = points[second].Position - player;
                    one.y = 0f;
                    two.y = 0f;
                    float apart = Vector3.Angle(one, two);
                    if (apart < 60f || apart > 150f)
                    {
                        continue;
                    }

                    result.Add(new AmbushSpawn { Kind = EnemyKind.Gunman, Point = first });
                    result.Add(new AmbushSpawn { Kind = EnemyKind.Runner, Point = second, ExtraDelay = 0.8f });
                    return true;
                }
            }

            return false;
        }
    }
}
