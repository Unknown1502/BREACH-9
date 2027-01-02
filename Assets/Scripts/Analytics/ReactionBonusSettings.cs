using System;

namespace Breach.Analytics
{
    // Flat points for answering a threat quickly. They sit beside the kill score and leave the
    // combo and the FAST/SAFE multiplier alone.
    [Serializable]
    public sealed class ReactionBonusSettings
    {
        public bool Enabled = true;
        public float FastUnderMs = 400f;
        public long FastPoints = 150L;
        public float QuickUnderMs = 700f;
        public long QuickPoints = 100L;
        public float SteadyUnderMs = 1000f;
        public long SteadyPoints = 50L;

        public long PointsFor(double reactionMs)
        {
            if (!Enabled || reactionMs < 0d)
            {
                return 0L;
            }

            if (reactionMs < FastUnderMs)
            {
                return FastPoints;
            }

            if (reactionMs < QuickUnderMs)
            {
                return QuickPoints;
            }

            return reactionMs < SteadyUnderMs ? SteadyPoints : 0L;
        }
    }
}
