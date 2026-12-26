using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JpT.Mods.NuclearOption.Assets;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    public sealed partial class AnvilTwin57Plugin
    {
        sealed class AssemblyRecipe
        {
            public Dictionary<string, DonorLayout> donors;
            public Geometry[] anvil;
            public AeroGeometry aero;
        }

        sealed class DonorLayout
        {
            public int vertexCount;
            public uint topologyStamp;
        }

        sealed class DonorArt
        {
            public Vector3[] points, normals;
            public Vector2[] uv;
        }

        static AssemblyRecipe recipe;

        static AssemblyRecipe ArtRecipe => recipe ?? (recipe = ReadGeometry<AssemblyRecipe>("AnvilTwin57.recipe"));

        static Dictionary<string, DonorArt> ReadDonors(Turret stock)
        {
            var available = stock.GetComponentsInChildren<MeshFilter>(true)
                .Select(filter => filter.sharedMesh).Where(mesh => mesh).Distinct().ToArray();
            return ArtRecipe.donors.ToDictionary(row => row.Key,
                row => ReadDonor(available.Single(mesh => mesh.name == row.Key), row.Value));
        }

        static DonorArt ReadDonor(Mesh stock, DonorLayout expected)
        {
            var copy = NativeMeshCopy.Read(stock);
            try
            {
                uint stamp = 2166136261u;
                foreach (var index in copy.triangles)
                    stamp = unchecked((stamp ^ (uint)index) * 16777619u);
                if (copy.vertexCount != expected.vertexCount || stamp != expected.topologyStamp)
                    throw new InvalidDataException("Incompatible native Anvil mesh layout: " + stock.name);
                var points = copy.vertices;
                var normals = copy.normals;
                var uv = copy.uv;
                if (normals.Length != points.Length || uv.Length != points.Length)
                    throw new InvalidDataException("Missing native Anvil normals or UVs: " + stock.name);
                return new DonorArt { points = points, normals = normals, uv = uv };
            }
            finally { Object.Destroy(copy); }
        }

        static Geometry[] BuildNativeArt(Turret stock, Geometry[] parts)
        {
            var donors = ReadDonors(stock);
            return parts.Select(part => part.source == null ? part : BuildPart(part, donors[part.source])).ToArray();
        }

        static Geometry BuildPart(Geometry part, DonorArt donor)
        {
            var result = new Geometry
            {
                name = part.name, kind = part.kind, painted = part.painted, triangles = part.triangles,
                edit = part.edit, vertices = new float[part.verticesFrom.Length * 3],
                normals = new float[part.verticesFrom.Length * 3], uv = new float[part.verticesFrom.Length * 2]
            };
            var positions = donor.points.Select(p => EditPosition(p, part.edit)).ToArray();
            var directions = donor.normals.Select(normal => new Vector3(-normal.x, normal.y, normal.z)).ToArray();
            T Sample<T>(float[] row, T[] values, Func<T, float, T> weighted, Func<T, T, T> add)
            {
                T a = values[(int)row[0]];
                if (row.Length == 1) return a;
                if (row.Length != 5) throw new InvalidDataException("Unexpected Anvil interpolation");
                return add(weighted(a, 1f - row[3] - row[4]),
                    add(weighted(values[(int)row[1]], row[3]), weighted(values[(int)row[2]], row[4])));
            }
            for (int i = 0; i < part.verticesFrom.Length; i++)
            {
                var row = part.verticesFrom[i];
                var position = Sample(row, positions, (v, f) => v * f, (a, b) => a + b);
                var normal = Sample(row, directions, (v, f) => v * f, (a, b) => a + b).normalized;
                var uv = part.steelUV
                    ? new Vector2(.116f + position.x * .012f, .773f + position.y * .023f)
                    : Sample(row, donor.uv, (v, f) => v * f, (a, b) => a + b);
                result.vertices[i*3] = position.x;
                result.vertices[i*3+1] = position.y;
                result.vertices[i*3+2] = position.z;
                result.normals[i*3] = normal.x;
                result.normals[i*3+1] = normal.y;
                result.normals[i*3+2] = normal.z;
                result.uv[i*2] = uv.x;
                result.uv[i*2+1] = uv.y;
            }
            return result;
        }

        static float Widen(float x)
        {
            float distance = Mathf.Abs(x);
            float offset = .398f * Mathf.Min(distance / .432f, 1f) -
                .225f * Mathf.Clamp01((distance - .432f) / (1.463f - .432f));
            return x + Mathf.Sign(x) * offset;
        }

        static Vector3 EditPosition(Vector3 p, string edit)
        {
            p.x = -p.x;
            switch (edit)
            {
                case "mirror": break;
                case "widen": p.x = Widen(p.x); break;
                case "module": p.x -= .35f; break;
                case "sight": p.x += .397f; break;
                case "leftGun": p.x -= .402f; break;
                case "rightGun": p.x += .402f; break;
                case "center": p.x *= .446f / .352f; break;
                case "ring":
                    if (p.z >= .143f && p.y > -.44f)
                        p.y = -.458f + Mathf.Clamp01((.654f - p.z) / .510f) * .008f;
                    break;
                case "optics":
                    if (p.z > -.31f && p.z < .27f && p.y > .26f) p.x += .292f;
                    else if (p.z > .34f && p.z < .78f && p.x > .47f && p.y <= .23f) p.x += .337f;
                    else p.x = Widen(p.x);
                    break;
                default: throw new InvalidDataException("Unknown native Anvil art edit: " + edit);
            }
            return p;
        }
    }
}
