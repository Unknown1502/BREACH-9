using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    // Original procedural materials, textures and meshes, saved as project assets.
    internal static class Art
    {
        public const string Root = "Assets/Breach/Generated";

        private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        public static void Begin()
        {
            Materials.Clear();
            Meshes.Clear();
            AssetDatabase.DeleteAsset(Root);
            foreach (string folder in new[] { "Materials", "Meshes", "Textures", "Prefabs" })
            {
                Directory.CreateDirectory(Root + "/" + folder);
            }

            AssetDatabase.Refresh();
        }

        public static Color Hex(string hex)
        {
            Color color;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out color))
            {
                throw new ArgumentException("Bad colour " + hex);
            }

            return color;
        }

        public static Material Mat(string name, string hex, float metallic = 0f, float smooth = 0.2f,
            float glow = 0f, Texture2D texture = null)
        {
            Material material;
            if (Materials.TryGetValue(name, out material))
            {
                return material;
            }

            material = new Material(Shader.Find("Standard"));
            material.color = Hex(hex);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smooth);
            material.mainTexture = texture;
            if (glow > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Hex(hex).linear * glow);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            return Save(name, material);
        }

        public static Material ShaderMat(string name, string shader)
        {
            Material material;
            if (Materials.TryGetValue(name, out material))
            {
                return material;
            }

            Shader found = Shader.Find(shader);
            if (found == null)
            {
                throw new InvalidOperationException("Missing shader " + shader);
            }

            return Save(name, new Material(found));
        }

        private static Material Save(string name, Material material)
        {
            AssetDatabase.CreateAsset(material, Root + "/Materials/" + name + ".mat");
            Materials[name] = material;
            return material;
        }

        public static Texture2D Texture(string name, Func<float, float, Color> pixel)
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    pixels[y * size + x] = pixel(x / (float)size, y / (float)size);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply(true);
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.anisoLevel = 8;
            AssetDatabase.CreateAsset(texture, Root + "/Textures/" + name + ".asset");
            return texture;
        }

        public static float Noise(float u, float v, float frequency)
        {
            return Mathf.PerlinNoise(u * frequency + 11.3f, v * frequency + 4.7f);
        }

        // Box with chamfered edges. UVs are in metres (2 m per tile) so patterns keep their scale.
        public static Mesh Box(float width, float height, float depth, float bevel = 0.02f)
        {
            string key = "box_" + Key(width) + "_" + Key(height) + "_" + Key(depth) + "_" + Key(bevel);
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh))
            {
                return mesh;
            }

            var half = new Vector3(width, height, depth) * 0.5f;
            float b = Mathf.Min(bevel, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.9f);
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();

            // Corner point of the chamfered box for signs s, lying on the face normal to `axis`.
            Func<Vector3, int, Vector3> corner = (s, axis) =>
            {
                var p = new Vector3(s.x * (half.x - b), s.y * (half.y - b), s.z * (half.z - b));
                p[axis] = s[axis] * half[axis];
                return p;
            };

            for (int axis = 0; axis < 3; axis++)
            {
                int u = (axis + 1) % 3;
                int v = (axis + 2) % 3;
                for (int side = -1; side <= 1; side += 2)
                {
                    var quad = new Vector3[4];
                    int[,] order = { { -1, -1 }, { -1, 1 }, { 1, 1 }, { 1, -1 } };
                    for (int i = 0; i < 4; i++)
                    {
                        var s = Vector3.zero;
                        s[axis] = side;
                        s[u] = order[i, 0];
                        s[v] = order[i, 1];
                        quad[i] = corner(s, axis);
                    }

                    Poly(vertices, uvs, triangles, quad);
                }

                // The four chamfer strips running along this axis.
                for (int a = -1; a <= 1; a += 2)
                {
                    for (int c = -1; c <= 1; c += 2)
                    {
                        var low = Vector3.zero;
                        low[axis] = -1;
                        low[u] = a;
                        low[v] = c;
                        Vector3 high = low;
                        high[axis] = 1;
                        Poly(vertices, uvs, triangles,
                            new[] { corner(low, u), corner(high, u), corner(high, v), corner(low, v) });
                    }
                }
            }

            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
                Poly(vertices, uvs, triangles, new[] { corner(s, 0), corner(s, 1), corner(s, 2) });
            }

            mesh = new Mesh { name = key };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return SaveMesh(key, mesh);
        }

        private static void Poly(List<Vector3> vertices, List<Vector2> uvs, List<int> triangles, Vector3[] points)
        {
            Vector3 centre = Vector3.zero;
            foreach (Vector3 p in points)
            {
                centre += p;
            }

            centre /= points.Length;
            Vector3 normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]);
            if (Vector3.Dot(normal, centre) < 0f)
            {
                Array.Reverse(points);
                normal = -normal;
            }

            normal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            int start = vertices.Count;
            foreach (Vector3 p in points)
            {
                vertices.Add(p);
                Vector2 uv = normal.x >= normal.y && normal.x >= normal.z ? new Vector2(p.z, p.y)
                    : normal.y >= normal.z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
                uvs.Add(uv * 0.5f);
            }

            for (int i = 1; i < points.Length - 1; i++)
            {
                triangles.Add(start);
                triangles.Add(start + i);
                triangles.Add(start + i + 1);
            }
        }

        // Surface of revolution. Profile is (radius, height) pairs ordered bottom to top.
        public static Mesh Lathe(string key, int sides, params float[] profile)
        {
            Mesh mesh;
            if (Meshes.TryGetValue(key, out mesh))
            {
                return mesh;
            }

            int rings = profile.Length / 2;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s <= sides; s++)
                {
                    float angle = s * Mathf.PI * 2f / sides;
                    vertices.Add(new Vector3(Mathf.Cos(angle) * profile[r * 2], profile[r * 2 + 1], Mathf.Sin(angle) * profile[r * 2]));
                    uvs.Add(new Vector2(s / (float)sides, profile[r * 2 + 1]));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s;
                    int up = a + sides + 1;
                    triangles.AddRange(new[] { a, up, up + 1, a, up + 1, a + 1 });
                }
            }

            mesh = new Mesh { name = key };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return SaveMesh(key, mesh);
        }

        public static Mesh Cylinder(float radius, float height, int sides = 14)
        {
            float h = height * 0.5f;
            float e = Mathf.Min(radius, height) * 0.08f;
            return Lathe("cyl_" + Key(radius) + "_" + Key(height) + "_" + sides, sides,
                0f, -h, radius - e, -h, radius, -h + e, radius, h - e, radius - e, h, 0f, h);
        }

        public static Mesh Ball(float radius)
        {
            var profile = new float[18];
            for (int i = 0; i < 9; i++)
            {
                float a = -Mathf.PI * 0.5f + i * Mathf.PI / 8f;
                profile[i * 2] = i == 0 || i == 8 ? 0f : Mathf.Cos(a) * radius;
                profile[i * 2 + 1] = Mathf.Sin(a) * radius;
            }

            return Lathe("ball_" + Key(radius), 14, profile);
        }

        // Rounded limb hanging downwards from its pivot.
        public static Mesh Limb(float top, float bottom, float length)
        {
            return Lathe("limb_" + Key(top) + "_" + Key(bottom) + "_" + Key(length), 10,
                0f, -length - bottom * 0.6f, bottom * 0.75f, -length - bottom * 0.4f, bottom, -length,
                Mathf.Lerp(bottom, top, 0.55f) * 1.05f, -length * 0.45f, top, 0f, top * 0.75f, top * 0.5f, 0f, top * 0.65f);
        }

        private static Mesh SaveMesh(string key, Mesh mesh)
        {
            AssetDatabase.CreateAsset(mesh, Root + "/Meshes/" + key + ".asset");
            Meshes[key] = mesh;
            return mesh;
        }

        private static string Key(float value)
        {
            return Mathf.RoundToInt(value * 1000f).ToString().Replace('-', 'n');
        }

        // A visible part: mesh + material under a parent. No collider.
        public static GameObject Part(Transform parent, string name, Mesh mesh, Material material,
            Vector3 position, Vector3 euler = default(Vector3), Vector3? scale = null)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = euler;
            part.transform.localScale = scale ?? Vector3.one;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        public static Transform Node(Transform parent, string name, Vector3 position, Vector3 euler = default(Vector3))
        {
            var node = new GameObject(name).transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            node.localEulerAngles = euler;
            return node;
        }

        public static void Set(UnityEngine.Object target, string field, object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException(target.GetType().Name + " has no field " + field);
            }

            var array = value as UnityEngine.Object[];
            if (array != null)
            {
                property.arraySize = array.Length;
                for (int i = 0; i < array.Length; i++)
                {
                    property.GetArrayElementAtIndex(i).objectReferenceValue = array[i];
                }
            }
            else if (value is float) property.floatValue = (float)value;
            else if (value is int) property.intValue = (int)value;
            else if (value is bool) property.boolValue = (bool)value;
            else if (value is string) property.stringValue = (string)value;
            else if (value is Color) property.colorValue = (Color)value;
            else if (value is Vector3) property.vector3Value = (Vector3)value;
            else if (value is Bounds) property.boundsValue = (Bounds)value;
            else if (value is Enum) property.enumValueIndex = Convert.ToInt32(value);
            else property.objectReferenceValue = (UnityEngine.Object)value;

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
