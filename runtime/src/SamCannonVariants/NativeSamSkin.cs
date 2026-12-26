using System;
using System.Collections.Generic;
using System.IO;
using JpT.Mods.NuclearOption.Assets;
using UnityEngine;
using UnityEngine.Rendering;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal static class NativeSamSkin
    {
        readonly struct Corner
        {
            public readonly Vector3 Point, Normal;
            public readonly Vector2 UV;

            public Corner(Vector3 point, Vector3 normal, Vector2 uv)
            {
                Point = point;
                Normal = normal;
                UV = uv;
            }

            public Corner Interpolate(Corner next, float t) =>
                new Corner(Vector3.LerpUnclamped(Point, next.Point, t),
                    Vector3.LerpUnclamped(Normal, next.Normal, t), Vector2.LerpUnclamped(UV, next.UV, t));
        }

        public static bool Apply(MeshFilter target, bool linebreaker, float[][] panelCut)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return false;
            var copy = NativeMeshCopy.Read(target.sharedMesh);
            try
            {
                if (copy.subMeshCount != 1 || copy.GetTopology(0) != MeshTopology.Triangles)
                    throw new InvalidDataException("Unexpected SAM native panel layout");
                var indices = copy.GetTriangles(0);
                var verts = copy.vertices;
                if (linebreaker)
                    RemoveDome(copy, indices, verts);
                else
                    CutPanel(copy, indices, verts, panelCut);
                copy.name = target.sharedMesh.name + " (local SAM adaptation)";
                target.sharedMesh = copy;
                return true;
            }
            catch
            {
                UnityEngine.Object.Destroy(copy);
                throw;
            }
        }

        static void RemoveDome(Mesh copy, int[] indices, Vector3[] verts)
        {
            bool Dome(Vector3 p) => Mathf.Abs(p.x) < .42f && p.z > -.70f && p.z < .14f && p.y > 1.25f;
            var kept = new List<int>(indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i+1], c = indices[i+2];
                bool dome = Dome(verts[a]);
                if (dome != Dome(verts[b]) || dome != Dome(verts[c]))
                    throw new InvalidDataException("Linebreaker dome is not an isolated mesh island");
                if (dome) continue;
                kept.Add(a);
                kept.Add(b);
                kept.Add(c);
            }
            if (kept.Count == 0 || kept.Count == indices.Length)
                throw new InvalidDataException("Linebreaker native dome not found");
            copy.SetTriangles(kept, 0, false);
        }

        static void CutPanel(Mesh copy, int[] indices, Vector3[] verts, float[][] planeRows)
        {
            if (planeRows == null || planeRows.Length != 10)
                throw new InvalidDataException("Missing the authored SAM opening");
            var planes = Array.ConvertAll(planeRows, row =>
                new Plane(new Vector3(row[0], row[1], row[2]), 0));
            for (int i = 0; i < planes.Length; i++)
            {
                var row = planeRows[i];
                planes[i].distance = -row[3] / new Vector3(row[0], row[1], row[2]).magnitude;
            }
            var normals = copy.normals;
            var uv = copy.uv;
            if (normals.Length != verts.Length || uv.Length != verts.Length)
                throw new InvalidDataException("Native SAM panel normals or UVs missing");
            Corner Vertex(int i) => new Corner(verts[i], normals[i], uv[i]);
            var positions = new List<Vector3>(verts);
            var directions = new List<Vector3>(normals);
            var texcoords = new List<Vector2>(uv);
            var faces = new List<int>(indices.Length);
            int edits = 0;
            for (int i = 0; i < indices.Length; i += 3)
            {
                int a = indices[i], b = indices[i+1], c = indices[i+2];
                var inside = new List<Corner> { Vertex(a), Vertex(b), Vertex(c) };
                var fragments = new List<List<Corner>>();
                foreach (var plane in planes)
                {
                    var next = new List<Corner>();
                    var exterior = new List<Corner>();
                    Split(inside, plane, next, exterior);
                    inside = next;
                    if (inside.Count < 3) break;
                    if (exterior.Count >= 3) fragments.Add(exterior);
                }
                if (inside.Count < 3)
                {
                    faces.Add(a);
                    faces.Add(b);
                    faces.Add(c);
                    continue;
                }
                edits++;
                foreach (var piece in fragments)
                {
                    int first = positions.Count;
                    foreach (var corner in piece)
                    {
                        positions.Add(corner.Point);
                        directions.Add(corner.Normal.normalized);
                        texcoords.Add(corner.UV);
                    }
                    for (int j = 1; j + 1 < piece.Count; j++)
                    {
                        if (Vector3.Cross(piece[j].Point - piece[0].Point,
                            piece[j+1].Point - piece[0].Point).sqrMagnitude < 1e-14f) continue;
                        faces.Add(first);
                        faces.Add(first + j);
                        faces.Add(first + j + 1);
                    }
                }
            }
            if (edits == 0 || edits > 30)
                throw new InvalidDataException("Unexpected number of native AFV8 SAM panel edits: " + edits);
            copy.Clear();
            copy.SetVertices(positions);
            copy.SetNormals(directions);
            copy.SetUVs(0, texcoords);
            copy.SetTriangles(faces, 0);
            copy.RecalculateTangents();
        }

        static void Split(List<Corner> corners, Plane plane, List<Corner> inside, List<Corner> exterior)
        {
            var start = corners[corners.Count - 1];
            float from = plane.GetDistanceToPoint(start.Point);
            foreach (var end in corners)
            {
                float to = plane.GetDistanceToPoint(end.Point);
                if ((from <= 0) != (to <= 0))
                {
                    var edge = start.Interpolate(end, from / (from - to));
                    inside.Add(edge);
                    exterior.Add(edge);
                }
                (to <= 0 ? inside : exterior).Add(end);
                start = end;
                from = to;
            }
        }
    }
}
