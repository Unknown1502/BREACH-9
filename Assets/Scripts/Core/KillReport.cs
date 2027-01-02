using Breach.Enemies;

namespace Breach.Core
{
    // One scored elimination, as the kill broadcast and the crowd features need it.
    public struct KillReport
    {
        public Actor Victim;
        public string Archetype;
        public DamageSource Source;
        public bool Headshot;
        public long Points;
        public int Chain;
        // The measured response to this attacker, or -1 when none was measured.
        public double ReactionMs;

        public bool Environmental { get { return Source == DamageSource.Prop || Source == DamageSource.Collision; } }
    }
}
