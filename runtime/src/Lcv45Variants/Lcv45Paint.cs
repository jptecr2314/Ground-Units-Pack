using System;
using System.Collections.Generic;
using System.Linq;
using JpT.Mods.NuclearOption.Assets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.Lcv45
{
    // Repaint the installed UV atlas while retaining its normal, gloss and occlusion inputs.
    internal sealed class Lcv45Paint
    {
        sealed class Surface
        {
            public readonly Material Stock;
            readonly Texture source;
            readonly string albedoProperty;
            readonly int width, height;
            readonly Vector3[] positions;
            readonly bool[] covered;

            public Surface(Material material, Texture atlas, string property)
            {
                Stock = material;
                source = atlas;
                albedoProperty = property;
                width = Mathf.Min(2048, atlas.width);
                height = Mathf.Min(2048, atlas.height);
                positions = new Vector3[width * height];
                covered = new bool[width * height];
            }

            public void Add(Vector3[] points, Vector2[] uv, int[] triangles, Matrix4x4 transform)
            {
                Vector2 Texel(int n) => new Vector2(uv[n].x * width, uv[n].y * height);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int ia = triangles[i], ib = triangles[i + 1], ic = triangles[i + 2];
                    var a = Texel(ia);
                    var b = Texel(ib);
                    var c = Texel(ic);
                    var ab = b - a;
                    var ac = c - a;
                    float area = ab.x * ac.y - ab.y * ac.x;
                    if (Mathf.Abs(area) < .00001f) continue;
                    int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x)));
                    int maxX = Mathf.Min(width - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x)));
                    int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y)));
                    int maxY = Mathf.Min(height - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                    var p = transform.MultiplyPoint3x4(points[ia]);
                    var u = transform.MultiplyVector(points[ib] - points[ia]);
                    var v = transform.MultiplyVector(points[ic] - points[ia]);
                    for (int y = minY; y <= maxY; y++)
                    for (int x = minX; x <= maxX; x++)
                    {
                        var offset = new Vector2(x + .5f, y + .5f) - a;
                        float beta = (offset.x * ac.y - offset.y * ac.x) / area;
                        float gamma = (ab.x * offset.y - ab.y * offset.x) / area;
                        if (beta < 0 || gamma < 0 || beta + gamma > 1) continue;
                        int index = y * width + x;
                        covered[index] = true;
                        positions[index] = p + beta * u + gamma * v;
                    }
                }
            }

            public Material Build(bool hull, bool mmr)
            {
                var atlas = new Texture2D(width, height, TextureFormat.RGBA32, true)
                    { name = Stock.name + " | LCV45 installed-atlas livery", anisoLevel = 8 };
                var previous = RenderTexture.active;
                var target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                try
                {
                    Graphics.Blit(source, target);
                    RenderTexture.active = target;
                    atlas.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    var colors = atlas.GetPixels32();
                    for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                    {
                        int pix = y * width + x;
                        int nearest = covered[pix] ? pix : FindCovered(x, y);
                        if (nearest >= 0) colors[pix] = Repaint(colors[pix], positions[nearest], hull, mmr);
                        else if (albedoProperty == "_BaseColor")
                            colors[pix] = Repaint(colors[pix], new Vector3((float)x / width, 0, (float)y / height), false, mmr);
                    }
                    atlas.SetPixels32(colors);
                    atlas.Apply(true, true);
                    var paint = new Material(Stock) { name = Stock.name + " | LCV45 graphite camouflage" };
                    paint.SetTexture(albedoProperty, atlas);
                    return paint;
                }
                catch
                {
                    Object.Destroy(atlas);
                    throw;
                }
                finally
                {
                    RenderTexture.active = previous;
                    RenderTexture.ReleaseTemporary(target);
                }
            }

            int FindCovered(int x, int y)
            {
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int sx = x + dx, sy = y + dy;
                    if (sx < 0 || sx >= width || sy < 0 || sy >= height) continue;
                    int index = sy * width + sx;
                    if (covered[index]) return index;
                }
                return -1;
            }
        }

        static readonly Color[] palette = {
            new Color32(44, 52, 52, 255), new Color32(67, 76, 66, 255),
            new Color32(89, 99, 87, 255), new Color32(98, 98, 87, 255)
        };
        static readonly Quaternion paintAngle = Quaternion.Euler(0, 31f, 0);
        readonly Dictionary<Material, Surface> surfaces = new Dictionary<Material, Surface>();
        readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        readonly bool mmr;
        Material hullMaterial;

        public Lcv45Paint(bool mmr) { this.mmr = mmr; }

        public void Add(MeshRenderer renderer, Mesh mesh, Transform vehicle, bool hull)
        {
            var materials = renderer.sharedMaterials;
            if (hull) hullMaterial = materials[0];
            var transform = vehicle.worldToLocalMatrix * renderer.localToWorldMatrix;
            var copy = mesh.isReadable ? mesh : NativeMeshCopy.Read(mesh);
            try
            {
                var points = copy.vertices;
                var uv = copy.uv;
                for (int i = 0; i < copy.subMeshCount && i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    var albedo = material.HasProperty("_BaseMap") ? "_BaseMap" : "_BaseColor";
                    int slot = material.shader.FindPropertyIndex(albedo);
                    var atlas = slot >= 0 && material.shader.GetPropertyType(slot) == UnityEngine.Rendering.ShaderPropertyType.Texture
                        ? material.GetTexture(albedo) : null;
                    if (!atlas || uv.Length != points.Length) continue;
                    if (!surfaces.TryGetValue(material, out var surface))
                        surfaces.Add(material, surface = new Surface(material, atlas, albedo));
                    surface.Add(points, uv, copy.GetTriangles(i), transform);
                }
            }
            finally { if (copy != mesh) Object.Destroy(copy); }
            renderers.Add(renderer);
        }

        public void Apply()
        {
            var painted = surfaces.ToDictionary(entry => entry.Key,
                entry => entry.Value.Build(entry.Key == hullMaterial, mmr));
            foreach (var renderer in renderers)
                renderer.sharedMaterials = renderer.sharedMaterials.Select(material =>
                    painted.TryGetValue(material, out var replacement) ? replacement : material).ToArray();
        }

        static Color32 Repaint(Color32 old, Vector3 p, bool hull, bool mmr)
        {
            Color pixel = old;
            var paintCoord = paintAngle * p;
            float x = Mathf.Floor(paintCoord.x / .18f) * .18f;
            float y = Mathf.Floor(paintCoord.y / .15f) * .15f;
            float z = Mathf.Floor(paintCoord.z / .25f) * .25f;
            float pattern = Mathf.PerlinNoise(4.17f + 1.27f * x + .51f * y, 7.49f + 1.27f * z + .36f * y);
            var pigment = pattern < .39f ? palette[0] : pattern < .525f ? palette[1] : pattern < .65f ? palette[2] : palette[3];
            float brightness = pixel.grayscale;
            float weathering = Mathf.Lerp(.58f, 1.38f, Mathf.InverseLerp(.12f, .65f, brightness));
            float grain = Mathf.PerlinNoise(p.x * 114f + 5.1f * p.y, p.z * 114f - 13f * p.y);
            pigment *= weathering * Mathf.Lerp(.93f, 1.06f, grain);
            float glass = Mathf.InverseLerp(.025f, .13f, pixel.b - pixel.r);
            float trim = 1f - Mathf.InverseLerp(.071f, .205f, brightness);
            if (hull && (p.y < -.76f || (p.z < -2.62f && p.y < -.67f) || (p.z > 2.6f && p.y < -.1f)))
                trim = 1f;
            Color output = Color.Lerp(pigment, pixel * .9f, Mathf.Max(glass, trim));
            if (hull && Stencil(p, mmr))
                output = Color.Lerp(output, new Color32(185, 186, 160, 255), .54f + .12f * grain);
            output.a = pixel.a;
            return output;
        }

        static readonly int[] numeral5 = { 7, 4, 4, 7, 1, 1, 7 };
        static readonly int[] numeral7 = { 7, 1, 1, 2, 2, 4, 4 };
        static readonly int[] numeral0 = { 7, 5, 5, 5, 5, 5, 7 };
        static readonly int[] numeral3 = { 7, 1, 1, 7, 1, 1, 7 };

        static bool Stencil(Vector3 p, bool mmr)
        {
            if (Mathf.Abs(p.x) < 1.02f || p.y < -.36f || p.y >= -.06f) return false;
            float sideZ = -(p.z + .51f) * Mathf.Sign(p.x);
            int col = Mathf.FloorToInt((sideZ + .29f) * 7f / .58f);
            if (col < 0 || col > 6 || col == 3) return false;
            int row = Mathf.Clamp(Mathf.FloorToInt((-.06f - p.y) * 7f / .30f), 0, 6);
            var digit = col < 3 ? (mmr ? numeral0 : numeral5) : (mmr ? numeral3 : numeral7);
            return (digit[row] & (4 >> (col < 3 ? col : col - 4))) != 0;
        }
    }
}
