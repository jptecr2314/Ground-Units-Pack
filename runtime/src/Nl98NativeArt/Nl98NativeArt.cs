using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;

namespace JpT.Mods.NuclearOption.Assets
{
    [BepInPlugin(Id, "Ground Units Pack native NL-98 visuals", "0.1.0")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class Nl98NativeArt : BaseUnityPlugin
    {
        public const string Id = "br.jpt.mods.nuclearoption.groundunits.nativemissile";
        const string Prefix = "JP_GROUND_UNITS_NL98_MESH_";
        static Nl98NativeArt instance;
        readonly Dictionary<string, Mesh> generated = new Dictionary<string, Mesh>();
        Harmony harmony;

        [Serializable]
        sealed class Recipe
        {
            public string donor;
            public int sourceVertexCount;
            public uint sourceStamp;
            public Part[] parts;
        }

        [Serializable]
        sealed class Part
        {
            public string marker;
            public string name;
            public float[] origin;
            public float[] scale;
            public int[] references;
        }

        void Awake()
        {
            instance = this;
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(Nl98NativeArt), nameof(Bind)) { priority = Priority.First });
        }

        static void Bind(Encyclopedia __0)
        {
            // Dedicated servers retain the original prefabs and articulation.
            // Only clients build the render geometry from the local game.
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            var filters = Resources.FindObjectsOfTypeAll<MeshFilter>()
                .Where(filter => filter.sharedMesh && filter.sharedMesh.vertexCount == 0 &&
                      filter.sharedMesh.name.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();
            if (filters.Length == 0) return;
            if (instance.generated.Count == 0) instance.Build(__0);
            foreach (var filter in filters)
                if (!instance.generated.ContainsKey(filter.sharedMesh.name))
                    throw new InvalidDataException($"Unknown NL-98 art binding {filter.sharedMesh.name}");
            foreach (var filter in filters)
                filter.sharedMesh = instance.generated[filter.sharedMesh.name];
            instance.Logger.LogInfo($"NL98_NATIVE_ART_BOUND meshes={instance.generated.Count} renderers={filters.Length}");
        }

        void Build(Encyclopedia catalog)
        {
            Recipe recipe;
            using (var stream = typeof(Nl98NativeArt).Assembly.GetManifestResourceStream("Nl98NativeRecipe.json"))
            using (var reader = new StreamReader(stream ?? throw new InvalidDataException("Missing NL-98 native art recipe")))
                recipe = JsonConvert.DeserializeObject<Recipe>(reader.ReadToEnd());
            if (recipe?.parts == null || recipe.parts.Length != 5 || recipe.parts.Any(part => part == null ||
                string.IsNullOrEmpty(part.marker) || part.origin?.Length != 3 || part.scale?.Length != 3 ||
                part.references == null || part.references.Length == 0 || part.references.Length % 3 != 0))
                throw new InvalidDataException("Incomplete native NL-98 art recipe");

            var stock = catalog.missiles.Single(definition => definition && definition.jsonKey == "ARH1");
            var donor = stock.unitPrefab.GetComponentsInChildren<MeshFilter>(true)
                .Select(filter => filter.sharedMesh).Single(mesh => mesh && mesh.name == recipe.donor);
            var copy = NativeMeshCopy.Read(donor);
            try
            {
                var vertices = copy.vertices;
                var normals = copy.normals;
                var uv = copy.uv;
                uint hash = 2166136261u;
                foreach (int index in copy.triangles)
                    hash = unchecked((hash ^ (uint)index) * 16777619u);
                if (hash != recipe.sourceStamp || vertices.Length != recipe.sourceVertexCount ||
                    normals.Length != vertices.Length || uv.Length != vertices.Length)
                    throw new InvalidDataException("The installed NL-98 geometry does not match the migrated native layout");

                var low = vertices[0];
                var high = vertices[0];
                foreach (var point in vertices)
                {
                    low = Vector3.Min(low, point);
                    high = Vector3.Max(high, point);
                }
                var center = (low + high) * .5f;
                foreach (var part in recipe.parts)
                    generated.Add(part.marker, MakePart(part, vertices, normals, uv, center));
            }
            catch
            {
                foreach (var mesh in generated.Values) Destroy(mesh);
                generated.Clear();
                throw;
            }
            finally { Destroy(copy); }
        }

        static Mesh MakePart(Part part, Vector3[] positions, Vector3[] normals, Vector2[] uv, Vector3 center)
        {
            var localOrigin = new Vector3(part.origin[0], part.origin[1], part.origin[2]);
            var inverseScale = new Vector3(1 / part.scale[0], 1 / part.scale[1], 1 / part.scale[2]);
            var vertices = new Vector3[part.references.Length];
            var directions = new Vector3[vertices.Length];
            var texcoords = new Vector2[vertices.Length];
            var triangles = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                int source = part.references[i];
                vertices[i] = Vector3.Scale(positions[source] - center - localOrigin, inverseScale);
                directions[i] = normals[source];
                texcoords[i] = uv[source];
                triangles[i] = i;
            }
            var result = new Mesh { name = $"{part.name} (native)", vertices = vertices, normals = directions, uv = texcoords,
                                    triangles = triangles };
            result.RecalculateTangents();
            return result;
        }

        void OnDestroy()
        {
            harmony?.UnpatchSelf();
            foreach (var mesh in generated.Values) Destroy(mesh);
            if (instance == this) instance = null;
        }
    }
}
