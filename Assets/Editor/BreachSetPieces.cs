using UnityEngine;

namespace Breach.EditorTools
{
    // Materials and reusable prefabs for the back-of-house rooms and ambush entrances.
    internal static partial class Kit
    {
        public static Material Brick, Concrete, Corrugated, Lino, OfficeWall, Hazard, Rust, Teal, TubeGlow;

        private static void BuildSetPieceMaterials()
        {
            Brick = Art.Mat("Brick", "FFFFFF", 0f, 0.06f, 0f, Art.Texture("brick", (u, v) =>
            {
                float row = Mathf.Floor(v * 12f);
                float x = Mathf.Repeat(u * 5f + row * 0.5f, 1f);
                float y = Mathf.Repeat(v * 12f, 1f);
                if (x < 0.035f || y < 0.12f) return Art.Hex("2A201C");
                float tone = 0.7f + Art.Noise(Mathf.Floor(u * 5f + row * 0.5f) * 0.37f, row * 0.21f, 7f) * 0.6f;
                return Art.Hex("6B2F22") * (tone * (0.9f + Art.Noise(u, v, 60f) * 0.2f));
            }));
            Concrete = Art.Mat("Concrete", "FFFFFF", 0f, 0.22f, 0f, Art.Texture("concrete", (u, v) =>
            {
                float n = 0.75f + Art.Noise(u, v, 6f) * 0.35f + (Art.Noise(u, v, 80f) - 0.5f) * 0.18f;
                if (Mathf.Repeat(u * 2f, 1f) < 0.006f || Mathf.Repeat(v * 2f, 1f) < 0.006f) n *= 0.55f;
                return Art.Hex("5E5B56") * n;
            }));
            Corrugated = Art.Mat("Corrugated", "FFFFFF", 0.55f, 0.4f, 0f, Art.Texture("corrugated", (u, v) =>
            {
                float ridge = 0.72f + 0.28f * Mathf.Sin(u * Mathf.PI * 2f * 14f);
                return Art.Hex("5F6B70") * (ridge * (0.85f + Art.Noise(u, v, 9f) * 0.3f));
            }));
            Lino = Art.Mat("Lino", "FFFFFF", 0.02f, 0.55f, 0f, Art.Texture("lino", (u, v) =>
            {
                bool dark = (Mathf.FloorToInt(u * 6f) + Mathf.FloorToInt(v * 6f)) % 2 == 0;
                return (dark ? Art.Hex("47503F") : Art.Hex("6A705A")) * (0.9f + Art.Noise(u, v, 40f) * 0.2f);
            }));
            OfficeWall = Art.Mat("OfficeWall", "FFFFFF", 0f, 0.12f, 0f, Art.Texture("officewall", (u, v) =>
                Art.Hex("9C9A80") * (0.93f + Art.Noise(u, v, 50f) * 0.14f)));
            Hazard = Art.Mat("Hazard", "E0A81E", 0.1f, 0.35f);
            Rust = Art.Mat("Rust", "8A3B1E", 0.35f, 0.3f);
            Teal = Art.Mat("Teal", "1F5C66", 0.2f, 0.4f);
            TubeGlow = Art.Mat("TubeGlow", "E8F2E4", 0f, 0.2f, 1.8f);
        }

        // ---- gambling den ------------------------------------------------------

        public static GameObject RouletteTable()
        {
            return Static("RouletteTable", new Vector3(0f, 0.5f, 0f), new Vector3(2.7f, 1f, 1.3f), r =>
            {
                B(r, DarkWood, 0f, 0.82f, 0f, 2.7f, 0.14f, 1.3f);
                B(r, Felt, 0.45f, 0.9f, 0f, 1.6f, 0.03f, 1.1f);
                C(r, Wood, -0.8f, 0.94f, 0f, 0.52f, 0.1f, default(Vector3), 32);
                C(r, Black, -0.8f, 1f, 0f, 0.4f, 0.03f, default(Vector3), 32);
                C(r, Gold, -0.8f, 1.05f, 0f, 0.06f, 0.14f);
                for (int i = 0; i < 18; i++)
                {
                    float a = i * Mathf.PI / 9f;
                    B(r, i % 2 == 0 ? Velvet : White, -0.8f + Mathf.Cos(a) * 0.33f, 1.02f, Mathf.Sin(a) * 0.33f, 0.06f, 0.012f, 0.06f);
                }

                for (int i = 0; i < 12; i++)
                {
                    B(r, i % 2 == 0 ? Velvet : Black, -0.1f + (i % 6) * 0.22f, 0.92f, i < 6 ? -0.22f : 0.06f, 0.18f, 0.01f, 0.24f);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, DarkWood, side * 1.1f, 0.38f, 0f, 0.2f, 0.76f, 0.9f);
                }
            });
        }

