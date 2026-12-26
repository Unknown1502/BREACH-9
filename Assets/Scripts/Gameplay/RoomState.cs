using System;

namespace Breach.Gameplay
{
    public enum TargetType
    {
        HostileDrone,
        FriendlyUnit,
        HoloDecoy,
        DataCore
    }

    public sealed class RoomState
    {
        private static readonly TargetType[] FastTargets =
        {
            TargetType.HostileDrone,
            TargetType.HostileDrone,
            TargetType.HostileDrone,
            TargetType.FriendlyUnit,
            TargetType.HoloDecoy,
            TargetType.HoloDecoy,
            TargetType.DataCore
        };

        private static readonly TargetType[] SafeTargets =
        {
            TargetType.HostileDrone,
            TargetType.HostileDrone,
            TargetType.FriendlyUnit,
            TargetType.HoloDecoy,
            TargetType.DataCore
        };

        private static readonly TargetType[] NoTargets = new TargetType[0];

        private readonly bool[] _resolvedSlots = new bool[7];
        private TargetType[] _targetTypes = NoTargets;
        private int _targetCount;
        private bool _requireClearBeforeCore;

        public bool IsActive { get; private set; }
        public int TargetCount
        {
            get { return _targetCount; }
        }

        public int RemainingHostiles { get; private set; }
        public bool CoreSecured { get; private set; }
        public bool IsRoomCleared { get; private set; }
        public float ScoreMultiplier { get; private set; }
        public double ActivationRealtime { get; private set; }

        public bool IsCoreUnlocked
        {
            get { return IsActive && (!_requireClearBeforeCore || RemainingHostiles == 0); }
        }

        public RoomState()
        {
            ScoreMultiplier = 1f;
        }

        public void Activate(bool fastEntry, bool requireClearBeforeCore, float scoreMultiplier, double activationRealtime)
        {
            Reset();
            _targetTypes = fastEntry ? FastTargets : SafeTargets;
            _targetCount = _targetTypes.Length;
            _requireClearBeforeCore = requireClearBeforeCore;
            ScoreMultiplier = scoreMultiplier;
            ActivationRealtime = activationRealtime;
            IsActive = true;

            for (int i = 0; i < _targetCount; i++)
            {
                if (_targetTypes[i] == TargetType.HostileDrone)
                {
                    RemainingHostiles++;
                }
            }
        }

        public TargetType GetTargetType(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _targetCount)
            {
                throw new ArgumentOutOfRangeException("slotIndex");
            }

            return _targetTypes[slotIndex];
        }

        public bool IsSlotResolved(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < _targetCount && _resolvedSlots[slotIndex];
        }

        public bool TryResolve(int slotIndex, TargetType targetType, bool isValidHit)
        {
            if (!IsActive || IsRoomCleared || slotIndex < 0 || slotIndex >= _targetCount ||
                _resolvedSlots[slotIndex] || _targetTypes[slotIndex] != targetType)
            {
                return false;
            }

            bool expectedValidHit = targetType == TargetType.HostileDrone || targetType == TargetType.DataCore;
            if (isValidHit != expectedValidHit ||
                (targetType == TargetType.DataCore && !IsCoreUnlocked))
            {
                return false;
            }

            _resolvedSlots[slotIndex] = true;
            if (targetType == TargetType.HostileDrone)
            {
                RemainingHostiles--;
            }
            else if (targetType == TargetType.DataCore)
            {
                CoreSecured = true;
            }

            IsRoomCleared = CoreSecured && (!_requireClearBeforeCore || RemainingHostiles == 0);
            return true;
        }

        public void Reset()
        {
            Array.Clear(_resolvedSlots, 0, _resolvedSlots.Length);
            _targetTypes = NoTargets;
            _targetCount = 0;
            _requireClearBeforeCore = false;
            IsActive = false;
            RemainingHostiles = 0;
            CoreSecured = false;
            IsRoomCleared = false;
            ScoreMultiplier = 1f;
            ActivationRealtime = 0d;
        }

        public static long ReactionMilliseconds(double activationRealtime, double currentRealtime)
        {
            double elapsedMilliseconds = (currentRealtime - activationRealtime) * 1000d;
            if (elapsedMilliseconds <= 0d)
            {
                return 0L;
            }

            return (long)Math.Round(elapsedMilliseconds, MidpointRounding.AwayFromZero);
        }
    }
}