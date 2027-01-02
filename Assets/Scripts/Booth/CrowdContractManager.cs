using System;
using System.Globalization;
using Breach.Core;
using Breach.Enemies;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.UI;
using Breach.VFX;
using TMPro;
using UnityEngine;

namespace Breach.Booth
{
    // One contract per run, chosen before the first door by F1, F2 or F3. Without a choice they take turns.
    // Every contract is settled in the first room, and pays one flat bonus beside the normal score.
    [DisallowMultipleComponent]
    public sealed class CrowdContractManager : MonoBehaviour
    {
        private static readonly KeyCode[] Keys = { KeyCode.F1, KeyCode.F2, KeyCode.F3 };
        private const float BeaconHeight = 2.6f;

        [SerializeField] private GameManager game;
        [SerializeField] private BoothBroadcastState broadcast;
        [SerializeField] private SpectatorMapController map;
        // Floats over whoever the contract is about.
        [SerializeField] private Renderer beacon;
        [SerializeField] private TextMeshPro beaconLabel;
        [SerializeField] private UIManager ui;
        [SerializeField] private HouseHeatController heat;
        [SerializeField] private bool contractsEnabled = true;
        // Counts from the first thing a visitor touches.
        [SerializeField, Min(0.1f)] private float selectionSeconds = 10f;
        [SerializeField, Min(0.1f)] private float bountySeconds = 8f;
        // A choice made by someone who then walked off is offered to the next visitor.
        [SerializeField, Min(0.1f)] private float idleReopenSeconds = 30f;
        [SerializeField] private CrowdContract[] contracts = CrowdContract.Defaults();

        private MaterialPropertyBlock _tint;
        private int _turn;
        private float _quiet;

        public bool Enabled
        {
            get { return contractsEnabled; }
            set
            {
                contractsEnabled = value;
                Forget();
            }
        }

        public float SelectionSeconds { get { return selectionSeconds; } set { selectionSeconds = value; } }
        public float BountySeconds { get { return bountySeconds; } set { bountySeconds = value; } }
        public float IdleReopenSeconds { get { return idleReopenSeconds; } set { idleReopenSeconds = value; } }
        public CrowdContract[] Contracts { get { return contracts; } }
        public ContractKind Selected { get; private set; }
        // What the next run gets if nobody chooses.
        public ContractKind Upcoming
        {
            get
            {
                for (int i = 0; contractsEnabled && i < contracts.Length; i++)
                {
                    CrowdContract contract = contracts[(_turn + i) % contracts.Length];
                    if (contract.enabled)
                    {
                        return contract.kind;
                    }
                }

                return ContractKind.None;
            }
        }
        // Negative until a visitor has started the countdown.
        public float SelectionRemaining { get; private set; }
        public float BountyRemaining { get; private set; }
        public Actor BountyTarget { get; private set; }
        public Actor VipTarget { get; private set; }
        public Actor ExtraRunner { get; private set; }
        public string MarkerText { get { return beacon.enabled ? beaconLabel.text : string.Empty; } }
        public bool Completed { get; private set; }
        public bool Failed { get; private set; }

        private bool Settled { get { return Completed || Failed; } }

        public long Bonus(ContractKind kind)
        {
            CrowdContract contract = Find(kind);
            return contract != null ? contract.bonus : 0L;
        }

        public string Title(ContractKind kind)
        {
            CrowdContract contract = Find(kind);
            return contract != null ? contract.title : string.Empty;
        }

        // What happens next, for the offer screens.
        public string Headline
        {
            get
            {
                if (!contractsEnabled)
                {
                    return string.Empty;
                }

                if (Selected != ContractKind.None)
                {
                    return "CONTRACT LOCKED";
                }

                return SelectionRemaining >= 0f
                    ? "CROWD, CHOOSE THE CONTRACT  " + Mathf.CeilToInt(SelectionRemaining).ToString(CultureInfo.InvariantCulture)
                    : "CROWD, CHOOSE THE CONTRACT";
            }
        }