        // A green-shaded lamp on a cord. Hang it from the ceiling; the room adds the light.
        public static GameObject HangingLamp()
        {
            return Prefab("HangingLamp", r =>
            {
                C(r, Black, 0f, -0.55f, 0f, 0.012f, 1.1f, default(Vector3), 6);
                Art.Part(r, "shade", Art.Lathe("lampshade", 20, 0.36f, -0.1f, 0.08f, 0.14f), Teal, new Vector3(0f, -1.18f, 0f));
                Art.Part(r, "bulb", Art.Ball(0.08f), LampGlow, new Vector3(0f, -1.22f, 0f));
            });
        }

        public static GameObject Barrel()
        {
            return Static("Barrel", new Vector3(0f, 0.48f, 0f), new Vector3(0.66f, 0.96f, 0.66f), r =>
            {
                C(r, Rust, 0f, 0.48f, 0f, 0.32f, 0.96f, default(Vector3), 18);
                foreach (float y in new[] { 0.06f, 0.34f, 0.64f, 0.92f })
                {
                    C(r, Steel, 0f, y, 0f, 0.338f, 0.05f, default(Vector3), 18);
                }
            });
        }

        // ---- back office -------------------------------------------------------

        public static GameObject Desk()
        {
            return Static("Desk", new Vector3(0f, 0.55f, 0f), new Vector3(1.8f, 1.1f, 0.85f), r =>
            {
                B(r, DarkWood, 0f, 0.76f, 0f, 1.8f, 0.07f, 0.85f);
                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, Wood, side * 0.64f, 0.36f, 0f, 0.46f, 0.72f, 0.76f);
                    for (int i = 0; i < 3; i++)
                    {
                        B(r, Brass, side * 0.64f, 0.16f + i * 0.22f, -0.39f, 0.16f, 0.025f, 0.02f);
                    }
                }

                B(r, Wood, 0f, 0.5f, 0.36f, 0.84f, 0.44f, 0.03f);
                // Monitor, keyboard, papers and a banker's lamp.
                B(r, Black, -0.12f, 1.02f, 0.18f, 0.5f, 0.38f, 0.12f);
                B(r, ScreenGlow, -0.12f, 1.02f, 0.115f, 0.42f, 0.3f, 0.01f, 0f, 0f);
                B(r, Cream, -0.12f, 0.81f, -0.14f, 0.5f, 0.04f, 0.18f);
                B(r, Paper, 0.44f, 0.8f, -0.08f, 0.26f, 0.03f, 0.34f, 12f);
                B(r, Black, -0.66f, 0.84f, -0.1f, 0.2f, 0.1f, 0.24f, -18f);
                C(r, Brass, 0.66f, 0.92f, 0.2f, 0.02f, 0.28f, default(Vector3), 8);
                C(r, Green, 0.66f, 1.07f, 0.2f, 0.07f, 0.3f, new Vector3(0f, 0f, 90f));
            });
        }

        public static GameObject FilingCabinet()
        {
            return Static("FilingCabinet", new Vector3(0f, 0.72f, 0f), new Vector3(0.6f, 1.44f, 0.64f), r =>
            {
                B(r, Steel, 0f, 0.72f, 0f, 0.6f, 1.44f, 0.62f);
                for (int i = 0; i < 4; i++)
                {
                    float y = 0.2f + i * 0.34f;
                    B(r, Corrugated, 0f, y, 0.32f, 0.52f, 0.3f, 0.02f);
                    B(r, Chrome, 0f, y + 0.05f, 0.345f, 0.18f, 0.025f, 0.025f);
                    B(r, Paper, 0f, y - 0.05f, 0.333f, 0.14f, 0.06f, 0.008f);
                }
            });
        }

        public static GameObject Safe()
        {
            return Static("Safe", new Vector3(0f, 0.6f, 0f), new Vector3(1f, 1.2f, 0.9f), r =>
            {
                B(r, Black, 0f, 0.6f, 0f, 1f, 1.2f, 0.88f, 0f, 0.06f);
                B(r, Steel, 0f, 0.6f, 0.45f, 0.8f, 1f, 0.04f);
                C(r, Chrome, -0.14f, 0.68f, 0.5f, 0.12f, 0.08f, new Vector3(90f, 0f, 0f), 24);
                B(r, Brass, 0.2f, 0.6f, 0.5f, 0.06f, 0.34f, 0.06f);
            });
        }

        // ---- loading area ------------------------------------------------------

        public static GameObject CargoStack()
        {
            return Static("CargoStack", new Vector3(0f, 0.95f, 0f), new Vector3(2.3f, 1.9f, 1.25f), r =>
            {
                for (int i = -1; i <= 1; i += 2)
                {
                    Case(r, i * 0.575f, 0.5f, 0f, 1.1f, 1f, 1.2f);
                }

                Case(r, -0.15f, 1.45f, 0f, 1.5f, 0.9f, 1.15f);
                B(r, Hazard, -0.15f, 1.45f, 0.59f, 0.4f, 0.22f, 0.01f);
            });
        }

        private static void Case(Transform r, float x, float y, float z, float w, float h, float d)
        {
            B(r, Wood, x, y, z, w - 0.04f, h - 0.04f, d - 0.04f);
            for (int side = -1; side <= 1; side += 2)
            {
                B(r, DarkWood, x, y + side * (h * 0.5f - 0.06f), z, w, 0.1f, d);
                B(r, DarkWood, x + side * (w * 0.5f - 0.06f), y, z, 0.1f, h, d);
            }
        }

        public static GameObject PalletLoad()
        {
            return Static("PalletLoad", new Vector3(0f, 0.7f, 0f), new Vector3(1.35f, 1.4f, 1.15f), r =>
            {
                for (int i = -1; i <= 1; i++)
                {
                    B(r, Wood, i * 0.55f, 0.06f, 0f, 0.14f, 0.12f, 1.15f);
                }

                for (int i = -2; i <= 2; i++)
                {
                    B(r, Wood, 0f, 0.15f, i * 0.25f, 1.35f, 0.05f, 0.18f);
                }

                for (int i = 0; i < 4; i++)
                {
                    float x = i % 2 == 0 ? -0.33f : 0.33f;
                    float y = i < 2 ? 0.48f : 1.08f;
                    B(r, Cream, x, y, 0f, 0.62f, 0.58f, 0.98f, i == 3 ? 7f : 0f);
                    B(r, Leather, x, y, 0.5f, 0.14f, 0.58f, 0.01f, i == 3 ? 7f : 0f);
                }
            });
        }

        public static GameObject Trailer()
        {
            return Static("Trailer", new Vector3(0f, 1.55f, 0f), new Vector3(6.4f, 3.1f, 2.5f), r =>
            {
                B(r, Cream, 0f, 1.95f, 0f, 6.3f, 2.2f, 2.4f, 0f, 0.05f);
                for (int i = -5; i <= 5; i++)
                {
                    B(r, Steel, i * 0.55f, 1.95f, 0f, 0.07f, 2.24f, 2.44f);
                }

                B(r, Velvet, 0f, 2.2f, 1.235f, 3.4f, 0.55f, 0.02f);
                B(r, Velvet, 0f, 2.2f, -1.235f, 3.4f, 0.55f, 0.02f);
                B(r, Black, 0f, 0.74f, 0f, 6.4f, 0.22f, 2.2f);
                foreach (float x in new[] { -2.5f, -1.6f, 2.2f })
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        C(r, Black, x, 0.45f, side * 1.08f, 0.45f, 0.3f, new Vector3(90f, 0f, 0f), 20);
                        C(r, Chrome, x, 0.45f, side * 1.24f, 0.16f, 0.04f, new Vector3(90f, 0f, 0f), 12);
                    }
                }
            });
        }

        public static GameObject Forklift()
        {
            return Static("Forklift", new Vector3(0f, 1.1f, 0.2f), new Vector3(1.4f, 2.2f, 2.4f), r =>
            {
                B(r, Hazard, 0f, 0.72f, -0.2f, 1.3f, 0.75f, 1.6f, 0f, 0.1f);
                B(r, Black, 0f, 1.16f, -0.6f, 0.9f, 0.14f, 0.5f);
                B(r, Leather, 0f, 1.36f, -0.78f, 0.56f, 0.4f, 0.12f);
                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, Black, side * 0.58f, 1.7f, 0.42f, 0.08f, 1.25f, 0.08f);
                    B(r, Black, side * 0.58f, 1.7f, -0.9f, 0.08f, 1.25f, 0.08f);
                    B(r, Steel, side * 0.36f, 1.1f, 0.72f, 0.1f, 2.1f, 0.1f);
                    B(r, Steel, side * 0.3f, 0.12f, 1.14f, 0.14f, 0.07f, 0.82f);
                    C(r, Black, side * 0.62f, 0.33f, 0.36f, 0.33f, 0.24f, new Vector3(0f, 0f, 90f), 18);
                    C(r, Black, side * 0.6f, 0.27f, -0.82f, 0.27f, 0.22f, new Vector3(0f, 0f, 90f), 18);
                }

                B(r, Black, 0f, 2.34f, -0.24f, 1.26f, 0.07f, 1.42f);
                B(r, Steel, 0f, 0.42f, 0.76f, 0.9f, 0.5f, 0.06f);
                Art.Part(r, "beacon", Art.Ball(0.08f), AmberGlow, new Vector3(0f, 2.44f, -0.6f));
            });
        }

        // A closed roller shutter, 3.2 wide, with a hazard-striped frame. Faces +z.
        public static GameObject Shutter()
        {
            return Prefab("Shutter", r =>
            {
                for (int i = 0; i < 15; i++)
                {
                    B(r, Steel, 0f, 0.1f + i * 0.2f, i % 2 * 0.02f, 3.2f, 0.19f, 0.06f);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        B(r, i % 2 == 0 ? Hazard : Black, side * 1.72f, 0.155f + i * 0.31f, 0.06f, 0.2f, 0.31f, 0.1f);
                    }
                }

                B(r, Black, 0f, 3.22f, 0.08f, 3.66f, 0.3f, 0.2f);
                Art.Part(r, "lamp", Art.Ball(0.09f), RedGlow, new Vector3(1.5f, 3.22f, 0.22f));
            });
        }

        // A staff door left ajar against the wall: where a doorway ambush steps out. Faces +z.
        public static GameObject SideDoor()
        {
            return Prefab("SideDoor", r =>
            {
                B(r, Black, 0f, 1.2f, 0.01f, 1.3f, 2.4f, 0.03f);
                for (int side = -1; side <= 1; side += 2)
                {
                    B(r, Brass, side * 0.72f, 1.22f, 0.05f, 0.14f, 2.44f, 0.14f);
                }

                B(r, Brass, 0f, 2.5f, 0.05f, 1.58f, 0.14f, 0.14f);
                // The leaf swings out from the right-hand jamb.
                Transform leaf = Art.Node(r, "leaf", new Vector3(0.66f, 0f, 0.08f), new Vector3(0f, 70f, 0f));
                B(leaf, Teal, -0.62f, 1.18f, 0f, 1.22f, 2.34f, 0.07f);
                B(leaf, Chrome, -1.1f, 1.15f, 0.06f, 0.06f, 0.2f, 0.05f);
                B(r, RedGlow, 0f, 2.68f, 0.06f, 0.36f, 0.13f, 0.05f);
            });
        }
    }
}
