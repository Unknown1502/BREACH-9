using Breach.Booth;
using Breach.Core;
using Breach.Gameplay;
using Breach.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Ui = Breach.EditorTools.BreachSceneBuilder;

namespace Breach.EditorTools
{
    // The crowd-facing side of the booth: broadcast screen, tactical map and one-screen inset.
    internal static class BreachBoothBuilder
    {
        private static readonly Color Cream = new Color(0.98f, 0.93f, 0.8f);
        private static readonly Color Gold = new Color(1f, 0.76f, 0.3f);
        private static readonly Color Pink = new Color(1f, 0.32f, 0.6f);
        private static readonly Color Felt = new Color(0.05f, 0.012f, 0.022f, 1f);
        private static readonly Color Card = new Color(0.12f, 0.035f, 0.055f, 1f);
        private static readonly Color Screen = new Color(0.02f, 0.07f, 0.065f, 1f);
        private static readonly Color Grid = new Color(0.2f, 0.75f, 0.6f, 0.16f);
        private const float MapSize = 760f;
        // On the crowd's screen the plan is drawn smaller, to leave a strip under it for headlines.
        private const float BroadcastMapSize = 620f;

        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 TopRight = new Vector2(1f, 1f);
        private static readonly Vector2 Top = new Vector2(0.5f, 1f);
        private static readonly Vector2 Bottom = new Vector2(0.5f, 0f);