        public string Card(int index)
        {
            if (!contractsEnabled || index >= contracts.Length || !contracts[index].enabled)
            {
                return string.Empty;
            }

            CrowdContract contract = contracts[index];
            string text = "F" + (index + 1) + "\n" + contract.title + "\n<size=62%>" + contract.pitch + "</size>\n+" +
                          contract.bonus.ToString("N0", CultureInfo.InvariantCulture);
            if (Selected == ContractKind.None)
            {
                return text;
            }

            return Selected == contract.kind ? "<color=#FFD84A>" + text + "</color>" : "<alpha=#44>" + text;
        }

        // The live state of the chosen contract, in a few words.
        public string Status
        {
            get
            {
                switch (Selected)
                {
                    case ContractKind.BountyHunt:
                        if (Settled)
                        {
                            return Completed ? "BOUNTY CLAIMED" : "BOUNTY ESCAPED";
                        }

                        return BountyTarget == null ? "BOUNTY HUNT" : "BOUNTY: " + BountyTarget.DisplayName + "  " +
                            Mathf.CeilToInt(BountyRemaining).ToString(CultureInfo.InvariantCulture) + "s";
                    case ContractKind.RushHour:
                        return Completed ? "RUSH HOUR BEATEN" : "RUSH HOUR: CLEAR ROOM 1";
                    case ContractKind.ProtectVip:
                        return Settled ? (Completed ? "VIP PROTECTED" : "VIP HURT") : "VIP: KEEP THEM SAFE";
                    default:
                        return string.Empty;
                }
            }
        }

        private void Awake()
        {
            if (game == null)
            {
                game = FindObjectOfType<GameManager>();
            }

            _tint = new MaterialPropertyBlock();
            Forget();
        }

        private void OnEnable()
        {
            game.Rooms.PlanModifier = ModifyPlan;
            game.Rooms.OnRoomPopulated += HandleRoomPopulated;
            game.Rooms.OnRoomCleared += HandleRoomCleared;
            game.Rooms.OnCivilianHit += HandleCivilianHit;
            game.OnKillReport += HandleKill;
            game.Breach.OnBreachComplete += HandleBreachComplete;
            game.Breach.OnBreachReset += Forget;
        }

        private void OnDisable()
        {
            if (game == null)
            {
                return;
            }

            game.OnKillReport -= HandleKill;
            if (game.Rooms != null)
            {
                game.Rooms.PlanModifier = null;
                game.Rooms.OnRoomPopulated -= HandleRoomPopulated;
                game.Rooms.OnRoomCleared -= HandleRoomCleared;
                game.Rooms.OnCivilianHit -= HandleCivilianHit;
            }

            if (game.Breach != null)
            {
                game.Breach.OnBreachComplete -= HandleBreachComplete;
                game.Breach.OnBreachReset -= Forget;
            }
        }

        private void Update()
        {
            if (!contractsEnabled)
            {
                return;
            }

            GameState state = game.CurrentRun.State;
            if (state == GameState.Idle && (Selected != ContractKind.None || SelectionRemaining >= 0f))
            {
                _quiet = BreachInput.Current.AnyInput ? 0f : _quiet + Time.unscaledDeltaTime;
                if (_quiet >= idleReopenSeconds)
                {
                    Forget();
                }
            }

            if (state == GameState.Idle && Selected == ContractKind.None)
            {
                for (int i = 0; i < Keys.Length; i++)
                {
                    if (BreachInput.Current.GetKeyDown(Keys[i]) && i < contracts.Length && contracts[i].enabled)
                    {
                        Selected = contracts[i].kind;
                        _quiet = 0f;
                        return;
                    }
                }

                if (SelectionRemaining < 0f)
                {
                    if (BreachInput.Current.AnyInput)
                    {
                        SelectionRemaining = selectionSeconds;
                    }
                }
                else
                {
                    SelectionRemaining = Mathf.Max(0f, SelectionRemaining - Time.unscaledDeltaTime);
                    if (SelectionRemaining <= 0f)
                    {
                        ChooseForThem();
                    }
                }
            }
            else if (state == GameState.Playing && BountyTarget != null && !Settled && !game.Rooms.IsDoorOpening)
            {
                BountyRemaining -= Time.unscaledDeltaTime;
                if (BountyRemaining <= 0f)
                {
                    Lose("BOUNTY ESCAPED");
                }
            }
        }

