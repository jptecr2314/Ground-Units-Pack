using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JpT.Mods.NuclearOption.Assets;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace JpT.Mods.NuclearOption.Lcv45
{
    public sealed partial class Lcv45Plugin
    {
        sealed class Layout { public Variant[] variants; }
        sealed class Variant { public string key; public Piece[] nodes; }
        sealed class Piece
        {
            public string name, parent, source;
            public int nativeVertices, nativeTriangles;
            public float[] position, rotation, scale, vertices, normals, uv;
            public int[] triangles;
        }

        static Layout layout;

        static Layout LoadLayout()
        {
            using var stream = typeof(Lcv45Plugin).Assembly.GetManifestResourceStream("Lcv45.layout");
            if (stream == null) throw new InvalidDataException("LCV45 mounting layout is missing");
            using var reader = new StreamReader(stream);
            return JsonConvert.DeserializeObject<Layout>(reader.ReadToEnd());
        }

        static Vector3 V(float[] row, int i = 0) => new Vector3(row[i], row[i + 1], row[i + 2]);

        static Lcv45Art NativeArt(GameObject vehicle, Turret turret, bool mmr)
        {
            var kind = mmr ? "mmr" : "anvil";
            var variant = (layout ?? (layout = LoadLayout())).variants.Single(item => item.key == kind);
            var root = new GameObject("LCV45 painted art");
            root.transform.SetParent(vehicle.transform, false);
            var art = root.AddComponent<Lcv45Art>();
            var nodes = variant.nodes.Where(part => part.name != "hull")
                .ToDictionary(part => part.name, part => new GameObject(part.name).transform);
            var sourceRoot = mmr ? ((ShipDefinition)Encyclopedia.Lookup["FleetCarrier1"]).unitPrefab : turret.gameObject;
            var stock = sourceRoot.GetComponentsInChildren<MeshFilter>(true);
            var hullRenderer = vehicle.GetComponent<MeshRenderer>();
            var hullMesh = vehicle.GetComponent<MeshFilter>();
            var paint = new Lcv45Paint(mmr);
            bool visible = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            foreach (var part in variant.nodes.Where(part => part.name != "hull"))
            {
                var node = nodes[part.name];
                node.SetParent(string.IsNullOrEmpty(part.parent) ? root.transform : nodes[part.parent], false);
                node.localPosition = V(part.position);
                node.localRotation = new Quaternion(part.rotation[0], part.rotation[1], part.rotation[2], part.rotation[3]);
                node.localScale = V(part.scale);
            }
            foreach (var part in variant.nodes)
            {
                if (part.name == "hull")
                {
                    Mesh cut = visible ? EditNative(hullMesh.sharedMesh, part) : hullMesh.sharedMesh;
                    hullMesh.sharedMesh = art.hull = cut;
                    if (visible) paint.Add(hullRenderer, cut, vehicle.transform, true);
                    continue;
                }
                var node = nodes[part.name];
                if (part.source != null)
                {
                    var donor = stock.First(filter => filter.sharedMesh && filter.sharedMesh.name == part.source);
                    var mesh = EditNative(donor.sharedMesh, part, visible);
                    node.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var renderer = node.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = donor.GetComponent<MeshRenderer>().sharedMaterials;
                    if (visible) paint.Add(renderer, mesh, vehicle.transform, false);
                }
                else if (part.vertices != null)
                {
                    node.gameObject.AddComponent<MeshFilter>().sharedMesh = Roof(part);
                    var renderer = node.gameObject.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                        { name = "LCV45 roof collar", color = new Color(.028f, .033f, .033f) };
                }
            }
            if (visible) paint.Apply();
            art.material = hullRenderer.sharedMaterial;
            art.yaw = nodes["yaw"];
            art.pedestal = nodes[mmr ? "pedestal" : "tower"];
            if (mmr) art.pods = nodes["pods"];
            else { art.gun = nodes["gun"]; art.barrel = nodes["barrel"]; }
            return art;
        }

        static Mesh Roof(Piece part)
        {
            var roof = new Mesh { name = "LCV45 roof collar" };
            roof.vertices = Enumerable.Range(0, part.vertices.Length / 3).Select(i => V(part.vertices, i * 3)).ToArray();
            roof.normals = Enumerable.Range(0, part.normals.Length / 3).Select(i => V(part.normals, i * 3)).ToArray();
            roof.uv = Enumerable.Range(0, part.uv.Length / 2).Select(i => new Vector2(part.uv[i * 2], part.uv[i * 2 + 1])).ToArray();
            roof.triangles = part.triangles;
            return roof;
        }

        static Mesh EditNative(Mesh donor, Piece part, bool visible = true)
        {
            // Server meshes retain their names and bounds but can have zero vertices.
            if (!visible) return donor;
            if (donor.vertexCount != part.nativeVertices)
                throw new InvalidDataException("Incompatible native LCV45 mesh: " + donor.name);
            if (part.name != "hull" && part.name != "pedestal") return donor;
            var mesh = NativeMeshCopy.Read(donor);
            mesh.name = donor.name + " | LCV45 variant";
            var positions = mesh.vertices;
            if (part.name == "hull") CutRoofMount(mesh, positions);
            else
            {
                var normals = mesh.normals;
                var tangents = mesh.tangents;
                float bottom = positions.Min(point => point.y);
                for (int n = 0; n < positions.Length; n++)
                {
                    if (positions[n].y < .48f)
                    {
                        positions[n].y = bottom + (positions[n].y - bottom) * .47f;
                        normals[n].y /= .47f;
                        normals[n].Normalize();
                        if (tangents.Length > n)
                        {
                            var t = new Vector3(tangents[n].x, .47f * tangents[n].y, tangents[n].z).normalized;
                            tangents[n] = new Vector4(t.x, t.y, t.z, tangents[n].w);
                        }
                    }
                    else positions[n].y -= (.48f - bottom) * .53f;
                }
                mesh.vertices = positions;
                mesh.normals = normals;
                if (tangents.Length > 0) mesh.tangents = tangents;
                mesh.RecalculateBounds();
            }
            if (mesh.triangles.Length != part.nativeTriangles * 3)
            {
                Object.Destroy(mesh);
                throw new InvalidDataException("Unexpected LCV45 triangle count for " + part.name);
            }
            return mesh;
        }

        static void CutRoofMount(Mesh mesh, Vector3[] positions)
        {
            var triangles = mesh.triangles;
            Vector3Int Weld(Vector3 p) => Vector3Int.RoundToInt(p * 100000f);
            var keys = positions.Select(Weld).ToArray();
            var highest = Weld(positions.OrderByDescending(p => p.y).First());
            var island = new HashSet<Vector3Int> { highest };
            int count;
            do
            {
                count = island.Count;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    var a = keys[triangles[t]];
                    var b = keys[triangles[t + 1]];
                    var c = keys[triangles[t + 2]];
                    if (!island.Contains(a) && !island.Contains(b) && !island.Contains(c)) continue;
                    island.Add(a);
                    island.Add(b);
                    island.Add(c);
                }
            } while (count != island.Count);
            if (count != 24 || island.Any(p => Math.Abs(p.x) > 38232 || p.y < 103894 || p.z < -30663 || p.z > 45801))
                throw new InvalidDataException("Unexpected LCV45 roof mounting island");
            mesh.triangles = triangles.Where(index => !island.Contains(keys[index])).ToArray();
            // The original uncut vertex bounds remain a valid conservative bound.
        }
    }
}
