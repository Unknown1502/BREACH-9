using System;

namespace Breach.Gameplay
{
    // HostileDrone/HoloDecoy/DataCore keep their original names: feedback and tests key on them.
    // In the FPS build they mean: hostile gangster, hologram decoy, vault loot.
    public enum TargetType
    {
        HostileDrone,
        FriendlyUnit,
        HoloDecoy,
        DataCore
    }

    public enum EnemyKind
    {
        Gunman,
        Bruiser,
        Runner
    }

    // Which hostiles a room fields. FAST is denser; SAFE is smaller and spread out.
    public static class EncounterPlan
    {
        public const int PoolPerArchetype = 2;
        // Extra pooled hostiles per archetype, held back for ambushes.
        public const int ReservePerArchetype = 1;

        private static readonly EnemyKind[][] FastPlans =
        {
            new[] { EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner },
            new[] { EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Gunman },
            new[] { EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Gunman, EnemyKind.Runner },
            new[] { EnemyKind.Bruiser, EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Bruiser, EnemyKind.Gunman }
        };

        private static readonly EnemyKind[][] SafePlans =
        {
            new[] { EnemyKind.Gunman, EnemyKind.Runner, EnemyKind.Gunman },
            new[] { EnemyKind.Runner, EnemyKind.Gunman, EnemyKind.Bruiser },
            new[] { EnemyKind.Gunman, EnemyKind.Bruiser, EnemyKind.Runner },
            new[] { EnemyKind.Bruiser, EnemyKind.Gunman, EnemyKind.Runner }
        };

        public static EnemyKind[] Build(int roomIndex, bool fastEntry)
        {
            EnemyKind[][] plans = fastEntry ? FastPlans : SafePlans;
            return (EnemyKind[])plans[Math.Abs(roomIndex % plans.Length)].Clone();
        }
    }

    // Once-only death bookkeeping for the active room.
    public sealed class RoomState
    {
        private bool[] _dead = new bool[0];

        public bool IsActive { get; private set; }
        public int RemainingHostiles { get; private set; }

        public bool IsRoomCleared
        {
            get { return IsActive && RemainingHostiles == 0; }
        }

        public void Activate(int hostileCount)
        {
            if (hostileCount <= 0)
            {
                throw new ArgumentOutOfRangeException("hostileCount");
            }

            _dead = new bool[hostileCount];
            RemainingHostiles = hostileCount;
            IsActive = true;
        }

        // One more hostile has joined the room. Returns its slot.
        public int Reinforce()
        {
            if (!IsActive)
            {
                return -1;
            }

            Array.Resize(ref _dead, _dead.Length + 1);
            RemainingHostiles++;
            return _dead.Length - 1;
        }

        public bool TryRegisterKill(int slot)
        {
            if (!IsActive || slot < 0 || slot >= _dead.Length || _dead[slot])
            {
                return false;
            }

            _dead[slot] = true;
            RemainingHostiles--;
            return true;
        }

        public void Reset()
        {
            _dead = new bool[0];
            RemainingHostiles = 0;
            IsActive = false;
        }
    }
}