        private void LateUpdate()
        {
            Actor marked = BountyTarget != null ? BountyTarget
                : Settled ? null
                : VipTarget != null ? VipTarget : ExtraRunner;
            bool show = marked != null && marked.isActiveAndEnabled && marked.IsAlive &&
                        game.CurrentRun.State == GameState.Playing;
            map.Bounty = BountyTarget != null ? BountyTarget : ExtraRunner;
            map.Vip = VipTarget;
            if (beacon.enabled != show)
            {
                beacon.enabled = show;
            }

            // The nameplate already names them; two names print over each other.
            beaconLabel.enabled = show && ui.Named != marked;

            if (show)
            {
                Transform marker = beacon.transform;
                marker.position = marked.transform.position + Vector3.up * (BeaconHeight + Mathf.Sin(Time.time * 4f) * 0.06f);
                marker.rotation = Quaternion.Euler(45f, Time.time * 90f, 45f);
                Color color = marked == BountyTarget ? new Color(1f, 0.25f, 0.15f)
                    : marked == VipTarget ? new Color(1f, 0.82f, 0.2f)
                    : new Color(1f, 0.32f, 0.6f);
                beaconLabel.text = marked == BountyTarget ? "BOUNTY" : marked == VipTarget ? "VIP" : "EXTRA RUNNER";
                beaconLabel.color = color;
                beaconLabel.transform.SetPositionAndRotation(marker.position + Vector3.up * 0.42f,
                    game.Player.ViewCamera.transform.rotation);
                _tint.SetColor("_Color", color);
                _tint.SetColor("_EmissionColor", color * 1.6f);
                beacon.SetPropertyBlock(_tint);
            }
        }

        private CrowdContract Find(ContractKind kind)
        {
            for (int i = 0; i < contracts.Length; i++)
            {
                if (contracts[i].kind == kind)
                {
                    return contracts[i];
                }
            }

            return null;
        }

        // Deterministic and fair: the offers take turns.
        private void ChooseForThem()
        {
            for (int i = 0; i < contracts.Length; i++)
            {
                CrowdContract contract = contracts[_turn++ % contracts.Length];
                if (contract.enabled)
                {
                    Selected = contract.kind;
                    return;
                }
            }
        }

        private void Forget()
        {
            Selected = ContractKind.None;
            SelectionRemaining = -1f;
            _quiet = 0f;
            BountyRemaining = 0f;
            BountyTarget = null;
            VipTarget = null;
            ExtraRunner = null;
            Completed = false;
            Failed = false;
            if (beacon != null)
            {
                beacon.enabled = false;
                beaconLabel.enabled = false;
            }
        }

        // Called while the first room is being filled; walking in without choosing never waits.
        private EnemyKind[] ModifyPlan(EnemyKind[] plan)
        {
            if (!contractsEnabled || game.Rooms.RoomsEntered > 0)
            {
                return plan;
            }

            if (Selected == ContractKind.None)
            {
                ChooseForThem();
            }

            if (Selected != ContractKind.RushHour)
            {
                return plan;
            }

            var rushed = new EnemyKind[plan.Length + 1];
            Array.Copy(plan, rushed, plan.Length);
            rushed[plan.Length] = EnemyKind.Runner;
            return rushed;
        }

