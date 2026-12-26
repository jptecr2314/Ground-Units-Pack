using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal sealed class AeroSentryPaint
    {
        readonly int width, height;
        readonly Vector3[] points;
        readonly byte[] coverage;
        readonly Color32[] source;
        readonly Color stockGreen, hullGreen, hullGray;

        public AeroSentryPaint(Material anvil, Material hull)
        {
            var anvilAtlas = Atlas(anvil);
            width = anvilAtlas.width;
            height = anvilAtlas.height;
            source = Read(anvilAtlas, width, height);
            var hullPixels = Read(Atlas(hull), width, height);
            points = new Vector3[width * height];
            coverage = new byte[width * height];
            stockGreen = Palette(source, false);
            hullGreen = Palette(hullPixels, false);
            hullGray = Palette(hullPixels, true);
        }

        static Texture Atlas(Material material)
        {
            var texture = material.HasProperty("_BaseMap") ? material.GetTexture("_BaseMap") : material.mainTexture;
            if (!texture) throw new InvalidDataException("Missing native AeroSentry paint input: " + material.name);
            return texture;
        }

        static Color32[] Read(Texture texture, int w, int h)
        {
            var previous = RenderTexture.active;
            var temp = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var copy = new Texture2D(w, h, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(texture, temp);
                RenderTexture.active = temp;
                copy.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temp);
                Object.Destroy(copy);
            }
        }

        static Color Palette(Color32[] pixels, bool gray)
        {
            var red = new int[256];
            var green = new int[256];
            var blue = new int[256];
            int count = 0;
            foreach (var p in pixels)
            {
                bool match = gray
                    ? Math.Max(p.r, Math.Max(p.g, p.b)) - Math.Min(p.r, Math.Min(p.g, p.b)) < 13 &&
                      Math.Min(p.r, Math.Min(p.g, p.b)) > 93 && Math.Max(p.r, Math.Max(p.g, p.b)) < 145
                    : p.g - p.r > 3 && p.g - p.b > 11 && p.r > 31 && p.g < 115;
                if (!match) continue;
                red[p.r]++;
                green[p.g]++;
                blue[p.b]++;
                count++;
            }
            if (count == 0) throw new InvalidDataException("Could not sample the native camouflage palette");
            float Median(int[] histogram)
            {
                int running = 0;
                for (int n = 0; n < histogram.Length; n++)
                    if ((running += histogram[n]) >= (count + 1) / 2) return n / 255f;
                return 1;
            }
            return new Color(Median(red), Median(green), Median(blue), 1);
        }

        public void Add(float[] vertices, float[] uv, int[] triangles, Vector3 offset, bool paint)
        {
            Vector2 Texel(int i) => new Vector2(uv[2*i] * width, uv[2*i+1] * height);
            Vector3 Position(int i) => new Vector3(vertices[i*3],vertices[i*3+1],vertices[i*3+2]) + offset;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int ia = triangles[i], ib = triangles[i+1], ic = triangles[i+2];
                var a = Texel(ia);
                var b = Texel(ib);
                var c = Texel(ic);
                var ab = b - a;
                var ac = c - a;
                float det = ab.x * ac.y - ab.y * ac.x;
                if (Mathf.Abs(det) < 1e-7f) continue;
                int xmin = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
                int ymin = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
                int xmax = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
                int ymax = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
                var pa = Position(ia);
                var pb = Position(ib) - pa;
                var pc = Position(ic) - pa;
                for (int y = ymin; y <= ymax; y++)
                for (int x = xmin; x <= xmax; x++)
                {
                    var pixel = new Vector2(x + .5f - a.x, y + .5f - a.y);
                    float v = (pixel.x * ac.y - pixel.y * ac.x) / det;
                    float w = (ab.x * pixel.y - ab.y * pixel.x) / det;
                    if (v < 0 || w < 0 || v + w > 1) continue;
                    int index = y * width + x;
                    if (!paint) coverage[index] = 2;
                    else if (coverage[index] == 0)
                    {
                        points[index] = pa + v * pb + w * pc;
                        coverage[index] = 1;
                    }
                }
            }
        }

        public Material Create(Material anvil, out int changed)
        {
            changed = 0;
            var originalCoverage = (byte[])coverage.Clone();
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                if (originalCoverage[i] != 0) continue;
                for (int dy = -2; dy <= 2 && coverage[i] == 0; dy++)
                for (int dx = -2; dx <= 2 && coverage[i] == 0; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sy < 0 || sx >= width || sy >= height) continue;
                    int neighbour = sy * width + sx;
                    if (originalCoverage[neighbour] != 1) continue;
                    coverage[i] = 1;
                    points[i] = points[neighbour];
                }
            }
            for (int i = 0; i < source.Length; i++)
            {
                if (coverage[i] != 1) continue;
                Color p = source[i];
                float strength = Mathf.Clamp01((p.g-p.b-.035f)/.052f) *
                    Mathf.Clamp01((p.g-p.r+.004f)/.023f) *
                    Mathf.Clamp01((p.r-.105f)/.075f) * Mathf.Clamp01((.55f-p.g)/.14f);
                if (strength <= 0) continue;
                var position = points[i] / .14f;
                position = new Vector3(Mathf.Floor(position.x), Mathf.Floor(position.y),
                    Mathf.Floor(position.z)) / 3f;
                float field = Mathf.PerlinNoise(7.3f + position.x + .63f * position.y,
                    13.2f + position.z + .31f * position.y);
                var tint = field > .52f ? hullGreen : hullGray;
                float wear = Mathf.Clamp(p.grayscale - stockGreen.grayscale, -.2f, .23f) * .66f;
                tint += new Color(wear, wear, wear, 0);
                tint.a = p.a;
                source[i] = Color.Lerp(p, tint, strength);
                changed++;
            }
            if (changed == 0) throw new InvalidDataException("No native paint pixels matched the turret UV masks");
            var atlas = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "AeroSentry-57-2 generated from installed paint",
                anisoLevel = 8
            };
            atlas.SetPixels32(source);
            atlas.Apply(true, true);
            var result = new Material(anvil) { name = "AeroSentry-57-2 turret paint" };
            result.mainTexture = atlas;
            if (result.HasProperty("_BaseMap")) result.SetTexture("_BaseMap", atlas);
            return result;
        }
    }
}
