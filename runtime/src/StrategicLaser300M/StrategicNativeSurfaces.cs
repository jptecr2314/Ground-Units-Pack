using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.StrategicLaser300M
{
    internal static class StrategicNativeSurfaces
    {
        const string TrimColor = "buildings_trim1_b";
        const string TrimNormal = "buildings_trim1_n";
        const string TrimMetal = "buildings_trim1_m";
        const int AtlasSize = 2048;
        const int TileHeight = 256;
        const string BaseMap = "_BaseMap";
        const string NormalMap = "_BumpMap";
        const string MetalMap = "_MetallicGlossMap";

        enum Finish { Concrete, Bearing, Enamel, Structure }

        static readonly Dictionary<string, Finish> Intact = new Dictionary<string, Finish>(StringComparer.Ordinal)
        {
            { "SL300 platform | industrial cast concrete", Finish.Concrete },
            { "SL300 machined bearing steel", Finish.Bearing },
            { "SL300 blue grey enamel", Finish.Enamel },
            { "SL300 dark structural steel", Finish.Structure },
        };
        static readonly Dictionary<string, Finish> Wreck = new Dictionary<string, Finish>(StringComparer.Ordinal)
        {
            { "WreckMaterial-0", Finish.Concrete },
            { "WreckMaterial-2", Finish.Bearing },
            { "WreckMaterial-3", Finish.Enamel },
            { "WreckMaterial-5", Finish.Structure },
        };

        internal static bool Install(Harmony harmony)
        {
            var loader = AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load");
            if (loader == null) return false;
            harmony.Patch(loader, postfix: new HarmonyMethod(typeof(StrategicNativeSurfaces), nameof(ApplyToDefinitions))
            { priority = Priority.Last });
            return true;
        }

        static void ApplyToDefinitions()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Encyclopedia.Lookup == null) return;
            var builder = new TileBuilder();
            var wreckage = AccessTools.Field(typeof(Building), "wreckage");
            foreach (var key in new[] { StrategicLaserController.DefinitionKey, StrategicLaserController.OverpoweredKey })
            {
                if (!Encyclopedia.Lookup.TryGetValue(key, out var definition) || !definition.unitPrefab) continue;
                var prefab = definition.unitPrefab;
                builder.Apply(prefab, Intact, false);
                var building = prefab.GetComponent<Building>();
                var destroyed = building && wreckage != null ? wreckage.GetValue(building) as GameObject : null;
                if (destroyed) builder.Apply(destroyed, Wreck, true);
            }
            if (builder.Bound > 0)
                StrategicLaserPlugin.Log?.LogInfo($"SL300 native factory finish bound {builder.Bound} materials from the installed trim atlas.");
        }

        sealed class TileBuilder
        {
            readonly Dictionary<Finish, Texture2D> albedo = new Dictionary<Finish, Texture2D>();
            Texture2D concreteNormal, steelNormal, concreteMetal;
            public int Bound { get; private set; }

            public void Apply(GameObject prefab, Dictionary<string, Finish> finishes, bool wreck)
            {
                foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material || !finishes.TryGetValue(material.name, out var finish)) continue;
                    var source = material.GetTexture(BaseMap) as Texture2D;
                    // Original standalone Laser releases still supply their own complete tile.
                    if (!source || source.name != TrimColor) continue;
                    bool concrete = finish == Finish.Concrete;
                    if (!albedo.TryGetValue(finish, out var color))
                    {
                        color = Crop(source, concrete, true, finish.ToString(), pixels =>
                        {
                            if (!concrete) SteelColor(pixels, finish);
                        });
                        albedo.Add(finish, color);
                    }
                    if (!wreck)
                    {
                        var normal = RequireTexture(material, NormalMap, TrimNormal);
                        if (concrete)
                        {
                            if (!concreteNormal) concreteNormal = Crop(normal, true, false, "concrete normal", NormalizeNormals);
                            var metal = RequireTexture(material, MetalMap, TrimMetal);
                            if (!concreteMetal) concreteMetal = Crop(metal, true, false, "concrete metal smoothness", null);
                            material.SetTexture(NormalMap, concreteNormal);
                            material.SetTexture(MetalMap, concreteMetal);
                        }
                        else
                        {
                            if (!steelNormal) steelNormal = Crop(normal, false, false, "steel normal", NormalizeNormals);
                            material.SetTexture(NormalMap, steelNormal);
                        }
                    }
                    material.SetTexture(BaseMap, color);
                    material.SetTexture("_MainTex", color);
                    Bound++;
                }
            }
        }

        static Texture2D RequireTexture(Material material, string slot, string expected)
        {
            var value = material.GetTexture(slot) as Texture2D;
            if (!value || value.name != expected)
                throw new InvalidOperationException($"SL300 native atlas patch missing {expected} for {material.name} {slot}");
            return value;
        }

        static Texture2D Crop(Texture2D source, bool concrete, bool srgb, string finish, Action<Color32[]> paint)
        {
            if (source.width != AtlasSize || source.height != AtlasSize)
                throw new InvalidOperationException($"SL300 native atlas layout changed: {source.name}");
            // Unity UVs start at the bottom of the atlas. Approved trim bands in
            // source pixels start at the top: concrete 420..730, steel 1710..2048.
            float span = concrete ? 310f / AtlasSize : 338f / AtlasSize;
            float bottom = concrete ? 1318f / AtlasSize : 0f;
            var target = RenderTexture.GetTemporary(AtlasSize, TileHeight, 0, RenderTextureFormat.ARGB32,
                srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            var previous = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            var tile = new Texture2D(AtlasSize, TileHeight, TextureFormat.RGBA32, true, !srgb)
            { name = "SL300 native trim | " + finish, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            try
            {
                GL.sRGBWrite = srgb && QualitySettings.activeColorSpace == ColorSpace.Linear;
                Graphics.Blit(source, target, new Vector2(1, span), new Vector2(0, bottom));
                RenderTexture.active = target;
                tile.ReadPixels(new Rect(0, 0, AtlasSize, TileHeight), 0, 0, false);
                var pixels = tile.GetPixels32();
                SoftenEdges(pixels, AtlasSize, TileHeight);
                paint?.Invoke(pixels);
                tile.SetPixels32(pixels);
                tile.Apply(true, true);
                return tile;
            }
            catch
            {
                Object.Destroy(tile);
                throw;
            }
            finally
            {
                GL.sRGBWrite = previousSrgb;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        static void SoftenEdges(Color32[] pixels, int width, int height)
        {
            int columns = Mathf.Max(2, (int)(width * .06f));
            for (int y = 0; y < height; y++)
            for (int x = 0; x < columns; x++)
                BlendPair(pixels, y * width + x, y * width + width - 1 - x, .5f * (1 - x / (float)columns));

            int rows = Mathf.Max(2, (int)(height * .06f));
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < width; x++)
                BlendPair(pixels, y * width + x, (height - 1 - y) * width + x, .5f * (1 - y / (float)rows));
        }

        static void BlendPair(Color32[] pixels, int first, int second, float weight)
        {
            var a = pixels[first];
            var b = pixels[second];
            pixels[first] = Color32.Lerp(a, b, weight);
            pixels[second] = Color32.Lerp(b, a, weight);
        }

        static void NormalizeNormals(Color32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                var pixel = pixels[i];
                var xy = new Vector2(pixel.a / 127.5f - 1, pixel.g / 127.5f - 1);
                xy = Vector2.ClampMagnitude(xy, 1);
                pixels[i] = new Color32(255, (byte)Mathf.RoundToInt((xy.y + 1) * 127.5f), 255,
                    (byte)Mathf.RoundToInt((xy.x + 1) * 127.5f));
            }
        }

        static void SteelColor(Color32[] pixels, Finish finish)
        {
            var tone = finish == Finish.Bearing ? new Color(.34f, .37f, .39f) :
                finish == Finish.Enamel ? new Color(.45f, .49f, .52f) : new Color(.27f, .31f, .34f);
            for (int i = 0; i < pixels.Length; i++)
            {
                Color sample = pixels[i];
                float luma = (sample.r + sample.g + sample.b) / 3f;
                var tinted = tone * (1 + (luma - .6f) * .16f);
                tinted.a = 1;
                pixels[i] = tinted;
            }
        }
    }
}
