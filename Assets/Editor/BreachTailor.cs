using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    // The free base character is a bare body. This dresses it: the covered parts are smoothed
    // and pushed out a little, and the clothes are painted in UV space from each texel's position
    // on the standing body, so collar, cuffs and lapels are clean lines.
    internal static class Tailor
    {
        public enum HairCut
        {
            Slick,
            // Bald crown with mutton chops and a moustache.
            Chops,
            // Hair all round, under whatever volume is added on top.
            Full
        }

        // One character's wardrobe. Colours are hex, as everywhere else in the builder.
        public sealed class Style
        {
            public string Name;
            public string Jacket, JacketStripe, Lapel, Shirt, Tie, Trousers, TrouserStripe, Shoe, Sole, Hem, Button, Hair;
            // Points of a second colour at the top of the lapels.
            public string CollarPoints;
            public string SkinTint = "FFFFFF";
            public bool Turtleneck;
            public HairCut Cut;
            // Extra thickness of the clothes, in metres.
            public float Girth;
            public float Smoothness = 0.18f;
        }

        private enum Cloth
        {
            Skin,
            Hair,
            Jacket,
            Lapel,
            Shirt,
            Tie,
            Cuff,
            Belt,
            Trousers,
            Shoe
        }

        private enum Limb
        {
            Head,
            Trunk,
            Arm,
            Hand,
            Foot
        }

        // Where the body's landmarks are, standing at the origin and facing +Z.
        public sealed class Marks
        {
            public Vector3 Neck, Pelvis, Chest, HeadCentre;
            public Vector3 ElbowLeft, ElbowRight, WristLeft, WristRight;
            public float EyeY, AnkleY;
        }

        private const int Size = 1024;

        public static Mesh Cut(SkinnedMeshRenderer body, Matrix4x4 toRoot, Marks marks, Style style)
        {
            Mesh source = body.sharedMesh;
            Vector3[] local = source.vertices;
            var points = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                points[i] = toRoot.MultiplyPoint3x4(local[i]);
            }

            Limb[] limbs = Limbs(body);
            int[] triangles = source.triangles;

            // Vertices are split along texture seams; move them as one so no cracks open.
            var weld = new int[points.Length];
            var found = new Dictionary<Vector3Int, int>();
            var welded = new List<Vector3>();
            var kind = new List<Cloth>();
            for (int i = 0; i < points.Length; i++)
            {
                var key = Vector3Int.RoundToInt(points[i] * 20000f);
                if (!found.TryGetValue(key, out weld[i]))
                {
                    weld[i] = welded.Count;
                    found[key] = weld[i];
                    welded.Add(points[i]);
                    kind.Add(Classify(points[i], limbs[i], marks, style));
                }
            }

            var neighbours = new HashSet<int>[welded.Count];
            for (int i = 0; i < welded.Count; i++)
            {
                neighbours[i] = new HashSet<int>();
            }

            for (int t = 0; t < triangles.Length; t += 3)
            {
                for (int e = 0; e < 3; e++)
                {
                    int a = weld[triangles[t + e]];
                    int b = weld[triangles[t + (e + 1) % 3]];
                    if (a != b)
                    {
                        neighbours[a].Add(b);
                        neighbours[b].Add(a);
                    }
                }
            }

            // Cloth hides muscle definition, and leather hides toes.
            var current = welded.ToArray();
            for (int pass = 0; pass < 24; pass++)
            {
                var next = (Vector3[])current.Clone();
                for (int i = 0; i < current.Length; i++)
                {
                    Cloth cloth = kind[i];
                    if (cloth == Cloth.Skin || cloth == Cloth.Hair || (cloth != Cloth.Shoe && pass >= 7) ||
                        neighbours[i].Count == 0)
                    {
                        continue;
                    }

                    Vector3 sum = Vector3.zero;
                    foreach (int n in neighbours[i])
                    {
                        sum += current[n];
                    }

                    next[i] = Vector3.Lerp(current[i], sum / neighbours[i].Count, 0.55f);
                }

                current = next;
            }

            Vector3[] normals = Normals(current, weld, triangles);
            for (int i = 0; i < current.Length; i++)
            {
                float out_ = Puff(kind[i], style);
                foreach (int n in neighbours[i])
                {
                    // Hug the neck and wrists where the cloth ends.
                    if (kind[n] == Cloth.Skin)
                    {
                        out_ *= 0.35f;
                        break;
                    }
                }

                current[i] += normals[i] * out_;
            }

            normals = Normals(current, weld, triangles);
            Matrix4x4 back = toRoot.inverse;
            var moved = new Vector3[local.Length];
            var turned = new Vector3[local.Length];
            for (int i = 0; i < local.Length; i++)
            {
                moved[i] = back.MultiplyPoint3x4(current[weld[i]]);
                turned[i] = back.MultiplyVector(normals[weld[i]]).normalized;
            }

            Mesh mesh = UnityEngine.Object.Instantiate(source);
            mesh.name = style.Name + "_body";
            mesh.vertices = moved;
            mesh.normals = turned;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Art.Root + "/Meshes/" + mesh.name + ".asset");
            return mesh;
        }

        public static Material Paint(SkinnedMeshRenderer body, Matrix4x4 toRoot, Marks marks, string skinPath,
            string normalPath, Style style)
        {
            Mesh mesh = body.sharedMesh;
            Vector3[] local = mesh.vertices;
            Vector2[] uvs = mesh.uv;
            int[] triangles = mesh.triangles;
            Limb[] limbs = Limbs(body);
            Texture2D skin = Load(skinPath);
            Texture2D bumps = Load(normalPath);

            var albedo = new Color[Size * Size];
            var normal = new Color[Size * Size];
            var filled = new bool[Size * Size];
            Color tint = Art.Hex(style.SkinTint);
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = triangles[t], b = triangles[t + 1], c = triangles[t + 2];
                Vector3 pa = toRoot.MultiplyPoint3x4(local[a]);
                Vector3 pb = toRoot.MultiplyPoint3x4(local[b]);
                Vector3 pc = toRoot.MultiplyPoint3x4(local[c]);
                Vector2 ua = uvs[a] * Size, ub = uvs[b] * Size, uc = uvs[c] * Size;
                float area = (ub.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (ub.y - ua.y);
                if (Mathf.Abs(area) < 1e-6f)
                {
                    continue;
                }

                int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ua.x, Mathf.Min(ub.x, uc.x))));
                int maxX = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(ua.x, Mathf.Max(ub.x, uc.x))));
                int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(ua.y, Mathf.Min(ub.y, uc.y))));
                int maxY = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(ua.y, Mathf.Max(ub.y, uc.y))));
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        var p = new Vector2(x + 0.5f, y + 0.5f);
                        float wb = ((p.x - ua.x) * (uc.y - ua.y) - (uc.x - ua.x) * (p.y - ua.y)) / area;
                        float wc = ((ub.x - ua.x) * (p.y - ua.y) - (p.x - ua.x) * (ub.y - ua.y)) / area;
                        float wa = 1f - wb - wc;
                        if (wa < -0.02f || wb < -0.02f || wc < -0.02f)
                        {
                            continue;
                        }

                        Vector3 at = pa * wa + pb * wb + pc * wc;
                        Limb limb = limbs[wa >= wb && wa >= wc ? a : wb >= wc ? b : c];
                        Cloth cloth = Classify(at, limb, marks, style);
                        float u = p.x / Size, v = p.y / Size;
                        int index = y * Size + x;
                        filled[index] = true;
                        if (cloth == Cloth.Skin)
                        {
                            albedo[index] = skin.GetPixelBilinear(u, v) * tint;
                            albedo[index].a = 1f;
                            normal[index] = bumps.GetPixelBilinear(u, v);
                        }
                        else
                        {
                            float weave = Mathf.PerlinNoise(at.x * 260f + 3f, (at.y + at.z) * 260f + 7f);
                            albedo[index] = Colour(cloth, at, marks, style) * (0.93f + 0.14f * weave);
                            albedo[index].a = 1f;
                            normal[index] = new Color(0.5f, 0.5f, 1f, 1f);
                        }
                    }
                }
            }

            Bleed(albedo, normal, filled);
            Texture2D map = Save(style.Name + "Suit", albedo, false);
            Texture2D normalMap = Save(style.Name + "SuitNormal", normal, true);
            UnityEngine.Object.DestroyImmediate(skin);
            UnityEngine.Object.DestroyImmediate(bumps);

            Material material = Art.Mat(style.Name + "Suit", "FFFFFF", 0f, style.Smoothness, 0f, map);
            material.SetTexture("_BumpMap", normalMap);
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Limb[] Limbs(SkinnedMeshRenderer body)
        {
            BoneWeight[] weights = body.sharedMesh.boneWeights;
            Transform[] bones = body.bones;
            var limbs = new Limb[weights.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                string bone = bones[weights[i].boneIndex0].name;
                limbs[i] = bone == "Head" || bone.StartsWith("neck") ? Limb.Head
                    : bone.StartsWith("upperarm") || bone.StartsWith("lowerarm") ? Limb.Arm
                    : bone.StartsWith("hand") || bone.StartsWith("thumb") || bone.StartsWith("index") ||
                      bone.StartsWith("middle") || bone.StartsWith("ring") || bone.StartsWith("pinky") ? Limb.Hand
                    : bone.StartsWith("foot") || bone.StartsWith("ball") ? Limb.Foot
                    : Limb.Trunk;
            }

            return limbs;
        }

        private static float CollarHeight(Vector3 p, Marks m)
        {
            return m.Neck.y + (p.z > m.Neck.z ? 0.015f : 0.045f);
        }

        private static Cloth Classify(Vector3 p, Limb limb, Marks m, Style style)
        {
            if (limb == Limb.Arm || limb == Limb.Hand)
            {
                bool left = p.x < 0f;
                Vector3 wrist = left ? m.WristLeft : m.WristRight;
                Vector3 along = (wrist - (left ? m.ElbowLeft : m.ElbowRight)).normalized;
                float past = Vector3.Dot(p - wrist, along);
                return past > -0.005f ? Cloth.Skin : past > -0.035f ? Cloth.Cuff : Cloth.Jacket;
            }

            float collar = CollarHeight(p, m);
            // The neck is narrow; what bulges out beside it at collar height is shoulder.
            bool atNeck = new Vector2(p.x, p.z - m.Neck.z).magnitude < 0.085f;
            float neckline = style.Turtleneck ? collar + 0.035f : collar;
            if (limb == Limb.Head && p.y > neckline && (atNeck || p.y > m.Neck.y + 0.09f))
            {
                return Hair(p, m, style.Cut) ? Cloth.Hair : Cloth.Skin;
            }

            float hem = m.Pelvis.y - 0.07f;
            if (limb == Limb.Foot || p.y < m.AnkleY + 0.04f)
            {
                return Cloth.Shoe;
            }

            if (p.y < hem)
            {
                return p.y > hem - 0.012f ? Cloth.Belt : Cloth.Trousers;
            }

            // The shirt shows in a narrow V down to the button, between two lapels.
            float button = m.Chest.y - 0.04f;
            if (p.z > m.Chest.z + 0.02f && p.y > button)
            {
                float half = 0.008f + Mathf.InverseLerp(button, collar, p.y) * 0.07f;
                float x = Mathf.Abs(p.x);
                if (x < half)
                {
                    return style.Tie != null && p.y < collar - 0.025f &&
                           x < 0.016f + Mathf.InverseLerp(collar, button, p.y) * 0.012f
                        ? Cloth.Tie
                        : Cloth.Shirt;
                }

                if (x < half + 0.032f)
                {
                    return Cloth.Lapel;
                }
            }

            bool rollNeck = style.Turtleneck && limb == Limb.Head && atNeck;
            return rollNeck || (atNeck && p.y > collar - 0.012f) ? Cloth.Shirt : Cloth.Jacket;
        }

        private static bool Hair(Vector3 p, Marks m, HairCut cut)
        {
            float x = Mathf.Abs(p.x);
            float back = p.z - m.HeadCentre.z;
            bool ear = x > 0.07f && p.y > m.EyeY - 0.05f && p.y < m.EyeY + 0.02f && back > -0.035f;
            bool crown = p.y > m.EyeY + 0.07f;
            bool nape = back < -0.02f && p.y > m.EyeY - 0.035f;
            bool sideburn = x > 0.062f && p.y > m.EyeY - 0.045f && back < 0.025f;
            bool moustache = back > 0.06f && x < 0.032f && p.y > m.EyeY - 0.078f && p.y < m.EyeY - 0.064f;
            if (cut == HairCut.Chops)
            {
                bool chops = x > 0.042f && back > -0.015f && p.y > m.EyeY - 0.11f && p.y < m.EyeY - 0.005f;
                bool thick = back > 0.055f && x < 0.045f && p.y > m.EyeY - 0.082f && p.y < m.EyeY - 0.062f;
                return !ear && (chops || thick);
            }

            if (cut == HairCut.Full)
            {
                return !ear && (crown || nape || sideburn);
            }

            return !ear && (crown || nape || sideburn || moustache);
        }

        private static Color Colour(Cloth cloth, Vector3 p, Marks m, Style style)
        {
            bool stripe = Mathf.Repeat((p.x + p.z * 0.6f) / 0.03f, 1f) < 0.1f;
            switch (cloth)
            {
                case Cloth.Jacket:
                    // Two buttons below the V.
                    if (p.z > 0f && Mathf.Abs(p.x - 0.008f) < 0.009f && Mathf.Repeat(p.y, 0.09f) < 0.018f &&
                        p.y > 1.0f && p.y < 1.2f)
                    {
                        return Art.Hex(style.Button);
                    }

                    return Art.Hex(stripe ? style.JacketStripe ?? style.Jacket : style.Jacket);
                case Cloth.Lapel:
                    bool point = style.CollarPoints != null && p.y > CollarHeight(p, m) - 0.075f;
                    return Art.Hex(point ? style.CollarPoints : style.Lapel);
                case Cloth.Trousers: return Art.Hex(stripe ? style.TrouserStripe ?? style.Trousers : style.Trousers);
                case Cloth.Shirt: return Art.Hex(style.Shirt);
                case Cloth.Cuff: return Art.Hex(style.Turtleneck ? style.Jacket : style.Shirt);
                case Cloth.Tie: return Art.Hex(style.Tie);
                // The shadow line under the jacket's hem.
                case Cloth.Belt: return Art.Hex(style.Hem);
                case Cloth.Shoe: return Art.Hex(p.y < 0.025f ? style.Sole : style.Shoe);
                default: return Art.Hex(style.Hair);
            }
        }

        private static float Puff(Cloth cloth, Style style)
        {
            bool bare = cloth == Cloth.Skin || cloth == Cloth.Hair;
            return bare ? 0f : Mathf.Max(0.004f, Thickness(cloth) + (cloth == Cloth.Shoe ? 0f : style.Girth));
        }

        private static float Thickness(Cloth cloth)
        {
            switch (cloth)
            {
                case Cloth.Jacket:
                case Cloth.Lapel: return 0.018f;
                case Cloth.Shirt:
                case Cloth.Tie: return 0.012f;
                case Cloth.Trousers:
                case Cloth.Belt: return 0.012f;
                case Cloth.Shoe: return 0.011f;
                case Cloth.Cuff: return 0.008f;
                default: return 0f;
            }
        }

        private static Vector3[] Normals(Vector3[] points, int[] weld, int[] triangles)
        {
            var normals = new Vector3[points.Length];
            for (int t = 0; t < triangles.Length; t += 3)
            {
                int a = weld[triangles[t]], b = weld[triangles[t + 1]], c = weld[triangles[t + 2]];
                Vector3 face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                normals[a] += face;
                normals[b] += face;
                normals[c] += face;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                normals[i] = normals[i].normalized;
            }

            return normals;
        }

        // Spread edge colours past the seams so filtering never picks up an empty texel.
        private static void Bleed(Color[] albedo, Color[] normal, bool[] filled)
        {
            var offsets = new[] { -1, 1, -Size, Size };
            for (int pass = 0; pass < 6; pass++)
            {
                var next = (bool[])filled.Clone();
                for (int i = 0; i < filled.Length; i++)
                {
                    if (filled[i])
                    {
                        continue;
                    }

                    foreach (int offset in offsets)
                    {
                        int from = i + offset;
                        if (from >= 0 && from < filled.Length && filled[from])
                        {
                            albedo[i] = albedo[from];
                            normal[i] = normal[from];
                            next[i] = true;
                            break;
                        }
                    }
                }

                Array.Copy(next, filled, filled.Length);
            }
        }

        private static Texture2D Load(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(File.ReadAllBytes(path)))
            {
                throw new InvalidOperationException("Unreadable image " + path);
            }

            return texture;
        }

        private static Texture2D Save(string name, Color[] pixels, bool isNormal)
        {
            string path = Art.Root + "/Textures/" + name + ".png";
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.anisoLevel = 8;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
