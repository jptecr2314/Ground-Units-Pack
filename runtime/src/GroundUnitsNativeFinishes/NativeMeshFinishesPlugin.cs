using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using HarmonyLib;
using JpT.Mods.NuclearOption.Assets;
using Newtonsoft.Json;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    [BepInPlugin(Id, "Ground Units native fittings", "0.1.0")]
    [BepInDependency("com.nikkorap.blueprinter")]
    public sealed class NativeMeshFinishesPlugin : BaseUnityPlugin
    {
        const string Id = "br.jpt.mods.nuclearoption.groundunits.meshfinishes";
        const string Recipe = "GroundUnits.meshfinishes";
        static NativeMeshFinishesPlugin instance;
        Harmony harmony;
        Dictionary<string, Fitting> fittings;

        sealed class Fitting
        {
            public string donor, edit;
            public int donorVertices;
            public uint stamp;
            public bool flat;
            public float[] offset, uv, bounds;
            public int[] indices;
            public float[] boreAngles;
            public int[] boreLevels;
            public float[] contour, interpolations, slopes;
            public int[][] submeshes;
            public string[] targets;
            public Mesh rebuilt;
        }

        void Awake()
        {
            instance = this;
            using (var stream = GetType().Assembly.GetManifestResourceStream(Recipe))
            using (var reader = new StreamReader(stream ?? throw new InvalidDataException(Recipe)))
                fittings = JsonConvert.DeserializeObject<Fitting[]>(reader.ReadToEnd()).SelectMany(fitting =>
                    fitting.targets.Select(name => new { name, fitting })).ToDictionary(row => row.name, row => row.fitting);
            harmony = new Harmony(Id);
            harmony.Patch(AccessTools.Method("Blueprinter.Ops.EncyclopediaLoader:Load"),
                postfix: new HarmonyMethod(typeof(NativeMeshFinishesPlugin), nameof(AfterLoad)) { priority = Priority.First });
        }

        void OnDestroy()
        {
            harmony?.UnpatchSelf();
            if (instance == this) instance = null;
        }

        static void AfterLoad(Encyclopedia __0)
        {
            if (!instance) return;
            var roots = new List<GameObject>();
            foreach (var mount in __0.weaponMounts)
                if (mount && (mount.jsonKey == "jp_afv8_gmc_mount" || mount.jsonKey == "jp_afv8_dual30_mount"))
                    roots.Add(mount.prefab);
            var spg = __0.vehicles.FirstOrDefault(vehicle => vehicle && vehicle.jsonKey == "JP_AFV8_SPG127");
            if (spg && spg.unitPrefab)
            {
                roots.Add(spg.unitPrefab);
                var owner = spg.unitPrefab.GetComponent<GroundVehicle>();
                if (owner)
                    roots.Add(AccessTools.Field(typeof(GroundVehicle), "wreckage").GetValue(owner) as GameObject);
            }
            int bound = 0;
            foreach (var root in roots.Where(prefab => prefab))
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!instance.fittings.TryGetValue(filter.name, out var fitting)) continue;
                var mesh = filter.sharedMesh;
                if (!mesh || mesh == fitting.rebuilt || mesh.name != fitting.donor) continue;
                if (!fitting.rebuilt) fitting.rebuilt = Rebuild(mesh, fitting);
                filter.sharedMesh = fitting.rebuilt;
                bound++;
            }
            if (bound != 0) instance.Logger.LogInfo($"Ground Units native mesh finishes resolved {bound} fitting references.");
        }

        static Mesh Rebuild(Mesh stock, Fitting recipe)
        {
            var offset = new Vector3(recipe.offset[0], recipe.offset[1], recipe.offset[2]);
            var name = recipe.donor + " | Ground Units authored finish";
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null && !stock.isReadable)
            {
                var bounds = stock.bounds;
                bounds.center += offset;
                if (recipe.bounds?.Length == 6)
                    bounds.SetMinMax(new Vector3(recipe.bounds[0], recipe.bounds[1], recipe.bounds[2]),
                        new Vector3(recipe.bounds[3], recipe.bounds[4], recipe.bounds[5]));
                return BoundsProxy(bounds, name);
            }

            var source = NativeMeshCopy.Read(stock);
            try
            {
                uint stamp = 2166136261u;
                foreach (var i in source.triangles) stamp = unchecked((stamp ^ (uint)i) * 16777619u);
                if (source.vertexCount != recipe.donorVertices || stamp != recipe.stamp)
                    throw new InvalidDataException("Unexpected native mesh layout: " + stock.name);
                var positions = source.vertices;
                var normals = source.normals;
                if (recipe.edit == "short-barrel")
                {
                    const float rear = 2.63571310f, tip = 4.83110332f;
                    float shaft = tip - rear - .4f;
                    for (int i = 0; i < positions.Length; i++)
                    {
                        float z = positions[i].z;
                        if (z > rear + .1f && z < tip - .1f)
                        {
                            normals[i].z /= .7f;
                            normals[i].Normalize();
                        }
                        float at = z - rear;
                        positions[i].z = .172f + .7f * Mathf.Min(at, shaft) + Mathf.Max(at - shaft, 0);
                    }
                }
                Vector3[] vertices;
                if (recipe.edit == "dual30-breech")
                    vertices = NativeBreechFit.Positions(positions, offset, recipe.indices, recipe.contour, recipe.interpolations);
                else if (recipe.edit == "spg-bore")
                    vertices = SpgBoreVertices(positions, offset, recipe);
                else
                    vertices = recipe.indices.Select(i => positions[i] + offset).ToArray();
                var result = new Mesh
                {
                    name = name,
                    vertices = vertices,
                    uv = Enumerable.Range(0, recipe.indices.Length).Select(i => new Vector2(recipe.uv[2 * i], recipe.uv[2 * i + 1])).ToArray(),
                    subMeshCount = recipe.submeshes.Length,
                };
                for (int i = 0; i < recipe.submeshes.Length; i++) result.SetTriangles(recipe.submeshes[i], i);
                if (recipe.edit == "dual30-breech")
                    result.normals = NativeBreechFit.Normals(vertices, recipe.submeshes, recipe.slopes);
                else if (recipe.flat) result.RecalculateNormals();
                else result.normals = recipe.indices.Select(i => normals[i]).ToArray();
                result.RecalculateBounds();
                result.RecalculateTangents();
                return result;
            }
            finally { Object.Destroy(source); }
        }

        static Vector3[] SpgBoreVertices(Vector3[] stock, Vector3 offset, Fitting recipe)
        {
            const double halfStep = Math.PI / 48, radius = .116;
            const float rear = 1.675f;
            int generated = recipe.indices.Count(index => index < 0);
            if (recipe.boreAngles?.Length != generated || recipe.boreLevels?.Length != generated)
                throw new InvalidDataException("Invalid SPG barrel bore recipe.");
            float front = recipe.indices.Where(index => index >= 0).Max(index => stock[index].z + offset.z);
            var result = new Vector3[recipe.indices.Length];
            int boreIndex = 0;
            for (int i = 0; i < result.Length; i++)
            {
                int index = recipe.indices[i];
                if (index >= 0)
                {
                    result[i] = stock[index] + offset;
                    continue;
                }
                double angle = recipe.boreAngles[boreIndex];
                double step = 2 * halfStep;
                double sector = angle - step * Math.Floor(angle / step) - halfStep;
                double radial = radius * Math.Cos(halfStep) / Math.Cos(sector);
                result[i] = new Vector3((float)(radial * Math.Cos(angle)), (float)(radial * Math.Sin(angle)),
                    recipe.boreLevels[boreIndex] == 1 ? front : rear);
                boreIndex++;
            }
            return result;
        }

        static Mesh BoundsProxy(Bounds bounds, string name)
        {
            // These fittings use independent authored colliders. Headless
            // assembly code needs CPU-readable points only for its box fitting.
            var points = new Vector3[8];
            for (int i = 0; i < points.Length; i++)
                points[i] = bounds.center + Vector3.Scale(bounds.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            return new Mesh { name = name, vertices = points, bounds = bounds };
        }
    }
}