        public static void Build(GameObject game, GameManager manager, Canvas hud)
        {
            var heat = game.GetComponent<HouseHeatController>();
            var broadcast = game.AddComponent<BoothBroadcastState>();
            Art.Set(broadcast, "game", manager);
            Art.Set(broadcast, "heat", heat);

            Canvas canvas = Ui.NewCanvas("SpectatorDisplay", 20);
            var controller = canvas.gameObject.AddComponent<SpectatorDisplayController>();

            var cameraObject = new GameObject("SpectatorCamera", typeof(Camera));
            var second = cameraObject.GetComponent<Camera>();
            second.cullingMask = 0;
            second.clearFlags = CameraClearFlags.SolidColor;
            second.backgroundColor = Color.black;
            second.targetDisplay = 1;
            second.enabled = false;

            Ui.Box(canvas, "bg", Felt, Middle, Vector2.zero, new Vector2(4000f, 2400f));

            // Masthead: brand, state, countdown.
            Ui.Box(canvas, "head", Card, Top, Vector2.zero, new Vector2(4000f, 130f));
            Image rule = Ui.Box(canvas, "head rule", Gold, Top, new Vector2(0f, -126f), new Vector2(4000f, 8f));
            TextMeshProUGUI brand = Ui.Text(canvas, "Brand", "BREACH-9  <color=#FF5299>HOUSE CAM</color>", 52f, Gold,
                TopLeft, new Vector2(40f, -24f), new Vector2(820f, 84f), TextAlignmentOptions.MidlineLeft);
            brand.fontStyle = FontStyles.Bold | FontStyles.Italic;
            TextMeshProUGUI status = Ui.Text(canvas, "Status", "NEXT CHALLENGER READY", 36f, Cream, Top,
                new Vector2(150f, -42f), new Vector2(640f, 50f));
            Fit(status, 24f, 36f);
            Ui.Text(canvas, "TimeLabel", "SECONDS", 28f, Pink, TopRight, new Vector2(-230f, -52f),
                new Vector2(220f, 36f), TextAlignmentOptions.MidlineRight);
            TextMeshProUGUI timer = Ui.Text(canvas, "Timer", "--", 108f, Cream, TopRight, new Vector2(-40f, -8f),
                new Vector2(180f, 118f), TextAlignmentOptions.MidlineRight);

            // Left: the challenger.
            Ui.Box(canvas, "player card", Card, TopLeft, new Vector2(30f, -154f), new Vector2(500f, 556f));
            TextMeshProUGUI tag = Ui.Text(canvas, "Tag", "CHALLENGER 01", 40f, Pink, TopLeft,
                new Vector2(54f, -170f), new Vector2(460f, 50f), TextAlignmentOptions.MidlineLeft);
            Ui.Text(canvas, "ScoreLabel", "SCORE", 30f, Gold, TopLeft, new Vector2(54f, -240f),
                new Vector2(460f, 36f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI score = Ui.Text(canvas, "Score", "0", 116f, Cream, TopLeft, new Vector2(54f, -278f),
                new Vector2(460f, 128f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI record = Ui.Text(canvas, "Record", "", 32f, Pink, TopLeft, new Vector2(54f, -404f),
                new Vector2(460f, 40f), TextAlignmentOptions.MidlineLeft);
            Fit(record, 22f, 32f);
            TextMeshProUGUI stats = Ui.Text(canvas, "Stats", "", 45f, Cream, TopLeft, new Vector2(54f, -460f),
                new Vector2(460f, 244f), TextAlignmentOptions.TopLeft);
            stats.lineSpacing = 12f;

            // Centre: the tactical map.
            TextMeshProUGUI room = Ui.Text(canvas, "Room", "CAM 00", 38f, new Color(0.45f, 1f, 0.82f), Top,
                new Vector2(0f, -140f), new Vector2(MapSize, 46f));
            var slot = new GameObject("MapSlot", typeof(RectTransform));
            Ui.Rect(canvas.transform, slot, Top, new Vector2(0f, -210f), Vector2.one * BroadcastMapSize);
            SpectatorMapController map = BuildMap(slot.transform, manager, broadcast);
            TextMeshProUGUI alert = Ui.Text(canvas, "Alert", "", 64f, new Color(1f, 0.55f, 0.15f), Top,
                new Vector2(0f, -232f), new Vector2(BroadcastMapSize - 30f, 80f));
            Fit(alert, 30f, 56f);
            TextMeshProUGUI objective = Ui.Text(canvas, "Objective", "", 32f, Gold, Top, new Vector2(0f, -984f),
                new Vector2(MapSize + 80f, 40f));
            // What the shapes mean, readable from across the booth.
            TextMeshProUGUI legend = Ui.Text(canvas, "Legend",
                "<color=#FFFFFF>WHITE</color> CHALLENGER   <color=#FF3D33>RED</color> HOSTILE   " +
                "<color=#4DB8FF>BLUE</color> GUEST   <color=#FFD933>GOLD</color> CONTRACT   " +
                "<color=#FF8C1A>ORANGE</color> AMBUSH   <color=#4DFF80>GREEN</color> EXIT", 22f, Cream, Top,
                new Vector2(0f, -1030f), new Vector2(MapSize + 80f, 32f));

            // Right: the records and the kill feed.
            Ui.Box(canvas, "board card", Card, TopRight, new Vector2(-30f, -154f), new Vector2(500f, 262f));
            Ui.Text(canvas, "BoardTitle", "HOUSE RECORDS", 34f, Gold, TopRight, new Vector2(-54f, -168f),
                new Vector2(460f, 44f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI board = Ui.Text(canvas, "Board", "NO RUNS YET", 38f, Cream, TopRight,
                new Vector2(-54f, -222f), new Vector2(452f, 180f), TextAlignmentOptions.TopLeft);
            Fit(board, 24f, 38f);
            Ui.Box(canvas, "feed card", Card, TopRight, new Vector2(-30f, -652f), new Vector2(500f, 326f));
            Ui.Text(canvas, "FeedTitle", "KILL BROADCAST", 34f, Gold, TopRight, new Vector2(-54f, -662f),
                new Vector2(460f, 44f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI feed = Ui.Text(canvas, "Feed", "", 28f, Cream, TopRight, new Vector2(-54f, -712f),
                new Vector2(460f, 256f), TextAlignmentOptions.TopLeft);
            feed.enableWordWrapping = true;
            feed.paragraphSpacing = 30f;
            feed.overflowMode = TextOverflowModes.Truncate;

            TextMeshProUGUI best = Ui.Text(canvas, "Best", "", 28f, Pink, TopRight, new Vector2(-30f, -988f),
                new Vector2(500f, 40f));
            Fit(best, 20f, 28f);

            // How roused the house is: the word first, the meter under it.
            Ui.Box(canvas, "heat card", Card, TopRight, new Vector2(-30f, -436f), new Vector2(500f, 196f));
            TextMeshProUGUI heatText = Ui.Text(canvas, "Heat", "", 66f, Cream, TopRight, new Vector2(-54f, -444f),
                new Vector2(460f, 126f), TextAlignmentOptions.MidlineLeft);
            RectTransform heatFill = Meter(canvas, TopRight, new Vector2(-54f, -578f), new Vector2(452f, 38f));

            // One screen only: a small inset on the left edge, between the score and health boxes.
            Canvas compact = Ui.NewCanvas("SpectatorInset", 12);
            var left = new Vector2(0f, 0.5f);
            Image panel = Ui.Box(compact, "panel", new Color(Felt.r, Felt.g, Felt.b, 0.86f), left,
                new Vector2(30f, -20f), new Vector2(250f, 330f));
            var compactSlot = new GameObject("MapSlot", typeof(RectTransform));
            Ui.Rect(panel.transform, compactSlot, Top, new Vector2(0f, -12f), Vector2.one * 226f);
            TextMeshProUGUI line = Ui.Text(panel, "Line", "", 22f, Cream, Bottom, new Vector2(0f, 8f),
                new Vector2(236f, 76f));
            line.enableWordWrapping = true;

            // Under the challenger card: how the crowd's bet is going.
            Ui.Box(canvas, "contract card", Card, TopLeft, new Vector2(30f, -730f), new Vector2(500f, 156f));
            TextMeshProUGUI contractText = Ui.Text(canvas, "Contract", "", 34f, Gold, TopLeft, new Vector2(54f, -744f),
                new Vector2(460f, 130f), TextAlignmentOptions.MidlineLeft);
            contractText.enableWordWrapping = true;

            // Before a run the three offers stand where the map will be.
            var offers = new GameObject("Offers", typeof(RectTransform));
            Ui.Rect(canvas.transform, offers, Top, new Vector2(0f, -200f), new Vector2(MapSize + 40f, MapSize + 24f));
            Component panelParent = offers.transform;
            Ui.Box(panelParent, "bg", Felt, Middle, Vector2.zero, new Vector2(MapSize + 40f, MapSize + 24f));
            TextMeshProUGUI headline = Ui.Text(panelParent, "Headline", "", 40f, Pink, Top, new Vector2(0f, -40f),
                new Vector2(MapSize, 56f));
            TextMeshProUGUI[] cards = Cards(panelParent, new Vector2(0f, -40f), new Vector2(248f, 420f), 40f);

            var contracts = game.AddComponent<CrowdContractManager>();
            Renderer beacon = Art.Part(new GameObject("ContractBeacon").transform, "gem", Art.Box(0.3f, 0.3f, 0.3f, 0.2f),
                Art.Mat("Beacon", "FFD24A", 0f, 0.5f, 1.6f), Vector3.zero).GetComponent<Renderer>();
            beacon.enabled = false;
            beacon.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Art.Set(contracts, "game", manager);
            Art.Set(contracts, "broadcast", broadcast);
            Art.Set(contracts, "map", map);
            Art.Set(contracts, "beacon", beacon);

            var hype = game.AddComponent<BoothHypeSystem>();
            Art.Set(hype, "game", manager);
            Art.Set(hype, "broadcast", broadcast);

            // The hype meter, under the contract.
            Ui.Box(canvas, "hype card", Card, TopLeft, new Vector2(30f, -906f), new Vector2(500f, 122f));
            TextMeshProUGUI hypeText = Ui.Text(canvas, "Hype", "HOUSE HYPE  0%", 34f, Pink, TopLeft,
                new Vector2(54f, -918f), new Vector2(460f, 44f), TextAlignmentOptions.MidlineLeft);
            Fit(hypeText, 24f, 34f);
            RectTransform hypeFill = Meter(canvas, TopLeft, new Vector2(54f, -974f), new Vector2(452f, 34f));
            RectTransform compactHype = Meter(panel, Top, new Vector2(0f, -243f), new Vector2(226f, 8f));
            TextMeshProUGUI banner = Ui.Text(canvas, "Banner", "", 110f, Gold, Middle, new Vector2(0f, 40f),
                new Vector2(MapSize - 60f, 280f));
            // Two big lines beat one small one from across the booth.
            banner.enableWordWrapping = true;
            Fit(banner, 60f, 118f);
            banner.fontStyle = FontStyles.Bold | FontStyles.Italic;
            banner.outlineWidth = 0.25f;
            banner.outlineColor = new Color32(40, 0, 16, 255);

            // Attract: the invitation stands where the challenger's card will be.
            var attract = new GameObject("Attract", typeof(RectTransform));
            Ui.Rect(canvas.transform, attract, TopLeft, new Vector2(30f, -154f), new Vector2(500f, 874f));
            Component attractParent = attract.transform;
            Ui.Box(attractParent, "bg", Card, Middle, Vector2.zero, new Vector2(500f, 874f));
            TextMeshProUGUI attractText = Ui.Text(attractParent, "Text", "", 34f, Cream, Middle, Vector2.zero,
                new Vector2(460f, 830f));
            attractText.enableWordWrapping = true;

            // The raid report takes the map's place when time is up.
            var report = new GameObject("Report", typeof(RectTransform));
            Ui.Rect(canvas.transform, report, Top, new Vector2(0f, -136f), new Vector2(MapSize + 40f, 886f));
            Component reportParent = report.transform;
            Ui.Box(reportParent, "bg", Card, Middle, Vector2.zero, new Vector2(MapSize + 40f, 886f));
            TextMeshProUGUI reportText = Ui.Text(reportParent, "Text", "", 34f, Cream, Middle, Vector2.zero,
                new Vector2(MapSize, 850f));
            reportText.lineSpacing = 8f;
            // The losing verdict is two sentences: large and on two lines, not small on one.
            reportText.enableWordWrapping = true;
            report.SetActive(false);
            // The last ten seconds, as large as the map.
            TextMeshProUGUI countdown = Ui.Text(canvas, "Countdown", "", 460f, new Color(1f, 0.2f, 0.15f, 0.6f), Middle,
                new Vector2(0f, 20f), new Vector2(BroadcastMapSize, 540f));
            // Major moments: one strip under the map, so nobody on the plan is ever hidden.
            Image strip = Ui.Box(canvas, "Headline", Color.red, Top, new Vector2(0f, -844f), new Vector2(MapSize + 80f, 134f));
            strip.enabled = false;
            TextMeshProUGUI stripText = Ui.Text(strip, "Text", "", 88f, Color.white, Middle, Vector2.zero,
                new Vector2(MapSize + 40f, 126f));
            Fit(stripText, 34f, 88f);
            // Banner and alerts stay on top of both.
            banner.transform.SetAsLastSibling();

            TextMeshPro label = new GameObject("ContractLabel").AddComponent<TextMeshPro>();
            label.rectTransform.sizeDelta = new Vector2(4f, 0.6f);
            label.fontSize = 3.6f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(20, 0, 8, 255);
            label.enabled = false;
            Art.Set(contracts, "beaconLabel", label);
            Art.Set(contracts, "ui", hud.GetComponent<UIManager>());
            Art.Set(contracts, "heat", heat);

            BuildHud(hud, manager, contracts, hype, broadcast, heat);

            var tints = new System.Collections.Generic.List<Image> { rule, heatFill.GetComponent<Image>() };
            foreach (Image image in map.GetComponentsInChildren<Image>())
            {
                if (image.name.StartsWith("wall"))
                {
                    tints.Add(image);
                }
            }

            compact.enabled = false;
            canvas.enabled = false;

            object[][] wiring =
            {
                new object[] { "game", manager }, new object[] { "broadcast", broadcast }, new object[] { "map", map },
                new object[] { "broadcastCanvas", canvas }, new object[] { "secondCamera", second },
                new object[] { "broadcastMapSlot", slot.GetComponent<RectTransform>() },
                new object[] { "compactCanvas", compact }, new object[] { "compactPanel", panel.rectTransform },
                new object[] { "compactMapSlot", compactSlot.GetComponent<RectTransform>() },
                new object[] { "statusText", status }, new object[] { "timerText", timer }, new object[] { "tagText", tag },
                new object[] { "scoreText", score }, new object[] { "statsText", stats }, new object[] { "roomText", room },
                new object[] { "objectiveText", objective }, new object[] { "alertText", alert },
                new object[] { "feedText", feed }, new object[] { "leaderboardText", board },
                new object[] { "bestReactionText", best }, new object[] { "compactText", line },
                new object[] { "contracts", contracts }, new object[] { "offersPanel", offers },
                new object[] { "offersHeadline", headline }, new object[] { "offerCards", cards },
                new object[] { "contractText", contractText }, new object[] { "hype", hype },
                new object[] { "hypeFill", hypeFill }, new object[] { "compactHypeFill", compactHype },
                new object[] { "hypeText", hypeText }, new object[] { "bannerText", banner },
                new object[] { "attractPanel", attract }, new object[] { "attractText", attractText },
                new object[] { "reportPanel", report }, new object[] { "reportText", reportText },
                new object[] { "legend", legend.gameObject }, new object[] { "heat", heat },
                new object[] { "heatText", heatText }, new object[] { "heatFill", heatFill },
                new object[] { "stageTints", tints.ToArray() }, new object[] { "headlineBack", strip },
                new object[] { "headlineText", stripText }, new object[] { "countdownText", countdown },
                new object[] { "recordText", record }
            };
            foreach (object[] pair in wiring)
            {
                Art.Set(controller, (string)pair[0], pair[1]);
            }
        }

        // Shrink rather than spill out of the card.
        private static void Fit(TextMeshProUGUI label, float smallest, float largest)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = smallest;
            label.fontSizeMax = largest;
        }

        // A track with a fill that scales from its left edge.
        private static RectTransform Meter(Component parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            Image track = Ui.Box(parent, "hype track", new Color(0f, 0f, 0f, 0.65f), anchor, position, size);
            Image fill = Ui.Box(track, "hype fill", Pink, Middle, Vector2.zero, size);
            fill.rectTransform.pivot = new Vector2(0f, 0.5f);
            fill.rectTransform.anchoredPosition = new Vector2(-size.x * 0.5f, 0f);
            fill.rectTransform.localScale = new Vector3(0f, 1f, 1f);
            return fill.rectTransform;
        }

        // Three cards side by side.
        private static TextMeshProUGUI[] Cards(Component parent, Vector2 position, Vector2 size, float textSize)
        {
            var cards = new TextMeshProUGUI[3];
            for (int i = 0; i < 3; i++)
            {
                var at = position + new Vector2((i - 1) * (size.x + 10f), 0f);
                Ui.Box(parent, "card" + i, Card, Middle, at, size);
                Ui.Box(parent, "card rule" + i, Gold, Middle, at + new Vector2(0f, size.y * 0.5f), new Vector2(size.x, 5f));
                cards[i] = Ui.Text(parent, "Offer" + i, "", textSize, Cream, Middle, at, size - new Vector2(16f, 16f));
                cards[i].enableWordWrapping = true;
            }

            return cards;
        }

        private static void BuildHud(Canvas hud, GameManager manager, CrowdContractManager contracts,
            BoothHypeSystem hype, BoothBroadcastState broadcast, HouseHeatController heat)
        {
            var view = hud.gameObject.AddComponent<BoothHud>();
            // Between the contract line and the kill feed, well above the crosshair.
            TextMeshProUGUI banner = Ui.Text(hud, "Showtime", "", 44f, Gold, Top, new Vector2(0f, -256f),
                new Vector2(860f, 70f));
            Fit(banner, 24f, 44f);
            banner.fontStyle = FontStyles.Bold | FontStyles.Italic;
            Art.Set(view, "hype", hype);
            Art.Set(view, "banner", banner);

            var bottomRight = new Vector2(1f, 0f);
            TextMeshProUGUI today = Ui.Text(hud, "TodaysBest", "", 24f, Pink, bottomRight, new Vector2(-40f, 52f),
                new Vector2(600f, 36f));
            TextMeshProUGUI verdict = Ui.Text(hud, "Verdict", "", 72f, Gold, Top, new Vector2(0f, -174f),
                new Vector2(1700f, 84f));
            verdict.fontStyle = FontStyles.Bold | FontStyles.Italic;
            Fit(verdict, 40f, 72f);
            TextMeshProUGUI rank = Ui.Text(hud, "Rank", "", 44f, Gold, Top, new Vector2(0f, -258f),
                new Vector2(1500f, 48f));
            TextMeshProUGUI previous = Ui.Text(hud, "Previous", "", 30f, Pink, Top, new Vector2(0f, -306f),
                new Vector2(1500f, 38f));
            TextMeshProUGUI summary = Ui.Text(hud, "Summary", "", 26f, Cream, Top, new Vector2(0f, -346f),
                new Vector2(1700f, 34f));
            TextMeshProUGUI champion = Ui.Text(hud, "Champion", "", 32f, Gold, bottomRight, new Vector2(-40f, 292f),
                new Vector2(600f, 126f));

            // The house's heat hangs under the clock: the two things a player glances at.
            var heatRoot = new GameObject("Heat", typeof(RectTransform));
            Ui.Rect(hud.transform, heatRoot, Top, new Vector2(0f, -124f), new Vector2(300f, 50f));
            Component heatParent = heatRoot.transform;
            TextMeshProUGUI heatText = Ui.Text(heatParent, "Text", "", 24f, Cream, Top, Vector2.zero, new Vector2(290f, 30f));
            RectTransform heatFill = Meter(heatParent, Top, new Vector2(0f, -32f), new Vector2(272f, 12f));
            Art.Set(view, "heatRoot", heatRoot);
            Art.Set(view, "heatText", heatText);
            Art.Set(view, "heatFill", heatFill);
            Art.Set(view, "heatBar", heatFill.GetComponent<Image>());
            Art.Set(view, "heat", heat);
            Art.Set(view, "broadcast", broadcast);
            Art.Set(view, "verdict", verdict);
            Art.Set(view, "previous", previous);
            Art.Set(view, "champion", champion);
            TextMeshProUGUI challenge = Ui.Text(hud, "Challenge", "", 32f, Pink, Bottom, new Vector2(0f, 78f),
                new Vector2(1300f, 90f));
            Art.Set(view, "today", today);
            Art.Set(view, "rank", rank);
            Art.Set(view, "summary", summary);
            Art.Set(view, "challenge", challenge);
            // Between the controls and the leaderboard on the title screen.
            var offers = new GameObject("ContractOffers", typeof(RectTransform));
            Ui.Rect(hud.transform, offers, Bottom, new Vector2(0f, 40f), new Vector2(680f, 330f));
            Component parent = offers.transform;
            TextMeshProUGUI headline = Ui.Text(parent, "Headline", "", 26f, Pink, Top, Vector2.zero, new Vector2(680f, 36f));
            TextMeshProUGUI[] cards = Cards(parent, new Vector2(0f, -22f), new Vector2(206f, 270f), 25f);
            Image statusBack = Ui.Box(hud, "ContractBack", new Color(Felt.r, Felt.g, Felt.b, 0.82f), TopLeft,
                new Vector2(30f, -284f), new Vector2(430f, 48f));
            TextMeshProUGUI status = Ui.Text(hud, "ContractStatus", "", 28f, Gold, TopLeft, new Vector2(44f, -288f),
                new Vector2(404f, 40f), TextAlignmentOptions.MidlineLeft);
            Fit(status, 20f, 28f);
            Art.Set(view, "statusBack", statusBack.gameObject);
            TextMeshProUGUI hint = Ui.Text(hud, "ContractHint", "", 22f, Cream, TopLeft, new Vector2(44f, -336f),
                new Vector2(404f, 30f), TextAlignmentOptions.MidlineLeft);
            Art.Set(view, "contractHint", hint);
            // The one free line on the results: under the leaderboard, over PLAY AGAIN.
            TextMeshProUGUI next = Ui.Text(hud, "NextContract", "", 24f, Cream, Middle, new Vector2(400f, -255f),
                new Vector2(720f, 30f));
            Fit(next, 18f, 24f);
            Art.Set(view, "nextContract", next);

            Art.Set(view, "game", manager);
            Art.Set(view, "contracts", contracts);
            Art.Set(view, "offers", offers);
            Art.Set(view, "headline", headline);
            Art.Set(view, "cards", cards);
            Art.Set(view, "status", status);
        }

        private static SpectatorMapController BuildMap(Transform slot, GameManager manager, BoothBroadcastState broadcast)
        {
            var root = new GameObject("TacticalMap", typeof(RectTransform), typeof(Image));
            var rect = Ui.Rect(slot, root, Middle, Vector2.zero, Vector2.one * MapSize);
            var floor = root.GetComponent<Image>();
            floor.color = Screen;
            floor.raycastTarget = false;
            var map = root.AddComponent<SpectatorMapController>();

            Component parent = rect;
            for (int i = 1; i < 6; i++)
            {
                float at = -MapSize * 0.5f + i * MapSize / 6f;
                Ui.Box(parent, "grid x", Grid, Middle, new Vector2(at, 0f), new Vector2(2f, MapSize));
                Ui.Box(parent, "grid y", Grid, Middle, new Vector2(0f, at), new Vector2(MapSize, 2f));
            }

            var wall = new Color(0.45f, 1f, 0.82f, 0.85f);
            float half = MapSize * 0.5f;
            Ui.Box(parent, "wall n", wall, Middle, new Vector2(0f, half), new Vector2(MapSize + 10f, 10f));
            Ui.Box(parent, "wall s", wall, Middle, new Vector2(0f, -half), new Vector2(MapSize + 10f, 10f));
            Ui.Box(parent, "wall e", wall, Middle, new Vector2(half, 0f), new Vector2(10f, MapSize + 10f));
            Ui.Box(parent, "wall w", wall, Middle, new Vector2(-half, 0f), new Vector2(10f, MapSize + 10f));

            // The player: a body with a nose pointing the way they face.
            var player = new GameObject("Player", typeof(RectTransform));
            var playerRect = Ui.Rect(rect, player, Middle, Vector2.zero, new Vector2(34f, 34f));
            Component body = playerRect;
            Ui.Box(body, "body", Color.white, Middle, Vector2.zero, new Vector2(30f, 30f));
            Ui.Box(body, "nose", Color.white, Middle, new Vector2(0f, 30f), new Vector2(10f, 34f));

            Art.Set(map, "game", manager);
            Art.Set(map, "broadcast", broadcast);
            Art.Set(map, "playerMarker", playerRect);
            return map;
        }
    }
}
