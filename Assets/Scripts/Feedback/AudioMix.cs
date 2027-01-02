using System;

namespace Breach.Feedback
{
    public enum AudioBus
    {
        Sfx,
        Weapons,
        BreachBass,
        Combo,
        Ambient
    }

    // Which part of the mix a sound belongs to, how much it matters and how soon it may come again.
    public static class AudioMix
    {
        public const int BusCount = 5;

        public static AudioBus BusOf(AudioCue cue)
        {
            switch (cue)
            {
                case AudioCue.Gunshot:
                case AudioCue.EnemyShot:
                case AudioCue.Reload:
                case AudioCue.ReloadClose:
                case AudioCue.ShellDrop:
                case AudioCue.Ricochet:
                    return AudioBus.Weapons;
                case AudioCue.DoorBreach:
                case AudioCue.DoorKick:
                case AudioCue.Knockout:
                    return AudioBus.BreachBass;
                case AudioCue.HostileNeutralized:
                case AudioCue.Headshot:
                case AudioCue.HitTick:
                case AudioCue.MissTick:
                case AudioCue.Penalty:
                case AudioCue.ObjectiveSecured:
                case AudioCue.ShowtimeSting:
                    return AudioBus.Combo;
                case AudioCue.Siren:
                case AudioCue.LastCallBell:
                case AudioCue.SecurityChime:
                case AudioCue.CountdownTick:
                case AudioCue.Footstep:
                    return AudioBus.Ambient;
                default:
                    return AudioBus.Sfx;
            }
        }

        // What the player has to hear to stay alive. Never turned down for anything else.
        public static bool IsWarning(AudioCue cue)
        {
            return cue == AudioCue.AimWarning || cue == AudioCue.ChargeRoar || cue == AudioCue.RunnerDash ||
                   cue == AudioCue.AmbushSting || cue == AudioCue.EnemyShot || cue == AudioCue.Hurt;
        }

        // When every voice is in use, a sound may take the place of one that matters no more than it does.
        public static int Priority(AudioCue cue)
        {
            if (IsWarning(cue))
            {
                return 3;
            }

            switch (cue)
            {
                case AudioCue.DoorBreach:
                case AudioCue.DoorKick:
                case AudioCue.Knockout:
                case AudioCue.ShowtimeSting:
                case AudioCue.LastCallBell:
                case AudioCue.Gunshot:
                    return 3;
                case AudioCue.Footstep:
                case AudioCue.ShellDrop:
                case AudioCue.Ricochet:
                case AudioCue.Impact:
                case AudioCue.PropImpact:
                case AudioCue.Land:
                    return 0;
                case AudioCue.Shatter:
                case AudioCue.EnemyHurt:
                case AudioCue.EnemyDeath:
                case AudioCue.Siren:
                case AudioCue.SlowMotionEnter:
                case AudioCue.SlowMotionExit:
                    return 1;
                default:
                    return 2;
            }
        }

        // The same sound again within this time only gets louder, not clearer. Always shorter than the quickest
        // the player can cause it, so no shot, hit or reload of theirs goes unheard.
        public static float Cooldown(AudioCue cue)
        {
            switch (cue)
            {
                case AudioCue.PropImpact:
                case AudioCue.Shatter:
                case AudioCue.Impact:
                    return 0.09f;
                case AudioCue.Ricochet:
                case AudioCue.ShellDrop:
                case AudioCue.EnemyHurt:
                case AudioCue.EnemyDeath:
                    return 0.08f;
                default:
                    return 0.045f;
            }
        }
    }

    // Turns something down at once, holds it there, and lets it back up evenly.
    public struct Duck
    {
        private float _depth;
        private float _release;
        private float _left;

        public float Gain
        {
            get { return _left <= 0f ? 1f : 1f - _depth * Math.Min(1f, _left / _release); }
        }

        public void Trigger(float depth, float hold, float release)
        {
            // A lighter one does not lift a deeper one that is still going.
            if (1f - depth > Gain)
            {
                return;
            }

            _depth = depth;
            _release = Math.Max(0.01f, release);
            _left = _release + hold;
        }

        public void Tick(float seconds)
        {
            _left = Math.Max(0f, _left - seconds);
        }

        public void Clear()
        {
            _left = 0f;
        }
    }
}
