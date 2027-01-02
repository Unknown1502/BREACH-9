using System.Collections.Generic;
using Breach.Core;
using Breach.Enemies;
using Breach.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    // Seven authored rooms laid out as a loop on an 18 m grid, plus the entrance lobby.
    // Casino (0,0) > VIP (0,18) > Hotel (18,18) > Gambling den (36,18) > Back office (54,18)
    // > Loading area (two cells, centred 45,0) > Vault (18,0) > Casino.
    internal static class Rooms
    {
        public const float Half = 9f;
        private const float Height = 4.2f;
        private const float DoorWidth = 3f;
        private const float DoorHeight = 3f;

        private sealed class Room
        {
            public Transform Root, Lights, Spawns, Covers, Entrances, Cast;
            public readonly List<PhysicsProp> Props = new List<PhysicsProp>();
            public LootObjective Loot;
        }

        // ---- shell ---------------------------------------------------------------

        private static GameObject Block(Transform parent, string name, Material material, Vector3 center, Vector3 size,
            bool collide = true, float bevel = 0.01f)
        {
            GameObject block = Art.Part(parent, name, Art.Box(size.x, size.y, size.z, bevel), material, center);
            if (collide)
            {
                block.AddComponent<BoxCollider>().size = size;
                block.layer = GameLayers.Level;
            }

            return block;
        }

        // Side 0 north, 1 east, 2 south, 3 west. a..b runs along that wall.
        private static void WallSegment(Transform parent, int side, float a, float b, Material wall, bool panelled)
        {
            float width = b - a;
            if (width <= 0.05f)
            {
                return;
            }

            Transform node = Art.Node(parent, "Wall" + side, Vector3.zero, new Vector3(0f, side * 90f, 0f));
            float mid = (a + b) * 0.5f;
            Block(node, "wall", wall, new Vector3(mid, Height * 0.5f, Half - 0.15f), new Vector3(width, Height, 0.3f));
            if (!panelled)
            {
                return;
            }

            float face = Half - 0.315f;
            Block(node, "wainscot", Kit.DarkWood, new Vector3(mid, 0.6f, face), new Vector3(width, 1.2f, 0.03f), false);
            Block(node, "rail", Kit.Brass, new Vector3(mid, 1.23f, face - 0.015f), new Vector3(width, 0.07f, 0.06f), false);
            Block(node, "skirting", Kit.Black, new Vector3(mid, 0.08f, face - 0.02f), new Vector3(width, 0.16f, 0.05f), false);
            Block(node, "crown", Kit.DarkWood, new Vector3(mid, Height - 0.12f, face - 0.05f), new Vector3(width, 0.22f, 0.14f), false, 0.04f);
            Block(node, "trim", Kit.Gold, new Vector3(mid, Height - 0.27f, face - 0.02f), new Vector3(width, 0.035f, 0.05f), false);
            int panels = Mathf.FloorToInt(width / 1.5f);
            for (int i = 0; i < panels; i++)
            {
                float x = a + (i + 0.5f) * width / panels;
                Block(node, "panel", Kit.Wood, new Vector3(x, 0.66f, face - 0.02f), new Vector3(width / panels - 0.34f, 0.68f, 0.02f), false);
            }
        }

        private static void Shell(Room room, Material floor, Material wall, bool panelled, params int[] openings)
        {
            var doors = new HashSet<int>(openings);
            Block(room.Root, "Floor", floor, new Vector3(0f, -0.15f, 0f), new Vector3(Half * 2f, 0.3f, Half * 2f));
            Block(room.Root, "Ceiling", Kit.Ceiling, new Vector3(0f, Height + 0.15f, 0f), new Vector3(Half * 2f, 0.3f, Half * 2f));
            for (int i = -2; i <= 2; i++)
            {
                Block(room.Root, "beam", Kit.DarkWood, new Vector3(i * 3.5f, Height - 0.09f, 0f), new Vector3(0.22f, 0.18f, 17.3f), false);
                Block(room.Root, "beam", Kit.DarkWood, new Vector3(0f, Height - 0.1f, i * 3.5f), new Vector3(17.3f, 0.16f, 0.22f), false);
            }

            for (int side = 0; side < 4; side++)
            {
                // North/south run the full width; east/west fit between them.
                float limit = side % 2 == 0 ? Half : Half - 0.3f;
                if (!doors.Contains(side))
                {
                    WallSegment(room.Root, side, -limit, limit, wall, panelled);
                    continue;
                }

                float gap = DoorWidth * 0.5f;
                WallSegment(room.Root, side, -limit, -gap, wall, panelled);
                WallSegment(room.Root, side, gap, limit, wall, panelled);
                Transform node = Art.Node(room.Root, "Lintel" + side, Vector3.zero, new Vector3(0f, side * 90f, 0f));
                Block(node, "lintel", wall, new Vector3(0f, (Height + DoorHeight) * 0.5f, Half - 0.15f),
                    new Vector3(DoorWidth, Height - DoorHeight, 0.3f));
            }
        }

        private static Room NewRoom(string name, Vector3 origin)
        {
            var root = new GameObject(name).transform;
            root.position = origin;
            return new Room
            {
                Root = root,
                Lights = Art.Node(root, "Lights", Vector3.zero),
                Spawns = Art.Node(root, "SpawnPoints", Vector3.zero),
                Covers = Art.Node(root, "CoverPoints", Vector3.zero),
                Entrances = Art.Node(root, "AmbushPoints", Vector3.zero),
                Cast = Art.Node(root, "Cast", Vector3.zero)
            };
        }

        public static Light Lamp(Transform parent, Vector3 position, string color, float intensity, float range, bool shadows = false)
        {
            var light = new GameObject("Light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = Art.Hex(color);
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.8f;
            light.shadowBias = 0.08f;
            light.shadowNormalBias = 0.3f;
            return light;
        }

        public static TextMeshPro Sign(Transform parent, string text, Vector3 position, float yaw, float size, string color, float glow)
        {
            var label = new GameObject("Sign " + text).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = position;
            label.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            label.rectTransform.sizeDelta = new Vector2(12f, 2f);
            label.alignment = TextAlignmentOptions.Center;
            label.fontStyle = FontStyles.Bold | FontStyles.Italic;
            label.enableWordWrapping = false;
            label.fontSize = size;
            label.text = text;
            string path = Art.Root + "/Materials/Neon_" + color + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(label.font.material);
                Color hdr = Art.Hex(color) * glow;
                hdr.a = 1f;
                material.SetColor(ShaderUtilities.ID_FaceColor, hdr);
                AssetDatabase.CreateAsset(material, path);
            }

            label.fontSharedMaterial = material;
            return label;
        }

        private static void Neon(Room room, string text, Vector3 position, float yaw, string color)
        {
            Sign(room.Root, text, position, yaw, 7f, color, 2.4f);
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
            Lamp(room.Lights, position - facing * Vector3.forward * 0.7f, color, 1.6f, 6f);
            // Brass backing bars, so the sign is mounted rather than floating.
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject bar = Art.Part(room.Root, "signbar", Art.Box(4.4f, 0.04f, 0.04f, 0.01f), Kit.Brass,
                    position + facing * Vector3.forward * 0.04f + Vector3.up * side * 0.48f);
                bar.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            }
        }

        private static GameObject Furnish(Room room, GameObject prefab, float x, float z, float yaw = 0f, float y = 0f)
        {
            return Kit.Spawn(room.Root, prefab, new Vector3(x, y, z), yaw);
        }

        private static void Prop(Room room, GameObject prefab, float x, float z, float yaw = 0f, float y = 0f)
        {
            GameObject instance = Kit.Spawn(room.Root, prefab, new Vector3(x, y + 0.005f, z), yaw);
            room.Props.Add(instance.GetComponent<PhysicsProp>());
        }

        private static void Points(Transform parent, params float[] xz)
        {
            for (int i = 0; i < xz.Length; i += 2)
            {
                Art.Node(parent, "P" + i / 2, new Vector3(xz[i], 0f, xz[i + 1]));
            }
        }

        // Where an ambush can step out. Yaw is the direction of that step; a framed entrance also
        // gets the staff door behind it.
        private static void Entrance(Room room, string name, float x, float z, float yaw, bool framed = false)
        {
            Transform point = Art.Node(room.Entrances, "Door" + name, new Vector3(x, 0f, z), new Vector3(0f, yaw, 0f));
            if (framed)
            {
                Vector3 behind = point.localPosition - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.76f;
                Kit.Spawn(room.Root, Kit.SideDoor(), behind, yaw);
            }
        }

        private static void Ceilings(Room room, string color, float intensity)
        {
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    Lamp(room.Lights, new Vector3(x * 4.6f, 3.35f, z * 4.6f), color, intensity, 10f, x == z);
                    Art.Part(room.Root, "fixture", Art.Cylinder(0.22f, 0.07f, 18), Kit.LampGlow, new Vector3(x * 4.6f, Height - 0.19f, z * 4.6f));
                }
            }
        }

        private static RoomTemplate Finish(Room room, string displayName, Doorway exit)
        {
            var enemies = new List<EnemyAI>();
            var civilians = new List<CivilianAI>();
            var decoys = new List<Actor>();
            for (int i = 0; i < EncounterPlan.PoolPerArchetype + EncounterPlan.ReservePerArchetype; i++)
            {
                foreach (GameObject prefab in new[] { Cast.Gunman(), Cast.Bruiser(), Cast.Runner() })
                {
                    enemies.Add(Kit.Spawn(room.Cast, prefab, Vector3.zero).GetComponent<EnemyAI>());
                }
            }

            for (int i = 0; i < 2; i++)
            {
                civilians.Add(Kit.Spawn(room.Cast, Cast.Civilian(i), Vector3.zero).GetComponent<CivilianAI>());
            }

            decoys.Add(Kit.Spawn(room.Cast, Cast.Decoy(), Vector3.zero).GetComponent<Actor>());
            foreach (Transform member in room.Cast)
            {
                member.gameObject.SetActive(false);
            }

            var template = room.Root.gameObject.AddComponent<RoomTemplate>();
            Art.Set(template, "displayName", displayName);
            Art.Set(template, "exit", exit);
            Art.Set(template, "lights", room.Lights.gameObject);
            Art.Set(template, "spawnPoints", Children(room.Spawns));
            Art.Set(template, "coverPoints", Children(room.Covers));
            Art.Set(template, "ambushPoints", Children(room.Entrances));
            Art.Set(template, "enemies", enemies.ToArray());
            Art.Set(template, "civilians", civilians.ToArray());
            Art.Set(template, "decoys", decoys.ToArray());
            Art.Set(template, "props", room.Props.ToArray());
            Art.Set(template, "loot", room.Loot);
            // Between the inner faces of the walls, floor and ceiling.
            Bounds floor = room.Root.Find("Floor").GetComponent<Renderer>().bounds;
            var inside = new Bounds(new Vector3(floor.center.x, Height * 0.5f, floor.center.z),
                new Vector3(floor.size.x - 0.6f, Height, floor.size.z - 0.6f));
            Art.Set(template, "inside", inside);
            Art.Set(template, "interior", Interior(room, inside));
            Settle(room);
            PrefabUtility.SaveAsPrefabAssetAndConnect(room.Root.gameObject,
                Art.Root + "/Prefabs/Room_" + displayName + ".prefab", InteractionMode.AutomatedAction);
            return template;
        }

        // Scenery that never moves is drawn in batches. Trim lying flat on a wall or ceiling casts no
        // shadow anyone can see, but would be drawn into every shadow map.
        private static readonly HashSet<string> FlatTrim =
            new HashSet<string> { "wainscot", "rail", "skirting", "crown", "trim", "panel", "beam" };

        private static void Settle(Room room)
        {
            foreach (MeshRenderer part in room.Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.transform.IsChildOf(room.Cast) || part.GetComponentInParent<PhysicsProp>() != null ||
                    part.GetComponentInParent<LootObjective>() != null || part.GetComponent<TMP_Text>() != null)
                {
                    continue;
                }

                // Fixed scenery is drawn where it was built. A door leaf swings, and would still be drawn shut.
                var door = part.GetComponentInParent<Doorway>();
                if (door == null || part.transform.parent == door.transform)
                {
                    GameObjectUtility.SetStaticEditorFlags(part.gameObject, StaticEditorFlags.BatchingStatic);
                }

                if (FlatTrim.Contains(part.name))
                {
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
        }

        // The furniture and fittings. The cast and the props move, so the template looks after those itself.
        private static Renderer[] Interior(Room room, Bounds inside)
        {
            inside.Expand(0.01f);
            var list = new List<Renderer>();
            foreach (Renderer part in room.Root.GetComponentsInChildren<Renderer>(true))
            {
                if (part.GetComponentInParent<PhysicsProp>() == null && !part.transform.IsChildOf(room.Cast) &&
                    inside.Contains(part.bounds.min) && inside.Contains(part.bounds.max))
                {
                    list.Add(part);
                }
            }

            return list.ToArray();
        }

        private static Transform[] Children(Transform parent)
        {
            var list = new Transform[parent.childCount];
            for (int i = 0; i < list.Length; i++)
            {
                list[i] = parent.GetChild(i);
            }

            return list;
        }

        // ---- doors ---------------------------------------------------------------

        public static Doorway Door(Transform parent, string name, Vector3 worldPosition, float yaw)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = worldPosition;
            root.rotation = Quaternion.Euler(0f, yaw, 0f);
            var leaves = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                leaves[i] = Art.Node(root, i == 0 ? "LeftLeaf" : "RightLeaf", new Vector3(side * DoorWidth * 0.5f, 0f, 0.3f));
                float mid = -side * 0.745f;
                Block(leaves[i], "leaf", Kit.DarkWood, new Vector3(mid, 1.495f, 0f), new Vector3(1.48f, 2.97f, 0.1f)).layer = 0;
                for (int face = -1; face <= 1; face += 2)
                {
                    Block(leaves[i], "upholstery", Kit.Velvet, new Vector3(mid, 2.05f, face * 0.062f), new Vector3(1.1f, 1.35f, 0.03f), false, 0.015f);
                    Block(leaves[i], "kickplate", Kit.Brass, new Vector3(mid, 0.28f, face * 0.058f), new Vector3(1.32f, 0.4f, 0.02f), false);
                    Block(leaves[i], "lowerpanel", Kit.Wood, new Vector3(mid, 0.92f, face * 0.06f), new Vector3(1.1f, 0.62f, 0.025f), false);
                    Art.Part(leaves[i], "porthole", Art.Cylinder(0.22f, 0.02f, 24), Kit.Brass, new Vector3(mid, 2.2f, face * 0.085f), new Vector3(90f, 0f, 0f));
                    Art.Part(leaves[i], "glass", Art.Cylinder(0.16f, 0.02f, 24), Kit.AmberGlow, new Vector3(mid, 2.2f, face * 0.095f), new Vector3(90f, 0f, 0f));
                    Art.Part(leaves[i], "handle", Art.Cylinder(0.025f, 0.45f, 8), Kit.Gold, new Vector3(-side * 1.33f, 1.25f, face * 0.11f));
                }
            }

            for (int side = -1; side <= 1; side += 2)
            {
                Block(root, "jamb", Kit.Brass, new Vector3(side * 1.56f, 1.5f, 0f), new Vector3(0.1f, 3f, 0.64f), false);
            }

            Block(root, "header", Kit.Brass, new Vector3(0f, 3.05f, 0f), new Vector3(3.22f, 0.12f, 0.66f), false);
            var door = root.gameObject.AddComponent<Doorway>();
            Art.Set(door, "leftLeaf", leaves[0]);
            Art.Set(door, "rightLeaf", leaves[1]);
            return door;
        }

        // ---- lobby ---------------------------------------------------------------

        public static Transform Lobby()
        {
            var root = new GameObject("Lobby").transform;
            Transform lights = Art.Node(root, "Lights", Vector3.zero);
            Block(root, "Floor", Kit.Marble, new Vector3(0f, -0.15f, -12.15f), new Vector3(9.6f, 0.3f, 6.3f));
            Block(root, "runner", Kit.Velvet, new Vector3(0f, 0.008f, -12.1f), new Vector3(2.6f, 0.012f, 6f), false, 0f);
            Block(root, "Ceiling", Kit.Ceiling, new Vector3(0f, 4.35f, -12.15f), new Vector3(9.6f, 0.3f, 6.3f));
            Block(root, "west", Kit.Wallpaper, new Vector3(-4.65f, 2.1f, -12.15f), new Vector3(0.3f, 4.2f, 6.3f));
            Block(root, "east", Kit.Wallpaper, new Vector3(4.65f, 2.1f, -12.15f), new Vector3(0.3f, 4.2f, 6.3f));
            Block(root, "south", Kit.Wallpaper, new Vector3(0f, 2.1f, -15.45f), new Vector3(9.6f, 4.2f, 0.3f));
            for (int side = -1; side <= 1; side += 2)
            {
                Block(root, "wainscot", Kit.DarkWood, new Vector3(side * 4.48f, 0.6f, -12.15f), new Vector3(0.05f, 1.2f, 6f), false);
                Block(root, "rail", Kit.Brass, new Vector3(side * 4.45f, 1.23f, -12.15f), new Vector3(0.07f, 0.07f, 6f), false);
                // The casino wall seen from the lobby.
                Block(root, "frontwainscot", Kit.DarkWood, new Vector3(side * 3f, 0.6f, -9.03f), new Vector3(2.9f, 1.2f, 0.05f), false);
                Block(root, "frontrail", Kit.Brass, new Vector3(side * 3f, 1.23f, -9.05f), new Vector3(2.9f, 0.07f, 0.07f), false);
                Kit.Spawn(root, Kit.Sconce(), new Vector3(side * 2.3f, 2.2f, -9.02f), 180f);
                Kit.Spawn(root, Kit.Plant(), new Vector3(side * 3.8f, 0f, -9.8f));
                Kit.Spawn(root, Kit.Painting(side + 1), new Vector3(side * 4.46f, 2.3f, -12f), side < 0 ? 90f : -90f);
                Lamp(lights, new Vector3(side * 2.6f, 2.5f, -9.8f), "FFB867", 1.3f, 5f);
            }

            // Behind the player, so it does not sit underneath the title screen.
            Sign(root, "BREACH-9", new Vector3(0f, 3.2f, -15.27f), 180f, 6f, "FF3D9A", 2.4f);
            Lamp(lights, new Vector3(0f, 3.4f, -12f), "FFC98A", 1.15f, 8f, true);
            return root;
        }

        // ---- the rooms -------------------------------------------------------------

        public static RoomTemplate Casino(Doorway exit)
        {
            Room room = NewRoom("CasinoFloor", Vector3.zero);
            Shell(room, Kit.Carpet, Kit.Wallpaper, true, 0, 1, 2);
            Ceilings(room, "FFBE72", 1.4f);
            exit.transform.SetParent(room.Root, true);

            Furnish(room, Kit.PokerTable(), -4f, -2.4f);
            Furnish(room, Kit.PokerTable(), 3.8f, 3.2f);
            Furnish(room, Kit.Blackjack(), -3.8f, 4.6f);
            foreach (float z in new[] { -6.2f, -5.1f, -4f, 0.2f, 1.3f, 2.4f, 3.5f })
            {
                Furnish(room, Kit.SlotMachine(), -8.1f, z, 90f);
            }

            foreach (float x in new[] { 3.6f, 4.7f, 5.8f, 6.9f })
            {
                Furnish(room, Kit.SlotMachine(), x, -8.15f);
            }

            Furnish(room, Kit.Sofa(), 7.6f, -4.6f, -90f);
            Furnish(room, Kit.Pillar(), 5.8f, 6.4f);
            Furnish(room, Kit.Pillar(), -6f, 6.8f);
            Furnish(room, Kit.Pillar(), 4.8f, -2.6f);
            Furnish(room, Kit.Plant(), 8f, 8f);
            Furnish(room, Kit.Plant(), -8f, 8f);
            Furnish(room, Kit.Chandelier(), -4f, -2.4f, 0f, 4.2f);
            Furnish(room, Kit.Chandelier(), 3.8f, 3.2f, 0f, 4.2f);
            Lamp(room.Lights, new Vector3(-4f, 2.7f, -2.4f), "FFD9A0", 0.9f, 5f);
            Lamp(room.Lights, new Vector3(3.8f, 2.7f, 3.2f), "FFD9A0", 0.9f, 5f);
            Furnish(room, Kit.Painting(0), 8.66f, 4.5f, -90f, 2.3f);
            Furnish(room, Kit.Painting(1), 5f, 8.66f, 180f, 2.3f);
            Neon(room, "LUCKY NINE", new Vector3(-4.8f, 3.05f, 8.58f), 0f, "FF2A2A");
            Neon(room, "CASHIER", new Vector3(8.58f, 3.05f, -4.6f), 90f, "3DE7FF");
            Neon(room, "JACKPOT", new Vector3(-8.58f, 3.1f, -1.9f), -90f, "FFAA22");

            Prop(room, Kit.Chair(), -4.6f, -1.2f, 180f);
            Prop(room, Kit.Chair(), -3.2f, -3.6f, 10f);
            Prop(room, Kit.Chair(), 3f, 2f, 0f);
            Prop(room, Kit.Chair(), 4.6f, 4.4f, 180f);
            Prop(room, Kit.Chair(), -3.2f, 3.2f, 0f);
            Prop(room, Kit.Chair(), -1.2f, -5f, 35f);
            Prop(room, Kit.Stool(), -7f, -5.1f);
            Prop(room, Kit.Stool(), -7f, 1.3f);
            Prop(room, Kit.SideTable(), 6.3f, -4.6f);
            Prop(room, Kit.Bottle(0), 6.3f, -4.45f, 0f, 0.69f);
            Prop(room, Kit.Bottle(1), 6.2f, -4.8f, 0f, 0.69f);
            Prop(room, Kit.PoolCue(), 1.8f, -3.4f, 60f);
            Prop(room, Kit.Lamp(), -6.6f, -7.4f);

            Points(room.Spawns, -4f, 0.4f, 0f, 2f, 3.8f, 0.9f, 6.5f, 5f, 0f, 6.8f, -6.4f, 5.6f,
                -6f, -0.8f, 5f, -0.8f, -1f, 4.2f, 1f, -0.4f, -2f, -5.6f, 2f, 5.6f);
            Points(room.Covers, -4f, -1.2f, -4f, -3.65f, 3.8f, 4.4f, 3.8f, 1.95f, -3.8f, 5.6f,
                5.8f, 7.2f, -6f, 7.6f, 4.8f, -1.7f);
            Entrance(room, "West", -7.94f, -2f, 90f, true);
            Entrance(room, "North", 3.2f, 7.94f, 180f, true);
            Entrance(room, "East", 7.94f, -6.8f, 270f, true);
            Entrance(room, "South", -4f, -7.94f, 0f, true);
            return Finish(room, "Casino", exit);
        }

        public static RoomTemplate Vip(Doorway exit)
        {
            Room room = NewRoom("VipLounge", new Vector3(0f, 0f, 18f));
            Shell(room, Kit.VipCarpet, Kit.VipWall, true, 1, 2);
            Ceilings(room, "F09AC4", 1.45f);
            exit.transform.SetParent(room.Root, true);
            Lamp(room.Lights, new Vector3(-1.5f, 3f, 6.8f), "FFA64A", 2f, 7f, true);

            Furnish(room, Kit.BarCounter(), -1.5f, 5.6f);
            Furnish(room, Kit.BackBar(), -1.5f, 8.45f, 180f);
            Furnish(room, Kit.Sofa(), -8f, -2.6f, 90f);
            Furnish(room, Kit.Sofa(), -8f, 1.4f, 90f);
            Furnish(room, Kit.Sofa(), 4.8f, -8f);
            Furnish(room, Kit.Sofa(), 8f, 5.4f, -90f);
            foreach (float[] wall in new[] { new[] { -3.4f, -1.2f }, new[] { 3.2f, 1.6f } })
            {
                Block(room.Root, "divider", Kit.VelvetDark, new Vector3(wall[0], 0.65f, wall[1]), new Vector3(3f, 1.3f, 0.34f), true, 0.08f);
                Block(room.Root, "dividercap", Kit.Brass, new Vector3(wall[0], 1.33f, wall[1]), new Vector3(3.1f, 0.07f, 0.4f), false);
            }

            Furnish(room, Kit.Pillar(), 5.4f, 4f);
            Furnish(room, Kit.Pillar(), -5.4f, -5.6f);
            Furnish(room, Kit.Plant(), 8f, -8f);
            Furnish(room, Kit.Plant(), -8f, 8f);
            Furnish(room, Kit.Chandelier(), 0f, 0f, 0f, 4.2f);
            Furnish(room, Kit.Painting(2), -8.66f, -0.6f, 90f, 2.4f);
            Furnish(room, Kit.Sconce(), 4f, -8.68f, 0f, 2.3f);
            Furnish(room, Kit.Sconce(), -4f, -8.68f, 0f, 2.3f);
            Neon(room, "VELVET ROOM", new Vector3(-8.58f, 3.2f, 3.6f), -90f, "FF3D9A");
            Neon(room, "COCKTAILS", new Vector3(5.4f, 3f, 8.58f), 0f, "3DE7FF");

            foreach (float x in new[] { -4.6f, -3f, -1.4f, 0.2f, 1.8f })
            {
                Prop(room, Kit.Stool(), x, 4.6f);
            }

            for (int i = 0; i < 6; i++)
            {
                Prop(room, Kit.Bottle(i), -4.2f + i * 1.15f, 5.55f, 0f, 1.2f);
            }

            Prop(room, Kit.SideTable(), -6.4f, -2.6f);
            Prop(room, Kit.SideTable(), -6.4f, 1.4f);
            Prop(room, Kit.SideTable(), 4.8f, -6.4f);
            Prop(room, Kit.Bottle(1), -6.4f, -2.5f, 0f, 0.69f);
            Prop(room, Kit.Bottle(0), -6.3f, 1.5f, 0f, 0.69f);
            Prop(room, Kit.Lamp(), 4.8f, -6.4f, 0f, 0.69f);
            Prop(room, Kit.Chair(), 2f, -3.4f, -30f);
            Prop(room, Kit.Chair(), -1.6f, 2.2f, 140f);
            Prop(room, Kit.Chair(), 6f, 1f, -100f);
            Prop(room, Kit.PoolCue(), -2.2f, -3.6f, -25f);

            Points(room.Spawns, -3f, 7.1f, 2f, 3.4f, -5f, 2.8f, 0f, 0.6f, 5.6f, -2.2f, 6.4f, 2.4f,
                -4f, -3.4f, 2.6f, -0.8f, -6.6f, 6.6f, 1.4f, 7.1f, 6.4f, -5.2f, -0.4f, 3f);
            Points(room.Covers, -3.4f, -0.4f, 3.2f, 2.4f, -3f, 6.9f, 0f, 6.9f, 5.4f, 4.8f, -5.4f, -4.8f);
            Entrance(room, "West", -7.94f, 6f, 90f, true);
            Entrance(room, "South", -6.8f, -7.94f, 0f, true);
            Entrance(room, "North", 4f, 7.94f, 180f, true);
            return Finish(room, "VipLounge", exit);
        }

        public static RoomTemplate Hotel(Doorway exit)
        {
            Room room = NewRoom("HotelSuites", new Vector3(18f, 0f, 18f));
            Shell(room, Kit.HotelCarpet, Kit.HotelWall, true, 1, 3);
            Ceilings(room, "FFC88A", 1.3f);
            exit.transform.SetParent(room.Root, true);

            // Corridor walls with open doorways into the suites and the lounge.
            PartitionX(room, 2.7f, new[] { -8.7f, -6.2f, -3.8f, 2.8f, 5.2f, 8.7f });
            PartitionX(room, -2.7f, new[] { -8.7f, -6.4f, -4f, -1.5f, 1.5f, 8.7f });
            Block(room.Root, "divider", Kit.HotelWall, new Vector3(0f, 2.1f, 3.75f), new Vector3(0.25f, 4.2f, 1.9f));
            Block(room.Root, "divider", Kit.HotelWall, new Vector3(0f, 2.1f, 7.85f), new Vector3(0.25f, 4.2f, 1.7f));
            Block(room.Root, "dividertop", Kit.HotelWall, new Vector3(0f, 3.5f, 5.85f), new Vector3(0.25f, 1.4f, 2.3f), false);
            foreach (float x in new[] { -7.4f, -1.4f, 1.4f, 7.2f })
            {
                Furnish(room, Kit.Sconce(), x, 2.55f, 180f, 2.2f);
                Furnish(room, Kit.Sconce(), x > 0f ? x : x + 0.1f, -2.55f, 0f, 2.2f);
                Lamp(room.Lights, new Vector3(x, 2.3f, x % 2 > 0 ? 1.8f : -1.8f), "FFB060", 0.6f, 3.5f);
            }

            Sign(room.Root, "904", new Vector3(-5f, 3.15f, 2.53f), 0f, 3.5f, "E3B85A", 1.3f);
            Sign(room.Root, "906", new Vector3(4f, 3.15f, 2.53f), 0f, 3.5f, "E3B85A", 1.3f);
            Sign(room.Root, "LOUNGE", new Vector3(0f, 3.15f, -2.53f), 180f, 3.5f, "E3B85A", 1.3f);
            Neon(room, "SUITE 909", new Vector3(-4.6f, 3.1f, 8.58f), 0f, "FFAA22");
            Neon(room, "HOTEL DORADO", new Vector3(4.6f, 3.1f, -8.58f), 180f, "FF3D9A");

            Furnish(room, Kit.Bed(), -4.8f, 7.3f, 180f);
            Furnish(room, Kit.Bed(), 4.8f, 7.3f, 180f);
            Furnish(room, Kit.Dresser(), -8.35f, 5.4f, 90f);
            Furnish(room, Kit.Dresser(), 8.35f, 5.4f, -90f);
            Furnish(room, Kit.Sofa(), -6.2f, -8f);
            Furnish(room, Kit.Sofa(), 8f, -5.6f, -90f);
            Furnish(room, Kit.Plant(), 8f, 1.9f);
            Furnish(room, Kit.Plant(), -8f, -8f);
            Furnish(room, Kit.Painting(0), 1.4f, 8.66f, 180f, 2.3f);
            Furnish(room, Kit.Painting(2), -2.6f, -8.66f, 0f, 2.3f);

            Prop(room, Kit.SideTable(), -6.6f, 8f);
            Prop(room, Kit.Lamp(), -6.6f, 8f, 0f, 0.69f);
            Prop(room, Kit.SideTable(), 6.6f, 8f);
            Prop(room, Kit.Lamp(), 6.6f, 8f, 0f, 0.69f);
            Prop(room, Kit.SideTable(), -1.6f, 1.9f);
            Prop(room, Kit.Bottle(0), -1.6f, 1.9f, 0f, 0.69f);
            Prop(room, Kit.SideTable(), 3f, -1.9f);
            Prop(room, Kit.Lamp(), 3f, -1.9f, 0f, 0.69f);
            Prop(room, Kit.SideTable(), -6.2f, -6.2f);
            Prop(room, Kit.Bottle(1), -6.2f, -6.2f, 0f, 0.69f);
            Prop(room, Kit.Chair(), -2.4f, 4.6f, 90f);
            Prop(room, Kit.Chair(), 2.4f, 4.6f, -90f);
            Prop(room, Kit.Chair(), 3.6f, -5.6f, -40f);
            Prop(room, Kit.Chair(), -3f, -5.8f, 60f);
            Prop(room, Kit.PoolCue(), 6f, 1.6f, 90f);

            Points(room.Spawns, -2f, 0f, 2.2f, 0.4f, 6.4f, 0f, -5f, 5f, 3.6f, 4.4f, -2.2f, 7.4f,
                7f, 4.2f, 0f, -5.2f, -4.6f, -4.6f, 5f, -4.2f, 7.6f, -1f, 2f, 6f);
            Points(room.Covers, -3.2f, 2.1f, -6.8f, 2.1f, 2.2f, 2.1f, 5.8f, 2.1f, -3.4f, -2.1f,
                2.1f, -2.1f, -3.3f, 6.8f, 3.3f, 6.8f, 2.1f, -3.4f);
            // The suites and lounge doorways off the corridor.
            Entrance(room, "Suite904", -5f, 3.9f, 180f);
            Entrance(room, "Suite906", 4f, 3.9f, 180f);
            Entrance(room, "Lounge", -5.2f, -3.9f, 0f);
            Entrance(room, "Foyer", 0f, -3.9f, 0f);
            return Finish(room, "HotelSuites", exit);
        }

        // A full-height wall along x at depth z; edges lists solid segments as start/end pairs.
        private static void PartitionX(Room room, float z, float[] edges, Material material = null)
        {
            material = material != null ? material : Kit.HotelWall;
            for (int i = 0; i < edges.Length; i += 2)
            {
                float width = edges[i + 1] - edges[i];
                float mid = (edges[i] + edges[i + 1]) * 0.5f;
                Block(room.Root, "partition", material, new Vector3(mid, 2.1f, z), new Vector3(width, 4.2f, 0.25f));
                for (int face = -1; face <= 1; face += 2)
                {
                    Block(room.Root, "wainscot", Kit.DarkWood, new Vector3(mid, 0.55f, z + face * 0.14f), new Vector3(width, 1.1f, 0.03f), false);
                    Block(room.Root, "rail", Kit.Brass, new Vector3(mid, 1.13f, z + face * 0.15f), new Vector3(width, 0.06f, 0.05f), false);
                }

                if (i + 2 < edges.Length)
                {
                    float from = edges[i + 1];
                    float to = edges[i + 2];
                    Block(room.Root, "header", material, new Vector3((from + to) * 0.5f, 3.6f, z), new Vector3(to - from, 1.2f, 0.25f), false);
                    Block(room.Root, "casing", Kit.DarkWood, new Vector3((from + to) * 0.5f, 3f, z), new Vector3(to - from, 0.12f, 0.32f), false);
                    Block(room.Root, "casing", Kit.DarkWood, new Vector3(from + 0.04f, 1.5f, z), new Vector3(0.1f, 3f, 0.32f), false);
                    Block(room.Root, "casing", Kit.DarkWood, new Vector3(to - 0.04f, 1.5f, z), new Vector3(0.1f, 3f, 0.32f), false);
                }
            }
        }

        public static RoomTemplate Vault(Doorway exit)
        {
            Room room = NewRoom("KitchenVault", new Vector3(18f, 0f, 0f));
            Shell(room, Kit.Tile, Kit.KitchenWall, false, 1, 3);
            exit.transform.SetParent(room.Root, true);
            Lamp(room.Lights, new Vector3(-4.6f, 3.4f, 4.6f), "BFE8E0", 1.15f, 10f, true);
            Lamp(room.Lights, new Vector3(4.6f, 3.4f, 4.6f), "BFE8E0", 1.15f, 10f);
            Lamp(room.Lights, new Vector3(-4.6f, 3.4f, -2f), "BFE8E0", 0.9f, 9f);
            Lamp(room.Lights, new Vector3(4.6f, 3.4f, -2f), "BFE8E0", 0.9f, 9f, true);
            Lamp(room.Lights, new Vector3(0f, 2.8f, -6.6f), "FF4030", 2.2f, 7f);
            foreach (float x in new[] { -4.6f, 4.6f })
            {
                foreach (float z in new[] { -2f, 4.6f })
                {
                    Block(room.Root, "tube", Kit.CyanGlow, new Vector3(x, 4.02f, z), new Vector3(1.6f, 0.06f, 0.14f), false);
                }
            }

            Furnish(room, Kit.SteelCounter(), -3.8f, 3.4f);
            Furnish(room, Kit.SteelCounter(), 3.8f, 3.4f);
            Furnish(room, Kit.SteelCounter(), 0f, -0.8f);
            Furnish(room, Kit.SteelCounter(), -6.4f, -2.6f, 90f);
            foreach (float z in new[] { 2.9f, 4.4f, 5.9f, 7.4f })
            {
                Furnish(room, Kit.Stove(), 8.25f, z, -90f);
            }

            Furnish(room, Kit.Shelving(), -8.35f, 4.6f, 90f);
            Furnish(room, Kit.Shelving(), -8.35f, -5.4f, 90f);
            Furnish(room, Kit.Shelving(), 8.35f, -4.6f, -90f);
            Furnish(room, Kit.Shelving(), -5f, 8.35f, 180f);
            Furnish(room, Kit.VaultDoor(), 0f, -8.45f);
            foreach (float x in new[] { -5f, 5f })
            {
                Block(room.Root, "cage", Kit.Steel, new Vector3(x, 0.55f, -5f), new Vector3(3.4f, 1.1f, 0.3f));
                for (int i = 0; i < 11; i++)
                {
                    Art.Part(room.Root, "bar", Art.Cylinder(0.03f, 3.1f, 8), Kit.Chrome, new Vector3(x - 1.65f + i * 0.33f, 2.65f, -5f));
                }
            }

            Neon(room, "THE VAULT", new Vector3(0f, 3.65f, -8.6f), 180f, "FF2A2A");
            Neon(room, "STAFF ONLY", new Vector3(8.58f, 3.1f, 3.6f), 90f, "FFAA22");

            // Optional loot: a briefcase of cash on a marble plinth.
            Block(room.Root, "plinth", Kit.Marble, new Vector3(0f, 0.42f, -6.6f), new Vector3(0.9f, 0.84f, 0.7f), true, 0.04f);
            Transform loot = Art.Node(room.Root, "Loot", new Vector3(0f, 0f, -6.6f));
            Transform visual = Art.Node(loot, "Case", new Vector3(0f, 0.94f, 0f));
            Art.Part(visual, "case", Art.Box(0.6f, 0.18f, 0.42f, 0.04f), Kit.Leather, Vector3.zero);
            Art.Part(visual, "handle", Art.Box(0.2f, 0.05f, 0.04f, 0.012f), Kit.Black, new Vector3(0f, 0.11f, 0.2f));
            for (int i = -1; i <= 1; i++)
            {
                Art.Part(visual, "cash", Art.Box(0.15f, 0.06f, 0.3f, 0.008f), Kit.Felt, new Vector3(i * 0.17f, 0.11f, -0.02f));
                Art.Part(visual, "band", Art.Box(0.155f, 0.065f, 0.05f, 0.006f), Kit.Gold, new Vector3(i * 0.17f, 0.11f, -0.02f));
            }

            room.Loot = loot.gameObject.AddComponent<LootObjective>();
            Art.Set(room.Loot, "visual", visual.gameObject);

            Prop(room, Kit.Crate(), -2.6f, -3.2f, 12f);
            Prop(room, Kit.Crate(), -2.6f, -3.2f, -8f, 0.68f);
            Prop(room, Kit.Crate(), 2.8f, -3f, 30f);
            Prop(room, Kit.Crate(), 6.6f, -1f, 5f);
            Prop(room, Kit.Crate(), -6.8f, 6.6f, -15f);
            Prop(room, Kit.Chair(), 2f, 5.6f, 40f);
            Prop(room, Kit.Chair(), -5f, 0.8f, -60f);
            Prop(room, Kit.Stool(), 6.8f, 2.9f);
            Prop(room, Kit.Bottle(0), -3.4f, 3.4f, 0f, 0.98f);
            Prop(room, Kit.Bottle(1), 3.2f, 3.3f, 0f, 0.98f);
            Prop(room, Kit.Bottle(0), -0.6f, -0.8f, 0f, 0.98f);
            Prop(room, Kit.PoolCue(), 0.6f, 2f, 75f);

            Points(room.Spawns, -2f, 1.8f, 2f, 1.8f, 5.6f, 0f, -5.6f, 1.8f, 0f, -3.2f, 4.4f, -3.2f,
                -4.4f, -3.4f, 6f, 6.6f, -6f, 5.4f, 0f, 0.8f, 6.4f, -6.6f, -6.2f, -6.8f);
            Points(room.Covers, -3.8f, 2.4f, 3.8f, 2.4f, 0f, -1.9f, -7.4f, -2.6f, -5f, -5.8f, 5f, -5.8f);
            Entrance(room, "North", 4f, 7.94f, 180f, true);
            Entrance(room, "South", -7.2f, -7.94f, 0f, true);
            Entrance(room, "Pantry", 3f, -7.94f, 0f, true);
            return Finish(room, "KitchenVault", exit);
        }

        // A full-height wall along z at x, built the same way as PartitionX.
        private static void PartitionZ(Room room, float x, float from, float to, Material material)
        {
            Block(room.Root, "partition", material, new Vector3(x, 2.1f, (from + to) * 0.5f), new Vector3(0.25f, 4.2f, to - from));
        }

        private static void Doorhead(Room room, Material material, Vector3 center, Vector3 size)
        {
            Block(room.Root, "header", material, center, size, false);
        }

        // ---- underground gambling den ----------------------------------------------

        public static RoomTemplate GamblingDen(Doorway exit)
        {
            Room room = NewRoom("GamblingDen", new Vector3(36f, 0f, 18f));
            Shell(room, Kit.Concrete, Kit.Brick, false, 1, 3);
            exit.transform.SetParent(room.Root, true);

            // Two back rooms, each with one doorway, that hostiles come out of.
            PartitionX(room, 4f, new[] { -8.7f, -6.9f, -4.7f, -3.4f }, Kit.Brick);
            PartitionZ(room, -3.5f, 4.1f, 8.7f, Kit.Brick);
            PartitionX(room, -4f, new[] { 3.4f, 4.7f, 6.9f, 8.7f }, Kit.Brick);
            PartitionZ(room, 3.5f, -8.7f, -4.1f, Kit.Brick);

            // Exposed services under a low, dark ceiling.
            foreach (float z in new[] { -2.2f, 2.2f })
            {
                Art.Part(room.Root, "pipe", Art.Cylinder(0.14f, 17.4f, 12), Kit.Rust, new Vector3(0f, 3.78f, z), new Vector3(0f, 0f, 90f));
                Art.Part(room.Root, "duct", Art.Box(0.6f, 0.32f, 17.4f, 0.04f), Kit.Steel, new Vector3(z * 2.6f, 3.86f, 0f));
            }

            float[] tables = { -3.6f, -2.2f, 1.2f, 2.4f, 4.6f, 0.2f };
            for (int i = 0; i < tables.Length; i += 2)
            {
                Furnish(room, Kit.PokerTable(), tables[i], tables[i + 1]);
                Kit.Spawn(room.Root, Kit.HangingLamp(), new Vector3(tables[i], 4.2f, tables[i + 1]), 0f);
                Lamp(room.Lights, new Vector3(tables[i], 2.7f, tables[i + 1]), "FFD58A", 1.7f, 5.5f, i == 0);
            }

            Furnish(room, Kit.RouletteTable(), -1.8f, -6.2f);
            Furnish(room, Kit.Blackjack(), 5.6f, 5.8f, 0f);
            foreach (float x in new[] { -7.2f, -6.1f, -5f })
            {
                Furnish(room, Kit.SlotMachine(), x, -8.15f);
            }

            foreach (float x in new[] { -0.6f, 0.5f, 1.6f })
            {
                Furnish(room, Kit.SlotMachine(), x, 8.15f, 180f);
            }

            Furnish(room, Kit.Barrel(), 8.1f, 3.2f);
            Furnish(room, Kit.Barrel(), 8.1f, 2.45f);
            Furnish(room, Kit.Barrel(), -8.1f, -3.4f);
            Furnish(room, Kit.CargoStack(), -7.2f, 2.4f, 90f);

            Lamp(room.Lights, new Vector3(-6f, 3f, 6.4f), "FF5A3C", 1.1f, 5f);
            Lamp(room.Lights, new Vector3(6f, 3f, -6.4f), "FF5A3C", 1.1f, 5f);
            Lamp(room.Lights, new Vector3(-6f, 3.4f, -1f), "C8A070", 0.7f, 9f);
            Lamp(room.Lights, new Vector3(5f, 3.4f, 2f), "C8A070", 0.7f, 9f, true);
            Lamp(room.Lights, new Vector3(0f, 3.4f, -5.5f), "8CC8A0", 0.8f, 7f);
            Neon(room, "NO LIMIT", new Vector3(5.4f, 3.05f, 8.58f), 0f, "FF2A2A");
            Neon(room, "CASH ONLY", new Vector3(-1.4f, 3.05f, -8.58f), 180f, "FFAA22");

            Prop(room, Kit.Chair(), -4.2f, -0.9f, 180f);
            Prop(room, Kit.Chair(), -2.8f, -3.5f, 15f);
            Prop(room, Kit.Chair(), 0.6f, 3.7f, 180f);
            Prop(room, Kit.Chair(), 2f, 1.1f, -10f);
            Prop(room, Kit.Chair(), 4f, 1.6f, 160f);
            Prop(room, Kit.Crate(), -1.2f, -3.4f, 20f);
            Prop(room, Kit.Crate(), 2.4f, -2.4f, -14f);
            Prop(room, Kit.Crate(), 2.4f, -2.4f, 6f, 0.68f);
            Prop(room, Kit.Stool(), 5.6f, 4.4f);
            Prop(room, Kit.Bottle(0), -3.2f, -2.1f, 0f, 0.95f);
            Prop(room, Kit.Bottle(1), 1.6f, 2.5f, 0f, 0.95f);
            Prop(room, Kit.PoolCue(), -0.4f, 5.6f, 30f);

            Points(room.Spawns, -6f, 6.6f, -7.6f, 5.2f, 6f, -6.6f, 7.6f, -5.2f, -6.4f, -4.6f, -1.2f, 0.2f,
                2.6f, -0.9f, -1.2f, 6.4f, 7.3f, -2.4f, 7.2f, 4.4f, -6.2f, 1.2f, 1.6f, -6.4f);
            Points(room.Covers, -3.6f, -3.5f, 1.2f, 3.7f, 4.6f, 1.6f, -5.8f, 5f, 5.8f, -5f, -1.8f, -4.9f, -5.8f, 2.6f);
            Entrance(room, "BackNorth", -5.8f, 5.3f, 180f);
            Entrance(room, "BackSouth", 5.8f, -5.3f, 0f);
            Entrance(room, "Cellar", 1f, -7.94f, 0f, true);
            return Finish(room, "GamblingDen", exit);
        }

        // ---- casino back office ----------------------------------------------------

        public static RoomTemplate BackOffice(Doorway exit)
        {
            Room room = NewRoom("BackOffice", new Vector3(54f, 0f, 18f));
            Shell(room, Kit.Lino, Kit.OfficeWall, false, 2, 3);
            exit.transform.SetParent(room.Root, true);

            // Three offices along the north wall, each with its own door onto the open floor.
            PartitionX(room, 2.5f, new[] { -8.7f, -7f, -5.2f, -1.2f, 0.6f, 4.8f, 6.6f, 8.7f }, Kit.OfficeWall);
            PartitionZ(room, -3f, 2.6f, 8.7f, Kit.OfficeWall);
            PartitionZ(room, 3f, 2.6f, 8.7f, Kit.OfficeWall);
            // The records room, entered from the corridor.
            PartitionZ(room, 3f, -8.7f, -6.6f, Kit.OfficeWall);
            PartitionZ(room, 3f, -4.8f, -2.6f, Kit.OfficeWall);
            Doorhead(room, Kit.OfficeWall, new Vector3(3f, 3.6f, -5.7f), new Vector3(0.25f, 1.2f, 1.8f));
            PartitionX(room, -2.6f, new[] { 2.9f, 8.7f }, Kit.OfficeWall);

            // A painted dado round the outer walls.
            Block(room.Root, "dado", Kit.DarkWood, new Vector3(0f, 1.1f, 8.68f), new Vector3(17.4f, 0.1f, 0.05f), false);
            Block(room.Root, "dado", Kit.DarkWood, new Vector3(8.68f, 1.1f, 0f), new Vector3(0.05f, 0.1f, 17.4f), false);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(room.Root, "dado", Kit.DarkWood, new Vector3(side * 5.1f, 1.1f, -8.68f), new Vector3(7.2f, 0.1f, 0.05f), false);
                Block(room.Root, "dado", Kit.DarkWood, new Vector3(-8.68f, 1.1f, side * 5.1f), new Vector3(0.05f, 0.1f, 7.2f), false);
            }

            // Fluorescent strips rather than the casino's warm bulbs.
            foreach (float x in new[] { -5.8f, 0f, 5.8f })
            {
                foreach (float z in new[] { -4.6f, 5.6f })
                {
                    Block(room.Root, "tube", Kit.TubeGlow, new Vector3(x, 4f, z), new Vector3(1.5f, 0.07f, 0.26f), false);
                    Lamp(room.Lights, new Vector3(x, 3.3f, z), "DCEBD8", 1.05f, 7.5f, x < 0f && z < 0f);
                }
            }

            Lamp(room.Lights, new Vector3(0f, 3.3f, 0f), "DCEBD8", 0.8f, 8f, true);

            foreach (float x in new[] { -6f, 0f, 6f })
            {
                Furnish(room, Kit.Desk(), x, 6.4f);
                Furnish(room, Kit.FilingCabinet(), x - 1.9f, 8.35f, 180f);
                Furnish(room, Kit.FilingCabinet(), x - 1.28f, 8.35f, 180f);
            }

            Furnish(room, Kit.Desk(), -5.6f, -1.2f, 180f);
            Furnish(room, Kit.Desk(), -5.6f, -4.8f);
            Furnish(room, Kit.Desk(), 6f, -7.2f);
            foreach (float z in new[] { -2.4f, -3.04f, -3.68f })
            {
                Furnish(room, Kit.FilingCabinet(), -2.6f, z, 90f);
            }

            foreach (float z in new[] { -7f, -7.64f, -8.28f })
            {
                Furnish(room, Kit.FilingCabinet(), -8.35f, z, 90f);
            }

            Furnish(room, Kit.Safe(), 8.15f, -3.4f, -90f);
            Furnish(room, Kit.Plant(), -8f, 1.6f);
            Furnish(room, Kit.Plant(), 8f, 1.6f);
            // Surveillance wall in the records room.
            for (int i = 0; i < 6; i++)
            {
                var at = new Vector3(8.64f, i < 3 ? 2.05f : 2.75f, -7.1f + (i % 3) * 1f);
                Block(room.Root, "monitor", Kit.Black, at, new Vector3(0.08f, 0.62f, 0.9f), false);
                Block(room.Root, "screen", Kit.ScreenGlow, at - new Vector3(0.045f, 0f, 0f), new Vector3(0.012f, 0.5f, 0.76f), false);
            }

            Sign(room.Root, "ACCOUNTS", new Vector3(-6.1f, 3.4f, 2.36f), 0f, 3.2f, "E3B85A", 1.3f);
            Sign(room.Root, "MANAGER", new Vector3(-0.3f, 3.4f, 2.36f), 0f, 3.2f, "E3B85A", 1.3f);
            Sign(room.Root, "SECURITY", new Vector3(5.7f, 3.4f, 2.36f), 0f, 3.2f, "E3B85A", 1.3f);
            Sign(room.Root, "RECORDS", new Vector3(2.86f, 3.4f, -5.7f), 90f, 3.2f, "E3B85A", 1.3f);
            Neon(room, "COUNT ROOM", new Vector3(-8.58f, 3.1f, -3.6f), -90f, "3DE7FF");

            Prop(room, Kit.Chair(), -6f, 7.4f, 180f);
            Prop(room, Kit.Chair(), 0f, 7.4f, 180f);
            Prop(room, Kit.Chair(), 6f, 7.4f, 180f);
            Prop(room, Kit.Chair(), -5.6f, -0.1f, 180f);
            Prop(room, Kit.Chair(), -5.2f, -6f, 25f);
            Prop(room, Kit.Chair(), 1.4f, -1.2f, -60f);
            Prop(room, Kit.SideTable(), 8f, 0.2f);
            Prop(room, Kit.Lamp(), 8f, 0.2f, 0f, 0.69f);
            Prop(room, Kit.SideTable(), -8f, 3.4f);
            Prop(room, Kit.Bottle(1), -8f, 3.4f, 0f, 0.69f);
            Prop(room, Kit.Crate(), 4.4f, -7.8f, 10f);
            Prop(room, Kit.Stool(), 7.4f, 4.4f);

            Points(room.Spawns, -6.1f, 4.4f, -7.4f, 5.2f, -1.4f, 4.4f, 1.6f, 5f, 4.4f, 4.4f, 7.6f, 5.2f,
                6f, -5f, 4.6f, -4f, -4f, -7.2f, -7.4f, -3.2f, 5.6f, 0.2f, -0.8f, 0.6f);
            Points(room.Covers, -5.6f, -2.4f, -5.6f, -6f, -1.7f, -3f, -6f, 7.6f, 0f, 7.6f, 6f, 7.6f, 6f, -6f);
            Entrance(room, "Accounts", -6.1f, 3.6f, 180f);
            Entrance(room, "Manager", -0.3f, 3.6f, 180f);
            Entrance(room, "Security", 5.7f, 3.6f, 180f);
            Entrance(room, "Records", 4.1f, -5.7f, 270f);
            return Finish(room, "BackOffice", exit);
        }

        // ---- casino loading area ----------------------------------------------------

        // Twice as wide as the other rooms: 36 x 18, entered from the north, left to the west.
        public static RoomTemplate LoadingArea(Doorway exit)
        {
            Room room = NewRoom("LoadingArea", new Vector3(45f, 0f, 0f));
            exit.transform.SetParent(room.Root, true);
            Block(room.Root, "Floor", Kit.Concrete, new Vector3(0f, -0.15f, 0f), new Vector3(36f, 0.3f, 18f));
            Block(room.Root, "Ceiling", Kit.Ceiling, new Vector3(0f, 4.35f, 0f), new Vector3(36f, 0.3f, 18f));
            Block(room.Root, "north", Kit.Corrugated, new Vector3(-5.25f, 2.1f, 8.85f), new Vector3(25.5f, 4.2f, 0.3f));
            Block(room.Root, "north", Kit.Corrugated, new Vector3(14.25f, 2.1f, 8.85f), new Vector3(7.5f, 4.2f, 0.3f));
            Block(room.Root, "lintel", Kit.Corrugated, new Vector3(9f, 3.6f, 8.85f), new Vector3(3f, 1.2f, 0.3f));
            Block(room.Root, "south", Kit.Corrugated, new Vector3(0f, 2.1f, -8.85f), new Vector3(36f, 4.2f, 0.3f));
            Block(room.Root, "east", Kit.Corrugated, new Vector3(17.85f, 2.1f, 0f), new Vector3(0.3f, 4.2f, 17.4f));
            Block(room.Root, "west", Kit.Corrugated, new Vector3(-17.85f, 2.1f, -5.1f), new Vector3(0.3f, 4.2f, 7.2f));
            Block(room.Root, "west", Kit.Corrugated, new Vector3(-17.85f, 2.1f, 5.1f), new Vector3(0.3f, 4.2f, 7.2f));
            Block(room.Root, "lintel", Kit.Corrugated, new Vector3(-17.85f, 3.6f, 0f), new Vector3(0.3f, 1.2f, 3f));

            for (float x = -12f; x <= 12f; x += 6f)
            {
                Block(room.Root, "girder", Kit.Rust, new Vector3(x, 3.98f, 0f), new Vector3(0.28f, 0.34f, 17.4f), false);
                Block(room.Root, "stripe", Kit.Hazard, new Vector3(x, 0.006f, -1.6f), new Vector3(0.12f, 0.012f, 4.2f), false, 0f);
            }

            foreach (float z in new[] { -3.8f, 0.6f })
            {
                Block(room.Root, "lane", Kit.Hazard, new Vector3(0f, 0.008f, z), new Vector3(34f, 0.012f, 0.12f), false, 0f);
            }

            foreach (float x in new[] { -9f, 0f, 9f })
            {
                Kit.Spawn(room.Root, Kit.Shutter(), new Vector3(x, 0f, -8.66f), 0f);
            }

            Kit.Spawn(room.Root, Kit.Shutter(), new Vector3(17.66f, 0f, -2.6f), -90f);

            Furnish(room, Kit.Trailer(), -4f, 3.2f);
            Furnish(room, Kit.Forklift(), 6.4f, -2.8f, -60f);
            Furnish(room, Kit.CargoStack(), 2f, -1f);
            Furnish(room, Kit.CargoStack(), 12f, 2.8f, 90f);
            Furnish(room, Kit.CargoStack(), -11f, -3f);
            Furnish(room, Kit.CargoStack(), -13.4f, 4.6f, 30f);
            Furnish(room, Kit.PalletLoad(), -1.6f, -5.4f, 12f);
            Furnish(room, Kit.PalletLoad(), 12.6f, -4.8f, -8f);
            Furnish(room, Kit.PalletLoad(), 3.4f, 5.6f);
            float[] barrels = { -15.6f, -7.8f, -14.85f, -7.9f, 15.8f, 7.6f, 16.6f, 7.2f, 4.8f, 6.3f, -16.8f, 7.6f };
            for (int i = 0; i < barrels.Length; i += 2)
            {
                Furnish(room, Kit.Barrel(), barrels[i], barrels[i + 1]);
            }

            for (int x = -12; x <= 12; x += 12)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Art.Part(room.Root, "lampshade", Art.Cylinder(0.34f, 0.16f, 18), Kit.Black, new Vector3(x, 3.86f, side * 4.2f));
                    Art.Part(room.Root, "lampglass", Art.Cylinder(0.24f, 0.06f, 18), Kit.AmberGlow, new Vector3(x, 3.76f, side * 4.2f));
                    Lamp(room.Lights, new Vector3(x, 3.3f, side * 4.2f), "FFB35C", 1.35f, 12f, x == 0 || (x > 0 && side > 0));
                }
            }

            Lamp(room.Lights, new Vector3(-16f, 3.2f, 0f), "FF4030", 1.4f, 6f);
            Sign(room.Root, "LOADING DOCK 3", new Vector3(-5f, 3.4f, 8.66f), 0f, 6f, "E3B85A", 1.5f);
            Sign(room.Root, "DELIVERIES", new Vector3(17.66f, 3.55f, -2.6f), 90f, 4f, "E3B85A", 1.3f);
            Neon(room, "EXIT TO VAULT", new Vector3(-17.58f, 3.55f, 4f), -90f, "FF2A2A");

            Prop(room, Kit.Crate(), -8f, -1.6f, 14f);
            Prop(room, Kit.Crate(), -8f, -1.6f, -6f, 0.68f);
            Prop(room, Kit.Crate(), 0.6f, -5.8f, 32f);
            Prop(room, Kit.Crate(), 9.4f, 1.4f, -12f);
            Prop(room, Kit.Crate(), 14f, -0.6f, 5f);
            Prop(room, Kit.Crate(), -12.4f, 1.6f, 40f);
            Prop(room, Kit.Crate(), 6f, 3.4f, -30f);
            Prop(room, Kit.Chair(), 15.4f, 4.6f, -90f);
            Prop(room, Kit.PoolCue(), -2.6f, -2.4f, 70f);

            Points(room.Spawns, -14f, -5.6f, -12.4f, 3f, -7f, -3f, -2.6f, -2.6f, 0.6f, 6.6f, 4.4f, 1.6f,
                5f, -6.6f, 10f, -1f, 14.6f, 1.6f, 15f, -6.6f, -9f, 6.6f, -15.4f, 5.4f, 7.4f, 2.6f, 2.6f, -5f);
            Points(room.Covers, -11f, -4.4f, 12f, 5f, 2f, -2.4f, -4f, 5.4f, 6.4f, -5.4f, -13.4f, 6.4f, 12.6f, -6.2f);
            Entrance(room, "DockWest", -9f, -7.8f, 0f);
            Entrance(room, "DockCentre", 0f, -7.8f, 0f);
            Entrance(room, "DockEast", 9f, -7.8f, 0f);
            Entrance(room, "Delivery", 16.8f, -2.6f, 270f);
            return Finish(room, "LoadingArea", exit);
        }
    }
}
