using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dse.Stride.Samples.MetaQuest
{
    // One static, unlit mesh in both Scene view and the headset. The scene owns the five box colliders.
    [ExecuteAlways, RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class Pier : MonoBehaviour
    {
        private Mesh mesh;

        private void OnEnable()
        {
            var pier = new Geometry();
            pier.Build();
            mesh = new Mesh { name = "Quest pier", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(pier.vertices);
            mesh.SetColors(pier.colors);
            mesh.SetTriangles(pier.indices, 0);
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        private void OnDisable()
        {
            if (!mesh) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }

        internal sealed class Geometry
        {
            internal readonly List<Vector3> vertices = new List<Vector3>();
            internal readonly List<Color32> colors = new List<Color32>();
            internal readonly List<int> indices = new List<int>();

            private const int Navy = 0x193847, Mint = 0x56e9c2, Amber = 0xffb24e, White = 0xfff7d9;

            private void Point(Vector3 p, int rgb)
            {
                vertices.Add(p);
                colors.Add(new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255));
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int lower, int upper)
            {
                int i = vertices.Count;
                Point(a, lower); Point(b, lower); Point(c, upper); Point(d, upper);
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
                indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
            }

            private void Triangle(Vector3 a, Vector3 b, Vector3 c, int color)
            {
                int i = vertices.Count;
                Point(a, color); Point(b, color); Point(c, color);
                indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
            }

            private void Box(float x, float y, float z, float width, float height, float depth, int color)
            {
                var a = new Vector3(x - width / 2, y - height / 2, z - depth / 2);
                var b = a + Vector3.right * width;
                var c = b + Vector3.forward * depth;
                var d = a + Vector3.forward * depth;
                var h = Vector3.up * height;
                int shade = (color >> 1) & 0x7f7f7f;
                Quad(a, b, b + h, a + h, color, color);
                Quad(c, d, d + h, c + h, shade, shade);
                Quad(a, d, d + h, a + h, shade, shade);
                Quad(b, c, c + h, b + h, shade, shade);
                Quad(a + h, b + h, c + h, d + h, color, color);
                Quad(a, b, c, d, shade, shade);
            }

            internal void Build()
            {
                Lake();
                Box(0, -0.15f, 5, 3.6f, 0.2f, 14, Navy);
                for (int i = 0; i < 56; i++)
                    Box(0, -0.03f, -1.875f + i * 0.25f, 3.6f, 0.06f, 0.241f,
                        i % 3 == 0 ? 0xc38a64 : i % 3 == 1 ? 0xd09c74 : 0xd7a47c);

                foreach (int side in new[] { -1, 1 })
                {
                    Box(side * 1.5f, 0.26f, 13, 0.12f, 2.2f, 0.12f, Navy);
                    Box(side * 1.7f, 0.9f, 5, 0.11f, 0.08f, 14, Navy);
                    Box(side * 1.7f, 0.46f, 5, 0.04f, 0.035f, 14, Navy);
                    Box(side * 1.23f, 0.006f, 5, 0.045f, 0.012f, 12, White);
                    for (int i = -2; i <= 12; i += 2)
                    {
                        Box(side * 1.7f, 0.45f, i, 0.14f, 1.05f, 0.14f, Navy);
                        Box(side * 1.7f, 1, i, 0.14f, 0.06f, 0.14f, White);
                    }
                    for (int i = 1; i < 10; i++)
                        Box(side * 1.04f, 0.006f, i, 0.33f, 0.012f, 0.06f, White);
                }

                Box(0, 0.01f, 0, 2.5f, 0.02f, 0.14f, Mint);
                Box(0, 0.01f, 5, 2.5f, 0.02f, 0.14f, Mint);
                for (int i = 0; i < 16; i++)
                    for (int j = 0; j < 2; j++)
                        Box((i - 7.5f) * 0.16f, 0.01f, 9.92f + j * 0.16f, 0.16f, 0.02f, 0.16f,
                            (i + j) % 2 == 0 ? Navy : White);

                Gate(5, Mint);
                Gate(10, Amber);
                Box(0, 0.9f, -1.8f, 3.4f, 0.12f, 0.12f, Navy);
                Box(0, 0.9f, 11, 3.4f, 0.12f, 0.12f, Navy);
                Box(0, 1.7f, 13, 4.3f, 0.76f, 0.1f, Navy);
                Box(0, 1.3f, 13, 4.3f, 0.05f, 0.1f, Amber);
            }

            private void Gate(int distance, int paint)
            {
                foreach (int side in new[] { -1, 1 })
                {
                    Box(side * 1.65f, 1.5f, distance, 0.15f, 3, 0.15f, Navy);
                    Box(side * 1.65f, 1.85f, distance - 0.08f, 0.09f, 1.9f, 0.02f, paint);
                }
                Box(0, 3, distance, 3.45f, 0.2f, 0.16f, paint);
                Box(0, 3, distance, 0.91f, 0.62f, 0.22f, Navy);
                // Five and ten are painted in block numerals, visible without a font or canvas.
                float z = distance - 0.12f;
                bool five = distance == 5;
                float x = five ? 0 : 0.075f;
                Box(x, 3.2f, z, 0.24f, 0.05f, 0.01f, paint);
                Box(x, 2.8f, z, 0.24f, 0.05f, 0.01f, paint);
                if (five) Box(x, 3, z, 0.24f, 0.05f, 0.01f, paint);
                else Box(-0.18f, 3, z, 0.05f, 0.45f, 0.01f, paint);
                Box(x - 0.095f, five ? 3.1f : 3, z, 0.05f, five ? 0.2f : 0.4f, 0.01f, paint);
                Box(x + 0.095f, five ? 2.9f : 3, z, 0.05f, five ? 0.2f : 0.4f, 0.01f, paint);
            }

            private void Lake()
            {
                var random = new System.Random(42);
                Vector3 Rim(double angle, float radius, float y) =>
                    new Vector3((float)Math.Sin(angle) * radius, y, (float)Math.Cos(angle) * radius);
                var sun = new Vector3(-26, 17, 46);
                Vector3 SunEdge(double angle) => sun + new Vector3((float)Math.Sin(angle), (float)Math.Cos(angle), 0) * 3;
                for (int i = 0; i < 48; i++)
                {
                    double a = i * Math.PI / 24, b = (i + 1) * Math.PI / 24;
                    Triangle(sun, SunEdge(a), SunEdge(b), 0xfff6cf);
                    Triangle(Rim(a, 62, 27), Rim(b, 62, 27), Vector3.up * 64, 0x77c5e6);
                    Quad(Rim(a, 62, -2), Rim(b, 62, -2), Rim(b, 62, 27), Rim(a, 62, 27), 0xffecd2, 0x77c5e6);
                    for (int layer = 0; layer < 2; layer++)
                    {
                        int color = layer == 0 ? 0x8eacbb : 0x407987;
                        float radius = layer == 0 ? 49 : 34;
                        float h = (float)(3 + random.NextDouble() * 10) / (layer + 1);
                        var peak = Rim((a + b) / 2, radius, h);
                        var left = Rim(a - 0.12, radius, -1);
                        var right = Rim(b + 0.12, radius, -1);
                        var foot = Rim((a + b) / 2, radius, -1);
                        Triangle(left, foot, peak, color);
                        Triangle(foot, right, peak, color + 0x101010);
                        if (h > 8)
                        {
                            var cap = peak * 0.998f;
                            Triangle(cap, cap + (left - peak) * 0.23f, cap + (foot - peak) * 0.18f, 0xe1eff0);
                            Triangle(cap, cap + (foot - peak) * 0.18f, cap + (right - peak) * 0.28f, 0xf8f8ec);
                        }
                    }
                }
                Quad(new Vector3(-50, -0.75f, -50), new Vector3(50, -0.75f, -50),
                     new Vector3(50, -0.75f, 50), new Vector3(-50, -0.75f, 50), 0x008397, 0x72cacf);
                for (int i = 0; i < 125; i++)
                {
                    var start = new Vector3(random.Next(-24, 25), -0.73f, random.Next(-24, 25));
                    var end = start + Vector3.right * (0.35f + (float)random.NextDouble() * 2);
                    var across = Vector3.forward * 0.065f;
                    Quad(start, end, end + across, start + across, 0x92d9d4, 0x92d9d4);
                }
            }
        }
    }
}
