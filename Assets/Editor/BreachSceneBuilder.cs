using System;
using System.IO;
using System.Linq;
using Breach.Core;
using Breach.Feedback;
using Breach.Gameplay;
using Breach.Player;
using Breach.UI;
using Breach.VFX;
using TMPro;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Breach.EditorTools
{
    public static class BreachSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Main.unity";

        private static readonly Color Cream = new Color(0.98f, 0.93f, 0.8f);
        private static readonly Color Gold = new Color(1f, 0.76f, 0.3f);
        private static readonly Color Pink = new Color(1f, 0.32f, 0.6f);
        private static readonly Color Backdrop = new Color(0.07f, 0.015f, 0.025f, 0.86f);

        [MenuItem("Breach/Build Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NameLayers();
            SetUpRendering();
            // Sample emoji that TextMesh Pro would put in every build: never used here, and their licence is unclear.
            AssetDatabase.DeleteAsset("Assets/TextMesh Pro/Resources/Sprite Assets");
            AssetDatabase.DeleteAsset("Assets/TextMesh Pro/Sprites");
            Art.Begin();
            Kit.BuildPalette();

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.26f, 0.25f);
            RenderSettings.ambientEquatorColor = new Color(0.39f, 0.28f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.13f, 0.12f);
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.09f, 0.035f, 0.045f);
            RenderSettings.fogStartDistance = 14f;
            RenderSettings.fogEndDistance = 60f;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            Transform doors = new GameObject("Doorways").transform;
            Doorway lobbyDoor = Rooms.Door(doors, "Door_Lobby", new Vector3(0f, 0f, -9f), 0f);
            Doorway toVip = Rooms.Door(doors, "Door_CasinoToVip", new Vector3(0f, 0f, 9f), 0f);
            Doorway toHotel = Rooms.Door(doors, "Door_VipToHotel", new Vector3(9f, 0f, 18f), 90f);
            Doorway toDen = Rooms.Door(doors, "Door_HotelToDen", new Vector3(27f, 0f, 18f), 90f);
            Doorway toOffice = Rooms.Door(doors, "Door_DenToOffice", new Vector3(45f, 0f, 18f), 90f);
            Doorway toLoading = Rooms.Door(doors, "Door_OfficeToLoading", new Vector3(54f, 0f, 9f), 180f);
            Doorway toVault = Rooms.Door(doors, "Door_LoadingToVault", new Vector3(27f, 0f, 0f), 270f);
            Doorway toCasino = Rooms.Door(doors, "Door_VaultToCasino", new Vector3(9f, 0f, 0f), 270f);

            Transform lobby = Rooms.Lobby();
            RoomTemplate[] rooms =
            {
                Rooms.Casino(toVip), Rooms.Vip(toHotel), Rooms.Hotel(toDen), Rooms.GamblingDen(toOffice),
                Rooms.BackOffice(toLoading), Rooms.LoadingArea(toVault), Rooms.Vault(toCasino)
            };
            Doorway[] doorways = { lobbyDoor, toVip, toHotel, toDen, toOffice, toLoading, toVault, toCasino };

            BuildGame(lobbyDoor, lobby, doorways, rooms);

            // The scene is generated, so a fresh clone has no folder for it, and Unity only
            // returns false when it cannot save.
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("The scene could not be saved to " + ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("BREACH scene built: " + ScenePath);
        }

        private static void NameLayers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(GameLayers.Level).stringValue = "Level";
            layers.GetArrayElementAtIndex(GameLayers.Prop).stringValue = "Prop";
            layers.GetArrayElementAtIndex(GameLayers.Actor).stringValue = "Actor";
            layers.GetArrayElementAtIndex(GameLayers.Hitbox).stringValue = "Hitbox";
            layers.GetArrayElementAtIndex(GameLayers.Corpse).stringValue = "Corpse";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        // The compact HDR format looks the same and halves what every light costs in memory traffic,
        // which is what limits the frame rate on integrated graphics.
        private static void SetUpRendering()
        {
            foreach (GraphicsTier tier in new[] { GraphicsTier.Tier1, GraphicsTier.Tier2, GraphicsTier.Tier3 })
            {
                TierSettings settings = EditorGraphicsSettings.GetTierSettings(BuildTargetGroup.Standalone, tier);
                settings.hdr = true;
                settings.hdrMode = CameraHDRMode.R11G11B10;
                EditorGraphicsSettings.SetTierSettings(BuildTargetGroup.Standalone, tier, settings);
            }

            // The size integrated graphics can hold at 60 frames a second. A faster PC asks for more when it starts.
            PlayerSettings.defaultIsNativeResolution = false;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        }

        private static void BuildGame(Doorway lobbyDoor, Transform lobby, Doorway[] doorways, RoomTemplate[] rooms)
        {
            // Player: capsule on the root, camera and arms as children.
            var player = new GameObject("Player");
            player.layer = 2;
            player.transform.position = new Vector3(0f, 0.02f, -13.1f);
            var body = player.AddComponent<CharacterController>();
            body.height = 1.75f;
            body.radius = 0.4f;
            body.center = new Vector3(0f, 0.875f, 0f);
            body.stepOffset = 0.3f;
            // The default drops sub-millimetre moves, which stalls the player at high frame rates.
            body.minMoveDistance = 0f;

            var cameraObject = new GameObject("PlayerCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            cameraObject.layer = 2;
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var camera = cameraObject.GetComponent<Camera>();
            camera.fieldOfView = 72f;
            camera.nearClipPlane = 0.02f;
            camera.farClipPlane = 90f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.03f, 0.01f, 0.02f);
            camera.renderingPath = RenderingPath.DeferredShading;
            camera.allowHDR = true;
            var grade = cameraObject.AddComponent<CameraGrade>();
            Art.Set(grade, "material", Art.ShaderMat("Grade", "Hidden/Breach/Grade"));

            var lamps = cameraObject.AddComponent<LampPass>();
            Art.Set(lamps, "material", Art.ShaderMat("Lamps", "Hidden/Breach/Lamps"));

            Cast.Arms arms = Cast.BuildViewModel(cameraObject.transform);
            Transform hold = Art.Node(cameraObject.transform, "HoldAnchor", new Vector3(-0.19f, -0.13f, 0.4f));

            var controller = player.AddComponent<PlayerController>();
            Art.Set(controller, "viewCamera", camera);
            var breach = player.AddComponent<DualDoorBreach>();
            Art.Set(breach, "leftDoor", lobbyDoor.LeftLeaf);
            Art.Set(breach, "rightDoor", lobbyDoor.RightLeaf);
            Art.Set(breach, "leftOpenAngle", -100f);
            Art.Set(breach, "rightOpenAngle", 100f);
            Art.Set(breach, "doorSlideDistance", 0f);
            Art.Set(breach, "cameraShakeMagnitude", 1.4f);
            var weapon = player.AddComponent<PlayerWeapon>();
            Art.Set(weapon, "muzzle", arms.Muzzle);
            var melee = player.AddComponent<PlayerMelee>();
            Art.Set(melee, "holdAnchor", hold);
            var health = player.AddComponent<PlayerHealth>();
            var view = cameraObject.AddComponent<ViewModel>();
            Art.Set(view, "controller", controller);
            Art.Set(view, "weapon", weapon);
            Art.Set(view, "melee", melee);
            Art.Set(view, "gunArm", arms.GunArm);
            Art.Set(view, "offArm", arms.OffArm);
            Art.Set(view, "leg", arms.Leg);
            Art.Set(view, "muzzleFlash", arms.Flash);
            Art.Set(view, "drum", arms.Drum);
            // A soft fill so the arms and nearby faces stay readable.
            Rooms.Lamp(cameraObject.transform, new Vector3(-0.3f, 0.25f, -0.2f), "FFE2C0", 0.45f, 4.5f);

            var vfxObject = new GameObject("VFX");
            var vfx = vfxObject.AddComponent<VFXPool>();
            Art.Set(vfx, "tracerMaterial", Art.Mat("Tracer", "FFD36A", 0f, 0f, 4f));
            Art.Set(vfx, "chipMaterial", Art.Mat("Chip", "FFFFFF", 0f, 0.1f, 0.2f));
            Art.Set(vfx, "chipMesh", Art.Box(1f, 1f, 1f, 0.2f));

            var game = new GameObject("Game");
            var roomManager = game.AddComponent<RoomManager>();
            Art.Set(roomManager, "breachController", breach);
            Art.Set(roomManager, "player", controller);
            Art.Set(roomManager, "playerHealth", health);
            Art.Set(roomManager, "playerMelee", melee);
            Art.Set(roomManager, "lobbyDoor", lobbyDoor);
            Art.Set(roomManager, "doorways", doorways);
            Art.Set(roomManager, "rooms", rooms);
            Art.Set(roomManager, "lobbyLights", lobby.Find("Lights").gameObject);

            var ambushes = game.AddComponent<AmbushDirector>();
            Art.Set(ambushes, "roomManager", roomManager);
            Art.Set(ambushes, "player", controller);
            Art.Set(ambushes, "breachController", breach);

            var manager = game.AddComponent<GameManager>();
            Art.Set(manager, "ambushDirector", ambushes);
            Art.Set(manager, "breachController", breach);
            Art.Set(manager, "playerController", controller);
            Art.Set(manager, "roomManager", roomManager);
            Art.Set(manager, "weapon", weapon);
            Art.Set(manager, "melee", melee);
            Art.Set(manager, "playerHealth", health);

            var heat = game.AddComponent<HouseHeatController>();
            Art.Set(heat, "game", manager);
            var alarm = game.AddComponent<HouseAlarm>();
            Art.Set(alarm, "game", manager);
            Art.Set(alarm, "heat", heat);
            Art.Set(alarm, "rooms", roomManager);

            var feedback = game.AddComponent<FeedbackManager>();
            Art.Set(feedback, "breachController", breach);
            Art.Set(feedback, "gameManager", manager);
            Art.Set(feedback, "particleSource", Art.ShaderMat("ImpactBurst", "Particles/Standard Unlit"));
            // Lighter tint, so a kill does not wash out the fight.
            Art.Set(feedback, "vignetteOpacity", 0.16f);
            Art.Set(feedback, "mix", Tuning<BoothAudioSettings>("BoothAudio"));

            Canvas hud = BuildHud(manager);
            BreachBoothBuilder.Build(game, manager, hud);
            var feel = game.AddComponent<GameFeel>();
            Art.Set(feel, "settings", Tuning<GameFeelSettings>("GameFeel"));
            Art.Set(feel, "tuned", new UnityEngine.Object[]
            {
                breach, manager, controller, weapon, melee, feedback, hud.GetComponent<UIManager>(), hud.GetComponent<Breach.Booth.BoothHud>()
            });
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            // Mouse only: Space would otherwise also press whatever was clicked last, such as SAVE.
            events.GetComponent<EventSystem>().sendNavigationEvents = false;
        }

        // Made once and then left alone: it holds whatever has been tuned since.
        private static T Tuning<T>(string name) where T : ScriptableObject
        {
            string path = "Assets/Breach/Tuning/" + name + ".asset";
            var settings = AssetDatabase.LoadAssetAtPath<T>(path);
            if (settings == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                settings = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(settings, path);
            }

            return settings;
        }

        // ---- HUD -------------------------------------------------------------------

        internal static Canvas NewCanvas(string name, int order)
        {
            var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        internal static RectTransform Rect(Transform parent, GameObject child, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = child.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        private static CanvasGroup Panel(Transform parent, string name)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            var rect = panel.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return panel.GetComponent<CanvasGroup>();
        }

        internal static Image Box(Component parent, string name, Color color, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var box = new GameObject(name, typeof(RectTransform), typeof(Image));
            Rect(parent.transform, box, anchor, position, size);
            var image = box.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TextMeshProUGUI Text(Component parent, string name, string value, float size, Color color,
            Vector2 anchor, Vector2 position, Vector2 area, TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            Rect(parent.transform, label.gameObject, anchor, position, area);
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
            label.enableWordWrapping = false;
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return label;
        }

        // Dark edges, so a mark reads over a bright wall and a red screen alike.
        private static void Outline(TMP_Text label)
        {
            label.outlineWidth = 0.22f;
            label.outlineColor = new Color32(12, 0, 4, 255);
        }

        // White, as opaque as the shape says for each point of the screen.
        private static Sprite Rim(string name, Func<float, float, float> shape)
        {
            Texture2D texture = Art.Texture(name, (u, v) => new Color(1f, 1f, 1f, shape(u, v)));
            texture.wrapMode = TextureWrapMode.Clamp;
            Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            AssetDatabase.AddObjectToAsset(sprite, texture);
            return sprite;
        }

        // A key drawn as a key, with what it does beside it.
        private static void Keycap(Component parent, string key, string action, float y)
        {
            var corner = Vector2.zero;
            float width = Mathf.Max(60f, 34f + key.Length * 22f);
            Box(parent, "cap edge", Gold, corner, new Vector2(64f, y), new Vector2(width, 60f));
            Box(parent, "cap", new Color(0.13f, 0.05f, 0.07f), corner, new Vector2(68f, y + 4f), new Vector2(width - 8f, 52f));
            Text(parent, "key", key, 31f, Cream, corner, new Vector2(64f, y), new Vector2(width, 60f));
            Text(parent, "action", action, 42f, Cream, corner, new Vector2(344f, y), new Vector2(210f, 60f),
                TextAlignmentOptions.MidlineLeft);
        }

        private static Canvas BuildHud(GameManager manager)
        {
            Canvas canvas = NewCanvas("HUD", 10);
            var ui = canvas.gameObject.AddComponent<UIManager>();
            Art.Set(ui, "gameManager", manager);
            var middle = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            var bottom = new Vector2(0.5f, 0f);
            var topLeft = new Vector2(0f, 1f);
            var topRight = new Vector2(1f, 1f);

            // First, so everything else on the screen is drawn over it.
            Image comboPulse = Box(canvas, "ComboPulse", new Color(1f, 0.74f, 0.2f, 0f), middle, Vector2.zero, Vector2.zero);
            comboPulse.rectTransform.anchorMin = Vector2.zero;
            comboPulse.rectTransform.anchorMax = Vector2.one;
            // A band along the border, in the proportions of a wide screen.
            comboPulse.sprite = Rim("Edge", (u, v) => Mathf.SmoothStep(1f, 0f,
                Mathf.Min(Mathf.Min(u, 1f - u) * 16f / 9f, Mathf.Min(v, 1f - v)) / 0.14f));
            comboPulse.canvasRenderer.cullTransparentMesh = true;
            Image damage = Box(canvas, "Damage", new Color(0.75f, 0f, 0.02f, 0f), middle, Vector2.zero, Vector2.zero);
            damage.rectTransform.anchorMin = Vector2.zero;
            damage.rectTransform.anchorMax = Vector2.one;
            // Solid in the corners and clear in the middle, where the fight is.
            damage.sprite = Rim("Rim", (u, v) => Mathf.SmoothStep(0f, 1f,
                Mathf.InverseLerp(0.4f, 0.95f, new Vector2(u - 0.5f, v - 0.5f).magnitude * 1.414f)));
            Art.Set(ui, "damageOverlay", damage);

            // Title screen.
            CanvasGroup idle = Panel(canvas.transform, "Idle");
            Box(idle, "band", new Color(Backdrop.r, Backdrop.g, Backdrop.b, 0.97f), top, Vector2.zero, new Vector2(4000f, 300f));
            Box(idle, "rule", Gold, top, new Vector2(0f, -300f), new Vector2(4000f, 5f));
            TextMeshProUGUI title = Text(idle, "Title", "BREACH-9: ZERO HOUR", 104f, Gold, top, new Vector2(0f, -40f), new Vector2(1800f, 130f));
            title.fontStyle = FontStyles.Bold | FontStyles.Italic;
            Text(idle, "Place", "STEAL THE HOUSE.  SURVIVE 60 SECONDS.", 46f, Pink, top, new Vector2(0f, -168f), new Vector2(1600f, 56f));
            TextMeshProUGUI prompt = Text(idle, "Prompt", "", 34f, Cream, top, new Vector2(0f, -232f), new Vector2(1800f, 50f));
            Box(idle, "controls bg", Backdrop, new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(520f, 390f));
            // Only what a newcomer needs to start; the rest is prompted in play when it is useful.
            string[,] controls =
            {
                { "WASD", "MOVE" }, { "MOUSE", "AIM" }, { "LEFT CLICK", "SHOOT" }, { "F", "KICK" }, { "R / T", "RELOAD" }
            };
            for (int i = 0; i < controls.GetLength(0); i++)
            {
                Keycap(idle, controls[i, 0], controls[i, 1], 348f - i * 72f);
            }
            Box(idle, "board bg", Backdrop, new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(600f, 390f));
            Text(idle, "BoardTitle", "HOUSE LEGENDS", 28f, Gold, new Vector2(1f, 0f), new Vector2(-40f, 236f), new Vector2(600f, 40f));
            TextMeshProUGUI idleBoard = Text(idle, "Board", "NO RUNS YET", 26f, Cream, new Vector2(1f, 0f), new Vector2(-60f, 100f), new Vector2(560f, 130f));

            // In-run HUD.
            CanvasGroup playing = Panel(canvas.transform, "Playing");
            Box(playing, "score bg", Backdrop, topLeft, new Vector2(30f, -30f), new Vector2(430f, 150f));
            TextMeshProUGUI score = Text(playing, "Score", "SCORE  0", 46f, Gold, topLeft, new Vector2(52f, -42f), new Vector2(400f, 60f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI multiplier = Text(playing, "Multiplier", "ENTRY  x1", 28f, Cream, topLeft, new Vector2(52f, -106f), new Vector2(380f, 40f), TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI combo = Text(playing, "Combo", "", 56f, Pink, topLeft, new Vector2(40f, -196f), new Vector2(430f, 66f), TextAlignmentOptions.MidlineLeft);
            combo.fontStyle = FontStyles.Bold | FontStyles.Italic;
            // It grows with the streak: up and to the right, away from its bar.
            combo.rectTransform.pivot = Vector2.zero;
            combo.rectTransform.anchoredPosition = new Vector2(40f, -262f);
            Image comboBar = Box(playing, "ComboBar", Pink, topLeft, new Vector2(44f, -268f), new Vector2(300f, 8f));
            comboBar.rectTransform.pivot = new Vector2(0f, 1f);
            Box(playing, "timer bg", Backdrop, top, new Vector2(0f, -30f), new Vector2(300f, 146f));
            TextMeshProUGUI timer = Text(playing, "Timer", "60.0s", 68f, Cream, top, new Vector2(0f, -38f), new Vector2(260f, 84f));
            Box(playing, "kills bg", Backdrop, topRight, new Vector2(-30f, -30f), new Vector2(330f, 116f));
            TextMeshProUGUI kills = Text(playing, "Kills", "KILLS  0", 36f, Cream, topRight, new Vector2(-52f, -42f), new Vector2(300f, 46f), TextAlignmentOptions.MidlineRight);
            TextMeshProUGUI hostiles = Text(playing, "Hostiles", "HOSTILES  0", 30f, Pink, topRight, new Vector2(-52f, -92f), new Vector2(300f, 40f), TextAlignmentOptions.MidlineRight);
            TextMeshProUGUI feed = Text(playing, "Feed", "", 26f, Cream, topRight, new Vector2(-40f, -170f), new Vector2(620f, 190f), TextAlignmentOptions.TopRight);

            Box(playing, "health bg", Backdrop, Vector2.zero, new Vector2(30f, 30f), new Vector2(430f, 96f));
            TextMeshProUGUI healthText = Text(playing, "Health", "HEALTH  100", 30f, Cream, Vector2.zero, new Vector2(52f, 74f), new Vector2(380f, 40f), TextAlignmentOptions.MidlineLeft);
            Box(playing, "healthtrack", new Color(0f, 0f, 0f, 0.6f), Vector2.zero, new Vector2(52f, 52f), new Vector2(384f, 16f));
            Image healthFill = Box(playing, "healthfill", new Color(0.9f, 0.2f, 0.18f), Vector2.zero, new Vector2(52f, 52f), new Vector2(384f, 16f));
            Box(playing, "ammo bg", Backdrop, new Vector2(1f, 0f), new Vector2(-30f, 30f), new Vector2(300f, 96f));
            TextMeshProUGUI ammo = Text(playing, "Ammo", "8 / 8", 52f, Gold, new Vector2(1f, 0f), new Vector2(-52f, 46f), new Vector2(270f, 66f), TextAlignmentOptions.MidlineRight);

            TextMeshProUGUI crosshair = Text(playing, "Crosshair", "+", 40f, Cream, middle, Vector2.zero, new Vector2(60f, 60f));
            TextMeshProUGUI marker = Text(playing, "HitMarker", "×", 72f, Color.white, middle, new Vector2(0f, 2f), new Vector2(90f, 90f));
            marker.alpha = 0f;
            Outline(marker);
            TextMeshProUGUI hitLabel = Text(playing, "HitLabel", "", 34f, Color.white, middle, new Vector2(0f, -54f), new Vector2(500f, 44f));
            hitLabel.alpha = 0f;
            Outline(hitLabel);

            // Name and health of whoever is under the crosshair.
            var targetRoot = new GameObject("Target", typeof(RectTransform), typeof(CanvasGroup));
            Rect(playing.transform, targetRoot, middle, new Vector2(0f, 165f), new Vector2(240f, 50f));
            var targetPanel = targetRoot.GetComponent<CanvasGroup>();
            targetPanel.alpha = 0f;
            Component targetParent = targetRoot.transform;
            TextMeshProUGUI targetName = Text(targetParent, "Name", "", 24f, Cream, middle, new Vector2(0f, 10f), new Vector2(240f, 30f));
            Box(targetParent, "track", new Color(0f, 0f, 0f, 0.7f), middle, new Vector2(0f, -13f), new Vector2(204f, 14f));
            Image targetFill = Box(targetParent, "fill", new Color(0.95f, 0.22f, 0.18f), middle, new Vector2(0f, -13f), new Vector2(200f, 10f));
            // Drain from the right.
            targetFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            targetFill.rectTransform.anchoredPosition = new Vector2(-100f, -13f);
            TextMeshProUGUI popup = Text(playing, "KillPopup", "", 46f, Gold, middle, new Vector2(0f, -215f), new Vector2(900f, 80f));
            TextMeshProUGUI timeFeedback = Text(playing, "TimeFeedback", "", 34f, Color.green, top, new Vector2(236f, -60f), new Vector2(160f, 44f));
            TextMeshProUGUI breachPrompt = Text(playing, "BreachPrompt", "", 40f, Cream, bottom, new Vector2(0f, 170f), new Vector2(1400f, 56f));

            // Ambush warning, direction chevrons and the measured reaction. All clear of the crosshair.
            TextMeshProUGUI ambushAlert = Text(playing, "AmbushAlert", "", 38f, new Color(1f, 0.45f, 0.2f), top, new Vector2(0f, -196f), new Vector2(900f, 50f));
            TextMeshProUGUI readout = Text(playing, "ReactionReadout", "", 30f, new Color(0.55f, 0.95f, 1f), middle, new Vector2(0f, -122f), new Vector2(700f, 40f));
            var markers = new CanvasGroup[2];
            for (int i = 0; i < markers.Length; i++)
            {
                var root = new GameObject("ThreatMarker" + i, typeof(RectTransform), typeof(CanvasGroup));
                Rect(playing.transform, root, middle, Vector2.zero, new Vector2(80f, 40f));
                markers[i] = root.GetComponent<CanvasGroup>();
                markers[i].alpha = 0f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Image bar = Box(root.transform, "bar", new Color(1f, 0.28f, 0.12f), middle, new Vector2(side * 16f, 0f), new Vector2(44f, 10f));
                    bar.rectTransform.localEulerAngles = new Vector3(0f, 0f, -side * 32f);
                }
            }

            // Fills while R is held during a run.
            var restartRoot = new GameObject("Restart", typeof(RectTransform), typeof(CanvasGroup));
            Rect(playing.transform, restartRoot, bottom, new Vector2(0f, 234f), new Vector2(560f, 56f));
            var restart = restartRoot.GetComponent<CanvasGroup>();
            restart.alpha = 0f;
            Component restartParent = restartRoot.transform;
            Box(restartParent, "edge", Gold, middle, Vector2.zero, new Vector2(560f, 56f));
            Box(restartParent, "back", new Color(0.07f, 0.015f, 0.025f), middle, Vector2.zero, new Vector2(552f, 48f));
            Image restartFill = Box(restartParent, "fill", Pink, middle, Vector2.zero, new Vector2(552f, 48f));
            restartFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            restartFill.rectTransform.anchoredPosition = new Vector2(-276f, 0f);
            Text(restartParent, "Text", "HOLD  [R]  TO RESTART", 34f, Cream, middle, Vector2.zero, new Vector2(552f, 48f));

            // Knocked out: a moment of its own before the results.
            CanvasGroup knockout = Panel(canvas.transform, "Knockout");
            knockout.alpha = 0f;
            var blood = new Color(1f, 0.2f, 0.16f);
            Box(knockout, "band", Backdrop, middle, new Vector2(0f, 6f), new Vector2(4800f, 270f));
            Box(knockout, "rule", blood, middle, new Vector2(0f, 141f), new Vector2(4800f, 6f));
            Box(knockout, "rule", blood, middle, new Vector2(0f, -129f), new Vector2(4800f, 6f));
            Text(knockout, "Title", "KNOCKED OUT", 150f, blood, middle, new Vector2(0f, 36f), new Vector2(1700f, 170f))
                .fontStyle = FontStyles.Bold | FontStyles.Italic;
            TextMeshProUGUI knockoutTime = Text(knockout, "Left", "", 46f, Cream, middle, new Vector2(0f, -78f), new Vector2(1600f, 58f));

            // Results.
            CanvasGroup end = Panel(canvas.transform, "EndScreen");
            Box(end, "shade", new Color(0.04f, 0.005f, 0.015f, 0.93f), middle, Vector2.zero, new Vector2(4000f, 2400f));
            TextMeshProUGUI over = Text(end, "Over", "", 44f, Gold, top, new Vector2(0f, -26f), new Vector2(1600f, 64f));
            over.fontStyle = FontStyles.Bold | FontStyles.Italic;
            TextMeshProUGUI finalScore = Text(end, "Final", "FINAL SCORE  0", 80f, Cream, top, new Vector2(0f, -84f), new Vector2(1500f, 100f));
            var statPosition = new Vector2(-400f, -78f);
            Func<string, string, float, Color, float, TextMeshProUGUI> stat = (name, value, size, color, y) =>
                Text(end, name, value, size, color, middle, statPosition + new Vector2(0f, y), new Vector2(720f, size + 8f));
            TextMeshProUGUI totalKills = stat("TotalKills", "TOTAL ELIMINATIONS  0", 32f, Cream, 216f);
            TextMeshProUGUI bestCombo = stat("BestCombo", "BEST COMBO  x0", 42f, Pink, 172f);
            TextMeshProUGUI accuracy = stat("Accuracy", "ACCURACY  0%", 28f, Cream, 130f);
            TextMeshProUGUI roomsCleared = stat("Rooms", "ROOMS CLEARED  0", 28f, Cream, 98f);
            stat("ThreatHeader", "- UNDER THREAT -", 24f, Gold, 52f);
            TextMeshProUGUI reaction = stat("AverageReaction", "AVG REACTION  --", 32f, Cream, 14f);
            TextMeshProUGUI fastest = stat("FastestReaction", "FASTEST  --", 28f, Cream, -24f);
            TextMeshProUGUI takedown = stat("Takedown", "AVG TAKEDOWN  --", 28f, Cream, -60f);
            TextMeshProUGUI bestRoom = stat("BestRoom", "BEST ROOM  --", 28f, Cream, -96f);
            TextMeshProUGUI ambushStats = stat("Ambushes", "AMBUSHES  0", 28f, Cream, -132f);
            Text(end, "InitialsLabel", "SIGN THE BOOK - 3 INITIALS", 24f, Gold, middle, statPosition + new Vector2(0f, -190f), new Vector2(620f, 32f));

            GameObject inputObject = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            Rect(end.transform, inputObject, middle, statPosition + new Vector2(-110f, -250f), new Vector2(200f, 64f));
            var input = inputObject.GetComponent<TMP_InputField>();
            input.characterLimit = 3;
            input.characterValidation = TMP_InputField.CharacterValidation.Alphanumeric;
            input.textComponent.fontSize = 40f;
            input.textComponent.color = Color.black;
            input.textComponent.alignment = TextAlignmentOptions.Center;
            inputObject.GetComponent<Image>().color = Cream;
            ((TextMeshProUGUI)input.placeholder).text = "AAA";

            GameObject buttonObject = TMP_DefaultControls.CreateButton(new TMP_DefaultControls.Resources());
            Rect(end.transform, buttonObject, middle, statPosition + new Vector2(110f, -250f), new Vector2(200f, 64f));
            buttonObject.GetComponent<Image>().color = Gold;
            var buttonLabel = buttonObject.GetComponentInChildren<TMP_Text>();
            buttonLabel.text = "SAVE";
            buttonLabel.fontSize = 34f;
            buttonLabel.color = Color.black;

            TextMeshProUGUI saveStatus = Text(end, "SaveStatus", "", 24f, Pink, middle, statPosition + new Vector2(400f, -250f), new Vector2(360f, 64f), TextAlignmentOptions.MidlineLeft);
            Text(end, "BoardTitle", "LOCAL LEADERBOARD", 34f, Gold, middle, new Vector2(400f, 130f), new Vector2(720f, 44f));
            TextMeshProUGUI endBoard = Text(end, "Board", "NO RUNS YET", 28f, Cream, middle, new Vector2(400f, -130f), new Vector2(720f, 440f), TextAlignmentOptions.Top);
            TextMeshProUGUI autoReset = Text(end, "AutoReset", "", 26f, Cream, bottom, new Vector2(0f, 46f), new Vector2(800f, 36f));
            var replayRoot = new GameObject("Replay", typeof(RectTransform), typeof(CanvasGroup));
            Rect(end.transform, replayRoot, middle, new Vector2(400f, -318f), new Vector2(620f, 76f));
            Image replayBack = Box(replayRoot.transform, "back", Gold, middle, Vector2.zero, new Vector2(620f, 76f));
            replayBack.raycastTarget = true;
            var replayButton = replayBack.gameObject.AddComponent<Button>();
            Text(replayRoot.transform, "Text", "[R] / [SPACE] PLAY AGAIN", 42f, new Color(0.1f, 0.02f, 0.03f), middle,
                Vector2.zero, new Vector2(610f, 70f)).GetComponent<Shadow>().enabled = false;

            object[][] wiring =
            {
                new object[] { "idlePanel", idle }, new object[] { "playingPanel", playing }, new object[] { "endScreenPanel", end },
                new object[] { "idleTitleText", title }, new object[] { "idlePromptText", prompt }, new object[] { "idleLeaderboardText", idleBoard },
                new object[] { "timerText", timer }, new object[] { "scoreText", score }, new object[] { "comboText", combo },
                new object[] { "entryMultiplierText", multiplier }, new object[] { "remainingHostilesText", hostiles },
                new object[] { "crosshairText", crosshair }, new object[] { "timeFeedbackText", timeFeedback },
                new object[] { "finalScoreText", finalScore }, new object[] { "averageReactionText", reaction },
                new object[] { "accuracyText", accuracy }, new object[] { "roomsClearedText", roomsCleared },
                new object[] { "endLeaderboardText", endBoard }, new object[] { "autoResetText", autoReset },
                new object[] { "saveStatusText", saveStatus }, new object[] { "initialsInputField", input },
                new object[] { "saveButton", buttonObject.GetComponent<Button>() }, new object[] { "killsText", kills },
                new object[] { "ammoText", ammo }, new object[] { "healthText", healthText }, new object[] { "killPopupText", popup },
                new object[] { "killFeedText", feed }, new object[] { "breachPromptText", breachPrompt },
                new object[] { "hitMarkerText", marker }, new object[] { "hitLabelText", hitLabel },
                new object[] { "targetPanel", targetPanel }, new object[] { "targetNameText", targetName },
                new object[] { "targetFill", targetFill.rectTransform }, new object[] { "totalKillsText", totalKills },
                new object[] { "bestComboText", bestCombo }, new object[] { "healthFill", healthFill.rectTransform },
                new object[] { "comboFill", comboBar.rectTransform }, new object[] { "ambushAlertText", ambushAlert },
                new object[] { "reactionText", readout }, new object[] { "threatMarkers", markers },
                new object[] { "fastestReactionText", fastest }, new object[] { "takedownText", takedown },
                new object[] { "bestRoomText", bestRoom }, new object[] { "ambushStatsText", ambushStats },
                new object[] { "endHeadlineText", over }, new object[] { "replayPanel", replayRoot.GetComponent<CanvasGroup>() },
                new object[] { "replayButton", replayButton },
                new object[] { "knockoutPanel", knockout }, new object[] { "knockoutTimeText", knockoutTime },
                new object[] { "restartPanel", restart }, new object[] { "restartFill", restartFill.rectTransform },
                new object[] { "comboPulse", comboPulse }, new object[] { "comboBar", comboBar }
            };
            foreach (object[] pair in wiring)
            {
                Art.Set(ui, (string)pair[0], pair[1]);
            }

            // Scale the fill bars from their left edge.
            healthFill.rectTransform.pivot = Vector2.zero;
            return canvas;
        }
    }
}
