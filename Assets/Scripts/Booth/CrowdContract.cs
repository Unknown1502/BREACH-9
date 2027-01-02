using System;
using UnityEngine;

namespace Breach.Booth
{
    public enum ContractKind
    {
        None,
        BountyHunt,
        RushHour,
        ProtectVip
    }

    // One optional side bet the audience can place on a run.
    [Serializable]
    public sealed class CrowdContract
    {
        public ContractKind kind;
        public string title;
        public string pitch;
        [Min(0)] public int bonus;
        public bool enabled = true;

        public static CrowdContract[] Defaults()
        {
            return new[]
            {
                new CrowdContract { kind = ContractKind.BountyHunt, title = "BOUNTY HUNT", pitch = "Drop the marked man fast", bonus = 500 },
                new CrowdContract { kind = ContractKind.RushHour, title = "RUSH HOUR", pitch = "One extra Runner. Clear the room", bonus = 750 },
                new CrowdContract { kind = ContractKind.ProtectVip, title = "PROTECT THE VIP", pitch = "Keep the guest unharmed", bonus = 600 }
            };
        }
    }
}