        private void HandleRoomPopulated()
        {
            if (!contractsEnabled || game.Rooms.RoomsEntered > 0)
            {
                return;
            }

            RoomTemplate room = game.Rooms.CurrentRoom;
            if (Selected == ContractKind.BountyHunt)
            {
                // The farthest hostile: worth crossing the room for, never the one in your face.
                float best = -1f;
                Vector3 from = game.Player.transform.position;
                for (int i = 0; i < room.ActiveCount; i++)
                {
                    float distance = (room.Active(i).transform.position - from).sqrMagnitude;
                    if (distance > best)
                    {
                        best = distance;
                        BountyTarget = room.Active(i).Actor;
                    }
                }

                BountyRemaining = bountySeconds;
            }
            else if (Selected == ContractKind.RushHour)
            {
                // Added last by ModifyPlan, so it was placed last, unless the pool ran dry.
                EnemyAI last = room.Active(room.ActiveCount - 1);
                ExtraRunner = last != null && last.Kind == EnemyKind.Runner ? last.Actor : null;
            }
            else if (Selected == ContractKind.ProtectVip && room.Civilians.Length > 0)
            {
                VipTarget = room.Civilians[0].GetComponent<Actor>();
            }
        }

        private void HandleBreachComplete(EntryType entry)
        {
            if (contractsEnabled && game.Rooms.RoomsEntered <= 1 && Selected != ContractKind.None && !Settled)
            {
                broadcast.Post("CONTRACT: " + Title(Selected), FeedStyle.Alert);
                string reward = "  +" + Bonus(Selected).ToString("N0", CultureInfo.InvariantCulture);
                if (BountyTarget != null)
                {
                    broadcast.Announce("BOUNTY TARGET IDENTIFIED", BountyTarget.DisplayName + reward, true);
                }
                else if (Selected == ContractKind.RushHour)
                {
                    broadcast.Announce("RUSH HOUR", "ONE EXTRA RUNNER — CLEAR THE ROOM" + reward, true);
                }
                else if (VipTarget != null)
                {
                    broadcast.Announce("PROTECT THE VIP", "THE GUEST IN GOLD MUST NOT BE HIT" + reward, true);
                }
            }
        }

        private void HandleKill(KillReport kill)
        {
            if (BountyTarget != null && !Settled && kill.Victim == BountyTarget)
            {
                Win("BOUNTY CLAIMED");
            }
        }

        private void HandleCivilianHit(Actor actor, DamageInfo info)
        {
            if (VipTarget != null && !Settled && actor == VipTarget)
            {
                Lose("VIP HURT — CONTRACT LOST");
                heat.Report(HeatSource.VipLost);
            }
        }

        private void HandleRoomCleared()
        {
            if (!contractsEnabled || Settled || game.Rooms.RoomsEntered != 1)
            {
                return;
            }

            if (Selected == ContractKind.RushHour)
            {
                Win("RUSH HOUR BEATEN");
            }
            else if (Selected == ContractKind.ProtectVip && VipTarget != null && VipTarget.IsAlive)
            {
                Win("VIP PROTECTED");
            }
        }

        private void Win(string label)
        {
            if (game.AwardContractBonus(Bonus(Selected), label))
            {
                Completed = true;
                BountyTarget = null;
                broadcast.Announce(label, "CONTRACT PAID  +" + Bonus(Selected).ToString("N0", CultureInfo.InvariantCulture), true);
                Sfx.Play(AudioCue.ObjectiveSecured);
                if (VFXPool.Instance != null)
                {
                    VFXPool.Instance.Flash(game.Player.transform.position + game.Player.transform.forward * 2.5f + Vector3.up * 2.4f,
                        new Color(1f, 0.8f, 0.25f), 9f);
                }
            }
        }

        private void Lose(string label)
        {
            Failed = true;
            BountyTarget = null;
            broadcast.Post(label, FeedStyle.Alert);
            broadcast.Announce(label, "NO BONUS", true);
        }
    }
}
