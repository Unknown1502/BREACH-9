using Breach.Core;
using Breach.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    // Palette, furniture and physics props. Each piece becomes a prefab the first time it is built.
    internal static partial class Kit
    {
        public static Material Brass, Gold, DarkWood, Wood, Velvet, VelvetDark, Felt, Leather, Black, White,
            Steel, Chrome, Cream, Paper, Green, Carpet, VipCarpet, HotelCarpet, Tile, Wallpaper, VipWall,
            HotelWall, KitchenWall, Ceiling, LampGlow, RedGlow, AmberGlow, PinkGlow, CyanGlow, ScreenGlow,
            BottleGreen, BottleAmber, BottleClear, Marble;

        public static void BuildPalette()
        {
            Brass = Art.Mat("Brass", "B8893B", 0.85f, 0.62f);
            Gold = Art.Mat("Gold", "E3B85A", 0.9f, 0.7f);
            Chrome = Art.Mat("Chrome", "C9CDD1", 0.95f, 0.8f);
            Steel = Art.Mat("Steel", "7C858C", 0.75f, 0.55f);
            Black = Art.Mat("Black", "121011", 0.1f, 0.45f);
            White = Art.Mat("White", "E9E4D8", 0f, 0.3f);
            Cream = Art.Mat("Cream", "D8C79E", 0f, 0.25f);
            Paper = Art.Mat("Paper", "F1ECDD", 0f, 0.1f);
            Green = Art.Mat("Leaf", "2F5A2C", 0f, 0.2f);
            Velvet = Art.Mat("Velvet", "7A0F22", 0f, 0.12f);
            VelvetDark = Art.Mat("VelvetDark", "3E0A18", 0f, 0.1f);
            Leather = Art.Mat("Leather", "4A2417", 0f, 0.45f);
            Marble = Art.Mat("Marble", "D9D2C6", 0.05f, 0.85f, 0f, Art.Texture("marble", (u, v) =>
            {
                float vein = Mathf.Abs(Art.Noise(u, v, 5f) - 0.5f);
                return Color.Lerp(new Color(0.72f, 0.67f, 0.63f), Color.white, Mathf.Clamp01(vein * 6f));
            }));

            Texture2D wood = Art.Texture("wood", (u, v) =>
            {
                float plank = Mathf.Floor(u * 6f);
                float grain = Art.Noise(u * 9f + plank * 3.1f, v * 0.7f, 6f);
                float shade = 0.62f + grain * 0.45f + (Mathf.Repeat(u * 6f, 1f) < 0.035f ? -0.4f : 0f);
                return new Color(shade, shade, shade);
            });
            DarkWood = Art.Mat("DarkWood", "4A2414", 0.05f, 0.55f, 0f, wood);
            Wood = Art.Mat("Wood", "8A5328", 0.05f, 0.5f, 0f, wood);

            Felt = Art.Mat("Felt", "17663F", 0f, 0.05f, 0f, Art.Texture("felt", (u, v) =>
            {
                float n = 0.82f + Art.Noise(u, v, 90f) * 0.3f;
                return new Color(n, n, n);
            }));

            Carpet = Art.Mat("Carpet", "FFFFFF", 0f, 0.04f, 0f, Art.Texture("carpet", (u, v) =>
            {
                float x = Mathf.Repeat(u * 2f, 1f) - 0.5f;
                float y = Mathf.Repeat(v * 2f, 1f) - 0.5f;
                float diamond = Mathf.Abs(x) + Mathf.Abs(y);
                float ring = Mathf.Sqrt(x * x + y * y);
                Color c = Art.Hex("520D19");
                if (Mathf.Abs(diamond - 0.46f) < 0.028f) c = Art.Hex("9A7030");
                if (Mathf.Abs(ring - 0.17f) < 0.022f) c = Art.Hex("9A7030");
                if (ring < 0.07f) c = Art.Hex("1F3A3A");
                if (diamond > 0.62f) c = Art.Hex("2C0710");
                return c * (0.85f + Art.Noise(u, v, 70f) * 0.3f);
            }));
            VipCarpet = Art.Mat("VipCarpet", "FFFFFF", 0f, 0.04f, 0f, Art.Texture("vipcarpet", (u, v) =>
            {
                float x = Mathf.Repeat(u * 4f + Mathf.Floor(v * 4f) * 0.5f, 1f) - 0.5f;
                float y = Mathf.Repeat(v * 4f, 1f) - 0.5f;
                float ring = Mathf.Sqrt(x * x + y * y);
                Color c = Art.Hex("26092A");
                if (ring < 0.13f) c = Art.Hex("7D2458");
                if (Mathf.Abs(ring - 0.3f) < 0.025f) c = Art.Hex("4C1747");
                return c * (0.85f + Art.Noise(u, v, 70f) * 0.3f);
            }));
            HotelCarpet = Art.Mat("HotelCarpet", "FFFFFF", 0f, 0.04f, 0f, Art.Texture("hotelcarpet", (u, v) =>
            {
                float x = Mathf.Abs(Mathf.Repeat(u * 3f, 1f) - 0.5f);
                float y = Mathf.Abs(Mathf.Repeat(v * 3f, 1f) - 0.5f);
                float hex = Mathf.Max(x * 0.87f + y * 0.5f, y);
                Color c = hex < 0.16f ? Art.Hex("B4581C") : hex < 0.3f ? Art.Hex("5A2A14") :
                    hex < 0.36f ? Art.Hex("C98E2F") : Art.Hex("3A1C10");
                return c * (0.85f + Art.Noise(u, v, 70f) * 0.3f);
            }));
            Tile = Art.Mat("Tile", "FFFFFF", 0.05f, 0.7f, 0f, Art.Texture("tile", (u, v) =>
            {
                float x = Mathf.Repeat(u * 4f, 1f);
                float y = Mathf.Repeat(v * 4f, 1f);
                if (x < 0.03f || y < 0.03f) return Art.Hex("3B3A36");
                bool dark = (Mathf.FloorToInt(u * 4f) + Mathf.FloorToInt(v * 4f)) % 2 == 0;
                return (dark ? Art.Hex("232625") : Art.Hex("C5BFA9")) * (0.9f + Art.Noise(u, v, 30f) * 0.2f);
            }));

            Wallpaper = Art.Mat("Wallpaper", "FFFFFF", 0f, 0.1f, 0f, Damask("damask", "5C101F", "7A1D2C", "A67B36"));
            VipWall = Art.Mat("VipWall", "FFFFFF", 0f, 0.15f, 0f, Damask("vipdamask", "2A0E35", "43184F", "8A4B72"));
            HotelWall = Art.Mat("HotelWall", "FFFFFF", 0f, 0.1f, 0f, Damask("hoteldamask", "7A5A2C", "8D6B36", "C6A760"));
            KitchenWall = Art.Mat("KitchenWall", "FFFFFF", 0.05f, 0.5f, 0f, Art.Texture("walltile", (u, v) =>
            {
                float row = Mathf.Floor(v * 8f);
                float x = Mathf.Repeat(u * 4f + row * 0.5f, 1f);
                float y = Mathf.Repeat(v * 8f, 1f);
                if (x < 0.025f || y < 0.06f) return Art.Hex("2E3A36");
                return Art.Hex("6E8C82") * (0.85f + Art.Noise(u, v, 12f) * 0.3f);
            }));
            Ceiling = Art.Mat("Ceiling", "241713", 0f, 0.15f);

            LampGlow = Art.Mat("LampGlow", "FFD89A", 0f, 0.2f, 2.2f);
            RedGlow = Art.Mat("RedGlow", "FF2A2A", 0f, 0.2f, 3f);
            AmberGlow = Art.Mat("AmberGlow", "FFAA22", 0f, 0.2f, 3f);
            PinkGlow = Art.Mat("PinkGlow", "FF3D9A", 0f, 0.2f, 3f);
            CyanGlow = Art.Mat("CyanGlow", "3DE7FF", 0f, 0.2f, 2.6f);
            ScreenGlow = Art.Mat("ScreenGlow", "FFF2C2", 0f, 0.6f, 1.1f, Art.Texture("reels", (u, v) =>
            {
                float x = Mathf.Repeat(u * 3f, 1f) - 0.5f;
                float y = Mathf.Repeat(v * 1.5f, 1f) - 0.5f;
                int reel = Mathf.FloorToInt(u * 3f);
                if (Mathf.Abs(x) > 0.44f) return Art.Hex("5B1A1A");
                if (x * x + y * y < 0.06f) return reel == 1 ? Art.Hex("D02828") : Art.Hex("2F7BC0");
                return Art.Hex("EDE4C8");
            }));
            BottleGreen = Art.Mat("BottleGreen", "1F5B34", 0.3f, 0.92f);
            BottleAmber = Art.Mat("BottleAmber", "8A4B12", 0.3f, 0.92f);
            BottleClear = Art.Mat("BottleClear", "A9C9D6", 0.5f, 0.95f);
            BuildSetPieceMaterials();
        }

        private static Texture2D Damask(string name, string dark, string mid, string accent)
        {
            return Art.Texture(name, (u, v) =>
            {
                Color c = Mathf.Repeat(u * 8f, 1f) < 0.5f ? Art.Hex(dark) : Art.Hex(mid);
                float x = Mathf.Repeat(u * 4f + Mathf.Floor(v * 4f) * 0.5f, 1f) - 0.5f;
                float y = Mathf.Repeat(v * 4f, 1f) - 0.5f;
                float petal = Mathf.Sqrt(x * x + y * y) - 0.14f * (1f + 0.45f * Mathf.Cos(Mathf.Atan2(y, x) * 4f));
                if (Mathf.Abs(petal) < 0.018f) c = Color.Lerp(c, Art.Hex(accent), 0.75f);
                return c * (0.88f + Art.Noise(u, v, 60f) * 0.24f);
            });
        }

        // ---- prefab plumbing -------------------------------------------------

        private static GameObject Prefab(string name, System.Action<Transform> build)
        {
            string path = Art.Root + "/Prefabs/" + name + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null)
            {
                return existing;
            }

            var root = new GameObject(name);
            build(root.transform);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        public static GameObject Spawn(Transform parent, GameObject prefab, Vector3 position, float yaw = 0f)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.localPosition = position;
            instance.transform.localEulerAngles = new Vector3(0f, yaw, 0f);
            return instance;
        }

        public static void SetLayer(GameObject root, int layer)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                child.gameObject.layer = layer;
            }
        }

        private static void Solid(Transform root, Vector3 center, Vector3 size)
        {
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private static void B(Transform parent, Material material, float x, float y, float z,
            float w, float h, float d, float yaw = 0f, float bevel = 0.02f)
        {
            Art.Part(parent, "p", Art.Box(w, h, d, bevel), material, new Vector3(x, y, z), new Vector3(0f, yaw, 0f));
        }

        private static void C(Transform parent, Material material, float x, float y, float z, float radius, float height,
            Vector3 euler = default(Vector3), int sides = 14)
        {
            Art.Part(parent, "p", Art.Cylinder(radius, height, sides), material, new Vector3(x, y, z), euler);
        }

        // ---- static furniture (Level layer: cover and navigation obstacles) ----

        private static GameObject Static(string name, Vector3 center, Vector3 size, System.Action<Transform> build)
        {
            return Prefab(name, root =>
            {
                build(root);
                Solid(root, center, size);
                SetLayer(root.gameObject, GameLayers.Level);
            });
        }

        public static GameObject PokerTable()
        {
            return Static("PokerTable", new Vector3(0f, 0.5f, 0f), new Vector3(2.5f, 1f, 1.5f), r =>
            {
                Art.Part(r, "rail", Art.Cylinder(0.75f, 0.1f, 28), Leather, new Vector3(0f, 0.86f, 0f), Vector3.zero, new Vector3(1.7f, 1f, 1f));
                Art.Part(r, "felt", Art.Cylinder(0.64f, 0.1f, 28), Felt, new Vector3(0f, 0.875f, 0f), Vector3.zero, new Vector3(1.75f, 1f, 1f));
                Art.Part(r, "skirt", Art.Cylinder(0.68f, 0.16f, 28), DarkWood, new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(1.7f, 1f, 1f));
                for (int side = -1; side <= 1; side += 2)
                {
                    C(r, DarkWood, side * 0.65f, 0.36f, 0f, 0.13f, 0.66f);
                    C(r, Brass, side * 0.65f, 0.04f, 0f, 0.34f, 0.08f);
                }

                Material[] chips = { Velvet, White, Black, Gold };
                for (int i = 0; i < 14; i++)
                {
                    float a = i * 2.4f;
                    float radius = 0.2f + (i % 4) * 0.1f;
                    C(r, chips[i % 4], Mathf.Cos(a) * radius * 1.6f, 0.94f + (i % 3) * 0.012f, Mathf.Sin(a) * radius, 0.04f, 0.03f + (i % 3) * 0.02f);
                }

                for (int i = 0; i < 5; i++)
                {
                    B(r, Paper, -0.24f + i * 0.12f, 0.93f, 0.02f, 0.09f, 0.006f, 0.13f, i * 7f - 14f, 0f);
                }
            });
        }

        public static GameObject Blackjack()
        {
            return Static("Blackjack", new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1f, 1.1f), r =>
            {
                B(r, Leather, 0f, 0.9f, 0f, 2.2f, 0.09f, 1.1f, 0f, 0.04f);
                B(r, Felt, 0f, 0.95f, 0.04f, 2f, 0.03f, 0.9f);
                B(r, DarkWood, 0f, 0.55f, 0.08f, 1.9f, 0.62f, 0.75f);
                B(r, Brass, 0f, 0.56f, -0.305f, 1.6f, 0.05f, 0.02f);
                B(r, Black, 0f, 0.99f, 0.3f, 0.6f, 0.06f, 0.18f);
                for (int i = -2; i <= 2; i++)
                {
                    B(r, Paper, i * 0.32f, 0.975f, -0.2f, 0.1f, 0.006f, 0.14f, i * 12f, 0f);
                }
            });
        }

        public static GameObject SlotMachine()
        {
            return Static("SlotMachine", new Vector3(0f, 1.05f, 0f), new Vector3(0.85f, 2.1f, 0.7f), r =>
            {
                B(r, VelvetDark, 0f, 0.5f, 0f, 0.8f, 1f, 0.66f, 0f, 0.05f);
                B(r, Chrome, 0f, 1.04f, 0.04f, 0.84f, 0.09f, 0.74f);
                B(r, Velvet, 0f, 1.5f, -0.05f, 0.78f, 0.86f, 0.52f, 0f, 0.06f);
                B(r, Chrome, 0f, 1.45f, 0.22f, 0.66f, 0.42f, 0.02f);
                B(r, ScreenGlow, 0f, 1.45f, 0.235f, 0.58f, 0.34f, 0.01f, 0f, 0f);
                B(r, AmberGlow, 0f, 1.83f, 0.215f, 0.6f, 0.14f, 0.02f);
                Art.Part(r, "crown", Art.Cylinder(0.3f, 0.5f, 20), Gold, new Vector3(0f, 1.93f, -0.05f), new Vector3(90f, 0f, 0f), new Vector3(1.25f, 1f, 0.75f));
                for (int i = -3; i <= 3; i++)
                {
                    Art.Part(r, "bulb", Art.Ball(0.022f), i % 2 == 0 ? RedGlow : LampGlow, new Vector3(i * 0.1f, 2.14f - Mathf.Abs(i) * 0.022f, 0.19f));
                }

                B(r, Chrome, 0f, 0.82f, 0.345f, 0.5f, 0.07f, 0.06f);
                B(r, Black, 0f, 0.55f, 0.335f, 0.4f, 0.16f, 0.02f);
                C(r, Chrome, 0.46f, 1.4f, 0f, 0.022f, 0.5f, new Vector3(0f, 0f, -12f), 8);
                Art.Part(r, "knob", Art.Ball(0.065f), RedGlow, new Vector3(0.515f, 1.66f, 0f));
            });
        }

        public static GameObject Sofa()
        {
            return Static("Sofa", new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1f, 0.95f), r =>
            {
                B(r, VelvetDark, 0f, 0.22f, 0f, 2.3f, 0.28f, 0.9f, 0f, 0.07f);
                for (int i = -1; i <= 1; i++)
                {
                    B(r, Velvet, i * 0.66f, 0.45f, 0.06f, 0.64f, 0.2f, 0.74f, 0f, 0.09f);
                    B(r, Velvet, i * 0.66f, 0.8f, -0.31f, 0.64f, 0.62f, 0.26f, 0f, 0.11f);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, Velvet, side * 1.12f, 0.52f, 0f, 0.26f, 0.5f, 0.92f, 0f, 0.11f);
                    C(r, Brass, side * 1.05f, 0.05f, 0.34f, 0.04f, 0.1f);
                    C(r, Brass, side * 1.05f, 0.05f, -0.34f, 0.04f, 0.1f);
                }
            });
        }

        public static GameObject BarCounter()
        {
            return Static("BarCounter", new Vector3(0f, 0.6f, 0f), new Vector3(8f, 1.2f, 0.8f), r =>
            {
                B(r, DarkWood, 0f, 0.55f, 0f, 7.9f, 1.1f, 0.62f);
                B(r, Marble, 0f, 1.15f, 0f, 8f, 0.1f, 0.84f, 0f, 0.03f);
                C(r, Brass, 0f, 0.2f, -0.42f, 0.03f, 7.8f, new Vector3(0f, 0f, 90f), 8);
                for (int i = -5; i <= 5; i++)
                {
                    B(r, Leather, i * 0.72f, 0.62f, -0.325f, 0.56f, 0.72f, 0.05f, 0f, 0.025f);
                    Art.Part(r, "stud", Art.Ball(0.025f), Gold, new Vector3(i * 0.72f, 0.62f, -0.36f));
                }

                B(r, PinkGlow, 0f, 1.06f, -0.35f, 7.8f, 0.025f, 0.02f);
            });
        }

        public static GameObject BackBar()
        {
            return Static("BackBar", new Vector3(0f, 1.2f, 0f), new Vector3(7f, 2.4f, 0.4f), r =>
            {
                B(r, DarkWood, 0f, 1.3f, -0.14f, 7f, 2.6f, 0.08f);
                B(r, Chrome, 0f, 1.75f, -0.095f, 6.6f, 1.3f, 0.01f);
                B(r, DarkWood, 0f, 0.5f, 0.02f, 7f, 1f, 0.36f);
                Material[] glass = { BottleGreen, BottleAmber, BottleClear, BottleAmber };
                for (int shelf = 0; shelf < 3; shelf++)
                {
                    float y = 1.02f + shelf * 0.52f;
                    B(r, Brass, 0f, y, 0.02f, 6.8f, 0.04f, 0.28f);
                    for (int i = 0; i < 24; i++)
                    {
                        float x = -3.2f + i * 0.28f;
                        float height = 0.2f + ((i * 7 + shelf * 3) % 5) * 0.028f;
                        C(r, glass[(i + shelf) % 4], x, y + height * 0.5f, 0.02f, 0.055f, height, default(Vector3), 8);
                        C(r, glass[(i + shelf) % 4], x, y + height + 0.05f, 0.02f, 0.018f, 0.1f, default(Vector3), 6);
                    }
                }

                B(r, AmberGlow, 0f, 2.6f, 0f, 6.8f, 0.04f, 0.06f);
            });
        }

        public static GameObject Bed()
        {
            return Static("Bed", new Vector3(0f, 0.45f, 0f), new Vector3(2.2f, 0.9f, 2.4f), r =>
            {
                B(r, DarkWood, 0f, 0.22f, 0f, 2.2f, 0.34f, 2.4f, 0f, 0.05f);
                B(r, White, 0f, 0.5f, 0f, 2.05f, 0.24f, 2.25f, 0f, 0.1f);
                B(r, Velvet, 0f, 0.6f, 0.45f, 2.1f, 0.1f, 1.45f, 0f, 0.04f);
                B(r, Gold, 0f, 0.655f, 0.1f, 2.12f, 0.02f, 0.28f);
                B(r, White, -0.5f, 0.68f, -0.8f, 0.75f, 0.18f, 0.45f, 6f, 0.08f);
                B(r, White, 0.5f, 0.68f, -0.8f, 0.75f, 0.18f, 0.45f, -5f, 0.08f);
                B(r, VelvetDark, 0f, 1f, -1.18f, 2.3f, 1.3f, 0.12f, 0f, 0.05f);
                for (int i = -3; i <= 3; i++)
                {
                    Art.Part(r, "button", Art.Ball(0.03f), Gold, new Vector3(i * 0.3f, 1.2f, -1.11f));
                }
            });
        }

        public static GameObject Dresser()
        {
            return Static("Dresser", new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 1.1f, 0.6f), r =>
            {
                B(r, Wood, 0f, 0.55f, 0f, 1.8f, 1f, 0.55f, 0f, 0.03f);
                B(r, Marble, 0f, 1.08f, 0f, 1.9f, 0.07f, 0.62f);
                for (int row = 0; row < 3; row++)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        B(r, DarkWood, side * 0.44f, 0.24f + row * 0.3f, 0.285f, 0.82f, 0.26f, 0.02f);
                        Art.Part(r, "pull", Art.Ball(0.03f), Brass, new Vector3(side * 0.44f, 0.24f + row * 0.3f, 0.31f));
                    }
                }

                B(r, Black, -0.4f, 1.34f, 0f, 0.6f, 0.44f, 0.36f, 8f, 0.06f);
                B(r, CyanGlow, -0.37f, 1.36f, 0.185f, 0.4f, 0.28f, 0.01f, 8f);
                B(r, Brass, 0f, 1.95f, -0.25f, 1.1f, 0.9f, 0.04f);
                B(r, Chrome, 0f, 1.95f, -0.225f, 0.98f, 0.78f, 0.01f);
            });
        }

        public static GameObject Stove()
        {
            return Static("Stove", new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 1f, 0.8f), r =>
            {
                B(r, Steel, 0f, 0.46f, 0f, 1.4f, 0.92f, 0.78f, 0f, 0.03f);
                B(r, Black, 0f, 0.93f, 0f, 1.36f, 0.04f, 0.74f);
                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -0.34f : 0.34f;
                    float z = i < 2 ? -0.18f : 0.18f;
                    C(r, Chrome, x, 0.965f, z, 0.14f, 0.025f);
                    C(r, i == 1 ? AmberGlow : Black, x, 0.975f, z, 0.08f, 0.02f);
                }

                B(r, Black, 0f, 0.42f, 0.395f, 1f, 0.46f, 0.02f);
                C(r, Chrome, 0f, 0.72f, 0.43f, 0.025f, 1.1f, new Vector3(0f, 0f, 90f), 8);
                C(r, Steel, -0.34f, 1.1f, -0.18f, 0.18f, 0.26f);
                C(r, Black, -0.34f, 1.24f, -0.18f, 0.19f, 0.02f);
            });
        }

        public static GameObject SteelCounter()
        {
            return Static("SteelCounter", new Vector3(0f, 0.5f, 0f), new Vector3(2.6f, 1f, 1f), r =>
            {
                B(r, Chrome, 0f, 0.93f, 0f, 2.6f, 0.08f, 1f);
                B(r, Steel, 0f, 0.3f, 0f, 2.4f, 0.05f, 0.85f);
                for (int i = 0; i < 4; i++)
                {
                    B(r, Steel, i % 2 == 0 ? -1.2f : 1.2f, 0.45f, i < 2 ? -0.42f : 0.42f, 0.08f, 0.9f, 0.08f);
                }

                B(r, Wood, 0.5f, 0.995f, 0.1f, 0.7f, 0.05f, 0.45f, 12f);
                for (int i = 0; i < 5; i++)
                {
                    C(r, White, -0.75f, 0.99f + i * 0.028f, -0.1f, 0.2f, 0.022f);
                }

                C(r, Steel, -0.5f, 0.45f, 0f, 0.22f, 0.26f);
                C(r, Steel, 0.45f, 0.42f, 0.05f, 0.19f, 0.2f);
            });
        }

        public static GameObject Shelving()
        {
            return Static("Shelving", new Vector3(0f, 1.1f, 0f), new Vector3(2.4f, 2.2f, 0.6f), r =>
            {
                for (int i = 0; i < 4; i++)
                {
                    B(r, Steel, i % 2 == 0 ? -1.17f : 1.17f, 1.1f, i < 2 ? -0.27f : 0.27f, 0.06f, 2.2f, 0.06f);
                }

                for (int shelf = 0; shelf < 4; shelf++)
                {
                    float y = 0.25f + shelf * 0.6f;
                    B(r, Steel, 0f, y, 0f, 2.4f, 0.05f, 0.6f);
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -0.9f + i * 0.45f;
                        if ((i + shelf) % 3 == 0) B(r, Cream, x, y + 0.17f, 0f, 0.34f, 0.3f, 0.4f, i * 9f);
                        else if ((i + shelf) % 3 == 1) C(r, Chrome, x, y + 0.15f, 0f, 0.15f, 0.26f);
                        else C(r, Wood, x, y + 0.2f, 0f, 0.13f, 0.36f);
                    }
                }
            });
        }

        public static GameObject VaultDoor()
        {
            return Static("VaultDoor", new Vector3(0f, 1.6f, 0f), new Vector3(3.4f, 3.2f, 0.5f), r =>
            {
                B(r, Steel, 0f, 1.6f, -0.1f, 3.4f, 3.2f, 0.2f, 0f, 0.06f);
                C(r, Chrome, 0f, 1.6f, 0.06f, 1.4f, 0.16f, new Vector3(90f, 0f, 0f), 36);
                C(r, Steel, 0f, 1.6f, 0.16f, 1.15f, 0.1f, new Vector3(90f, 0f, 0f), 36);
                for (int i = 0; i < 12; i++)
                {
                    float a = i * Mathf.PI / 6f;
                    Art.Part(r, "bolt", Art.Ball(0.08f), Chrome, new Vector3(Mathf.Cos(a) * 1.27f, 1.6f + Mathf.Sin(a) * 1.27f, 0.15f));
                }

                C(r, Brass, 0f, 1.6f, 0.26f, 0.2f, 0.14f, new Vector3(90f, 0f, 0f));
                for (int i = 0; i < 3; i++)
                {
                    C(r, Brass, 0f, 1.6f, 0.3f, 0.045f, 1.25f, new Vector3(0f, 0f, i * 60f), 8);
                }
            });
        }

        public static GameObject Pillar()
        {
            return Static("Pillar", new Vector3(0f, 2.1f, 0f), new Vector3(0.7f, 4.2f, 0.7f), r =>
            {
                C(r, Marble, 0f, 2.1f, 0f, 0.28f, 4.2f, default(Vector3), 20);
                C(r, Brass, 0f, 0.14f, 0f, 0.38f, 0.28f, default(Vector3), 20);
                C(r, Brass, 0f, 4.05f, 0f, 0.38f, 0.3f, default(Vector3), 20);
                C(r, Gold, 0f, 1.1f, 0f, 0.3f, 0.05f, default(Vector3), 20);
            });
        }

        // ---- decoration without collision --------------------------------------

        public static GameObject Chandelier()
        {
            return Prefab("Chandelier", r =>
            {
                C(r, Brass, 0f, -0.25f, 0f, 0.02f, 0.5f, default(Vector3), 6);
                C(r, Gold, 0f, -0.55f, 0f, 0.14f, 0.14f);
                for (int tier = 0; tier < 2; tier++)
                {
                    int count = tier == 0 ? 10 : 6;
                    float radius = tier == 0 ? 0.62f : 0.34f;
                    for (int i = 0; i < count; i++)
                    {
                        float a = i * Mathf.PI * 2f / count;
                        var at = new Vector3(Mathf.Cos(a) * radius, -0.62f + tier * 0.2f, Mathf.Sin(a) * radius);
                        Art.Part(r, "arm", Art.Box(radius, 0.02f, 0.02f, 0f), Brass, new Vector3(at.x * 0.5f, at.y, at.z * 0.5f),
                            new Vector3(0f, -a * Mathf.Rad2Deg, 0f));
                        Art.Part(r, "bulb", Art.Ball(0.05f), LampGlow, at + Vector3.up * 0.07f, Vector3.zero, new Vector3(1f, 1.5f, 1f));
                        Art.Part(r, "drop", Art.Ball(0.028f), Chrome, at + Vector3.down * 0.09f, Vector3.zero, new Vector3(1f, 2f, 1f));
                    }
                }
            });
        }

        public static GameObject Sconce()
        {
            return Prefab("Sconce", r =>
            {
                B(r, Brass, 0f, 0f, 0.02f, 0.14f, 0.34f, 0.04f);
                C(r, Brass, 0f, -0.02f, 0.1f, 0.015f, 0.16f, new Vector3(90f, 0f, 0f), 6);
                Art.Part(r, "shade", Art.Lathe("shade", 14, 0.11f, -0.1f, 0.07f, 0.1f), LampGlow, new Vector3(0f, 0.08f, 0.18f));
            });
        }

        public static GameObject Painting(int variant)
        {
            return Prefab("Painting" + variant, r =>
            {
                Material[] tones = { VelvetDark, Felt, Leather };
                B(r, Gold, 0f, 0f, 0.02f, 1.3f, 0.95f, 0.05f);
                B(r, tones[variant % 3], 0f, 0f, 0.05f, 1.14f, 0.8f, 0.01f);
                C(r, AmberGlow, -0.2f + variant * 0.2f, 0.1f, 0.058f, 0.13f, 0.005f, new Vector3(90f, 0f, 0f), 20);
                B(r, Black, 0f, -0.22f, 0.058f, 1.1f, 0.22f, 0.004f);
                B(r, Cream, 0.2f - variant * 0.15f, -0.08f, 0.059f, 0.09f, 0.4f, 0.004f);
            });
        }

        public static GameObject Plant()
        {
            return Prefab("Plant", r =>
            {
                Art.Part(r, "pot", Art.Lathe("pot", 16, 0f, 0f, 0.2f, 0.02f, 0.3f, 0.55f, 0.32f, 0.6f, 0f, 0.56f), Brass, Vector3.zero);
                for (int i = 0; i < 11; i++)
                {
                    float a = i * 2.4f;
                    Art.Part(r, "frond", Art.Ball(0.1f), Green,
                        new Vector3(Mathf.Cos(a) * 0.24f, 0.95f + (i % 4) * 0.17f, Mathf.Sin(a) * 0.24f),
                        new Vector3(35f, -a * Mathf.Rad2Deg + 90f, 0f), new Vector3(0.7f, 0.22f, 3f));
                }

                C(r, DarkWood, 0f, 0.85f, 0f, 0.035f, 0.8f, default(Vector3), 6);
                var capsule = r.gameObject.AddComponent<CapsuleCollider>();
                capsule.center = new Vector3(0f, 0.6f, 0f);
                capsule.radius = 0.32f;
                capsule.height = 1.3f;
                SetLayer(r.gameObject, GameLayers.Level);
            });
        }

        // ---- physics props -------------------------------------------------------

        private static GameObject Dynamic(string name, float mass, float damage, float radius, Vector3 center,
            bool breakable, string debris, System.Action<Transform> build)
        {
            return Prefab(name, root =>
            {
                build(root);
                var body = root.gameObject.AddComponent<Rigidbody>();
                body.mass = mass;
                body.drag = 0.2f;
                body.angularDrag = 0.6f;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                var prop = root.gameObject.AddComponent<PhysicsProp>();
                Art.Set(prop, "impactDamage", damage);
                Art.Set(prop, "radius", radius);
                Art.Set(prop, "centerOffset", center);
                Art.Set(prop, "breakable", breakable);
                Art.Set(prop, "debrisColor", Art.Hex(debris));
                SetLayer(root.gameObject, GameLayers.Prop);
            });
        }

        public static GameObject Chair()
        {
            return Dynamic("Chair", 6f, 75f, 0.5f, new Vector3(0f, 0.55f, 0f), false, "8A5328", r =>
            {
                B(r, Wood, 0f, 0.48f, 0f, 0.52f, 0.07f, 0.52f);
                B(r, Velvet, 0f, 0.535f, 0f, 0.46f, 0.06f, 0.46f, 0f, 0.025f);
                for (int i = 0; i < 4; i++)
                {
                    B(r, DarkWood, i % 2 == 0 ? -0.22f : 0.22f, 0.23f, i < 2 ? -0.22f : 0.22f, 0.055f, 0.46f, 0.055f);
                }

                B(r, DarkWood, -0.22f, 0.8f, -0.23f, 0.055f, 0.58f, 0.055f);
                B(r, DarkWood, 0.22f, 0.8f, -0.23f, 0.055f, 0.58f, 0.055f);
                B(r, Velvet, 0f, 0.93f, -0.23f, 0.4f, 0.28f, 0.06f, 0f, 0.025f);
                Solid(r, new Vector3(0f, 0.27f, 0f), new Vector3(0.52f, 0.54f, 0.52f));
                Solid(r, new Vector3(0f, 0.82f, -0.23f), new Vector3(0.5f, 0.56f, 0.08f));
            });
        }

        public static GameObject Stool()
        {
            return Dynamic("Stool", 5f, 65f, 0.45f, new Vector3(0f, 0.4f, 0f), false, "4A2417", r =>
            {
                C(r, Leather, 0f, 0.76f, 0f, 0.2f, 0.1f);
                C(r, Chrome, 0f, 0.4f, 0f, 0.035f, 0.66f, default(Vector3), 8);
                C(r, Chrome, 0f, 0.035f, 0f, 0.22f, 0.07f);
                C(r, Brass, 0f, 0.28f, 0f, 0.12f, 0.025f);
                Solid(r, new Vector3(0f, 0.405f, 0f), new Vector3(0.4f, 0.81f, 0.4f));
            });
        }

        public static GameObject SideTable()
        {
            return Dynamic("SideTable", 9f, 80f, 0.55f, new Vector3(0f, 0.35f, 0f), false, "4A2414", r =>
            {
                C(r, DarkWood, 0f, 0.66f, 0f, 0.42f, 0.06f, default(Vector3), 20);
                C(r, Brass, 0f, 0.35f, 0f, 0.05f, 0.62f, default(Vector3), 8);
                C(r, DarkWood, 0f, 0.03f, 0f, 0.3f, 0.06f, default(Vector3), 20);
                Solid(r, new Vector3(0f, 0.35f, 0f), new Vector3(0.66f, 0.7f, 0.66f));
            });
        }

        public static GameObject Crate()
        {
            return Dynamic("Crate", 12f, 90f, 0.55f, new Vector3(0f, 0.33f, 0f), false, "8A5328", r =>
            {
                B(r, Wood, 0f, 0.33f, 0f, 0.66f, 0.66f, 0.66f);
                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, DarkWood, 0f, 0.33f + side * 0.28f, 0f, 0.69f, 0.08f, 0.69f);
                    B(r, DarkWood, side * 0.3f, 0.33f, 0f, 0.09f, 0.68f, 0.68f);
                }

                Solid(r, new Vector3(0f, 0.33f, 0f), new Vector3(0.68f, 0.66f, 0.68f));
            });
        }

        public static GameObject Bottle(int variant)
        {
            Material glass = variant % 2 == 0 ? BottleGreen : BottleAmber;
            return Dynamic("Bottle" + variant % 2, 0.6f, 45f, 0.3f, new Vector3(0f, 0.17f, 0f), true,
                variant % 2 == 0 ? "3E9C62" : "C98E2F", r =>
            {
                Art.Part(r, "glass", Art.Lathe("bottle", 14, 0f, 0f, 0.065f, 0f, 0.065f, 0.19f, 0.022f, 0.26f, 0.022f, 0.34f, 0f, 0.34f), glass, Vector3.zero);
                C(r, Gold, 0f, 0.345f, 0f, 0.026f, 0.025f, default(Vector3), 10);
                C(r, Paper, 0f, 0.11f, 0f, 0.067f, 0.08f);
                Solid(r, new Vector3(0f, 0.175f, 0f), new Vector3(0.13f, 0.35f, 0.13f));
            });
        }

        public static GameObject PoolCue()
        {
            return Dynamic("PoolCue", 0.8f, 70f, 0.4f, new Vector3(0f, 0.04f, 0f), false, "D8C79E", r =>
            {
                C(r, Cream, 0f, 0.04f, 0.3f, 0.018f, 0.9f, new Vector3(90f, 0f, 0f), 8);
                C(r, DarkWood, 0f, 0.04f, -0.45f, 0.028f, 0.6f, new Vector3(90f, 0f, 0f), 8);
                C(r, CyanGlow, 0f, 0.04f, 0.76f, 0.019f, 0.025f, new Vector3(90f, 0f, 0f), 8);
                Solid(r, new Vector3(0f, 0.04f, 0f), new Vector3(0.07f, 0.07f, 1.5f));
            });
        }

        public static GameObject Lamp()
        {
            return Dynamic("Lamp", 3f, 55f, 0.4f, new Vector3(0f, 0.3f, 0f), true, "FFD89A", r =>
            {
                C(r, Brass, 0f, 0.025f, 0f, 0.13f, 0.05f);
                C(r, Brass, 0f, 0.22f, 0f, 0.025f, 0.4f, default(Vector3), 8);
                Art.Part(r, "shade", Art.Lathe("lampshade", 18, 0.22f, 0.34f, 0.12f, 0.58f), LampGlow, Vector3.zero);
                Solid(r, new Vector3(0f, 0.29f, 0f), new Vector3(0.32f, 0.58f, 0.32f));
            });
        }
    }
}
