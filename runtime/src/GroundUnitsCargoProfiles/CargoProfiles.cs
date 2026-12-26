using System;
using System.Collections.Generic;
using BepInEx;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    [BepInPlugin(Id, "Jp.T Ground Units Pack Cargo Profiles", "1.1.1")]
    [BepInDependency("com.nikkorap.blueprinter")]
    [BepInDependency("br.jpt.mods.nuclearoption.type12retro", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed partial class CargoProfilesPlugin : BaseUnityPlugin
    {
        public const string Id = "jpt.groundunits.cargoprofiles";

    }

    public static class CargoProfiles
    {
        private const string ResourcePrefix = "GroundUnits.CargoProfiles.";
        private const string ResourceSuffix = ".png";
        private static readonly Dictionary<string, string> Resources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        internal static IEnumerable<string> VehicleIds => Resources.Keys;

        static CargoProfiles()
        {
            foreach (string resource in typeof(CargoProfiles).Assembly.GetManifestResourceNames())
            {
                if (!resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) ||
                    !resource.EndsWith(ResourceSuffix, StringComparison.Ordinal))
                    continue;

                string id = resource.Substring(ResourcePrefix.Length,
                    resource.Length - ResourcePrefix.Length - ResourceSuffix.Length);
                Resources.Add(id, resource);
            }
        }

        /// <summary>Returns the shared, read-only loadout sprite for an encyclopedia vehicle ID. Call on Unity's main thread.</summary>
        public static bool TryGetSprite(string vehicleId, out Sprite sprite)
        {
            sprite = null;
            if (string.IsNullOrEmpty(vehicleId) || !Resources.TryGetValue(vehicleId, out string resource))
                return false;

            if (Sprites.TryGetValue(vehicleId, out sprite) && sprite)
                return true;

            using (var stream = typeof(CargoProfiles).Assembly.GetManifestResourceStream(resource))
            using (var png = new System.IO.MemoryStream())
            {
                stream.CopyTo(png);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = resource,
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                if (!ImageConversion.LoadImage(texture, png.ToArray(), true))
                {
                    Object.Destroy(texture);
                    sprite = null;
                    return false;
                }

                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                sprite.name = resource;
                Sprites[vehicleId] = sprite;
                return true;
            }
        }

        internal static void ReleaseSprites()
        {
            foreach (Sprite sprite in Sprites.Values)
            {
                if (!sprite)
                    continue;
                Object.Destroy(sprite.texture);
                Object.Destroy(sprite);
            }
            Sprites.Clear();
        }
    }
}
