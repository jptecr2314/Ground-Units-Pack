using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace JpT.Mods.NuclearOption.Assets
{
    internal static class NativeAfv8Deck
    {
        const float Cabin = .446f;
        const float Rear = -3.61f;
        const float ShelfEnd = -1.037f;
        const float ShelfTop = .371f;
        const float RailBase = -.081f;
        const float Shoulder = 1.50f;
        const float RailInner = .97f;
        const float WellHalfWidth = .788f;
        static float Floor(float z) => -.529f + .0075f * z;

        // AFV8_b uses a 1024-pixel atlas. The coordinates below name the worn
        // stock panels in image space, measured from the top left.
        static Vector2 AtlasPixel(float x, float y) => new Vector2(x / 1024f, 1f - y / 1024f);

        readonly struct Vertex
        {
            public readonly Vector3 Position, Normal;
            public readonly Vector2 UV;
            public Vertex(Vector3 position, Vector3 normal, Vector2 uv)
            { Position = position; Normal = normal; UV = uv; }

            public static Vertex Lerp(Vertex a, Vertex b, float t) => new Vertex(
                Vector3.LerpUnclamped(a.Position, b.Position, t),
                Vector3.LerpUnclamped(a.Normal, b.Normal, t).normalized,
                Vector2.LerpUnclamped(a.UV, b.UV, t));
        }

        sealed class Surface
        {
            readonly List<Vector3> positions = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> indices = new List<int>();
            readonly Dictionary<Vertex, int> shared = new Dictionary<Vertex, int>();

            int Index(Vertex v)
            {
                if (shared.TryGetValue(v, out int index)) return index;
                index = positions.Count;
                shared.Add(v, index);
                positions.Add(v.Position);
                normals.Add(v.Normal);
                uv.Add(v.UV);
                return index;
            }

            public void Add(IReadOnlyList<Vertex> points)
            {
                for (int i = 1; i + 1 < points.Count; i++)
                {
                    var a = points[0]; var b = points[i]; var c = points[i + 1];
                    if (Vector3.Cross(b.Position - a.Position, c.Position - a.Position).sqrMagnitude < 1e-13f) continue;
                    indices.Add(Index(a)); indices.Add(Index(b)); indices.Add(Index(c));
                }
            }

            public void Face(Vector3 outward, params Vector3[] points) => Face(outward, null, points);

            public void Face(Vector3 outward, Func<Vector3, Vector2> map, params Vector3[] points)
            {
                var normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]).normalized;
                if (Vector3.Dot(outward, normal) < 0) { Array.Reverse(points); normal = -normal; }
                bool top = Mathf.Abs(normal.y) > .43f;
                float x = points.Min(p => p.x), y = points.Min(p => p.y), z = points.Min(p => p.z);
                Add(points.Select(p => new Vertex(p, normal, map != null ? map(p) : top
                    ? new Vector2(.207f + (p.x + 1.54f) * .029f, .039f + (p.z - Rear) * .012f)
                    : new Vector2(.213f + ((Mathf.Abs(normal.x) > .5f ? p.z - z : p.x - x) * .023f), .062f + (p.y - y) * .034f)))
                    .ToArray());
            }

            public Mesh Build()
            {
                var mesh = new Mesh { name = "AFV8 native open-deck chassis" };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // Every piece of the stock shell is sampled from the installed mesh. The rear
        // panels below are formed from independent dimensions around the existing mounts.
        public static Mesh Create(Mesh donor)
        {
            if (donor.vertexCount != 2356 || donor.subMeshCount != 1 || donor.GetIndexCount(0) != 4695)
                throw new InvalidOperationException("Unsupported native AFV8 chassis layout: " + donor.name);
            var mesh = NativeMeshCopy.Read(donor);
            try
            {
                var p = mesh.vertices;
                var normals = mesh.normals;
                var uv = mesh.uv;
                var faces = mesh.triangles;
                var vertices = Enumerable.Range(0, p.Length).Select(i => new Vertex(p[i], normals[i], uv[i])).ToArray();
                var surface = new Surface();
                for (int i = 0; i < faces.Length; i += 3)
                {
                    var face = new List<Vertex> { vertices[faces[i]], vertices[faces[i + 1]], vertices[faces[i + 2]] };
                    surface.Add(Clip(face, position => position.z - Cabin));
                    var aft = Clip(Clip(face, position => Cabin - position.z), position => position.z - Rear);
                    if (aft.Count < 3) continue;
                    var well = Clip(Clip(Clip(aft, position => ShelfEnd - position.z), position => position.x + WellHalfWidth),
                        position => WellHalfWidth - position.x);
                    surface.Add(Clip(well, position => Floor(position.z) - .012f - position.y));
                    var shelf = Clip(aft, position => position.z - ShelfEnd);
                    surface.Add(Clip(shelf, position => RailBase - position.y));
                    var outer = Clip(aft, position => ShelfEnd - position.z);
                    foreach (int side in new[]{-1, 1})
                        surface.Add(Clip(Clip(outer, position => side * position.x - WellHalfWidth), position => RailBase - position.y));
                }
                AddCabinBack(surface, p, faces);
                MakeDeck(surface);
                return surface.Build();
            }
            finally { UnityEngine.Object.Destroy(mesh); }
        }

        static List<Vertex> Clip(IReadOnlyList<Vertex> points, Func<Vector3, float> distance)
        {
            var result = new List<Vertex>(points.Count + 1);
            if (points.Count == 0) return result;
            var previous = points[points.Count - 1];
            float from = distance(previous.Position);
            foreach (var next in points)
            {
                float to = distance(next.Position);
                if ((from >= 0) != (to >= 0)) result.Add(Vertex.Lerp(previous, next, from / (from - to)));
                if (to >= 0) result.Add(next);
                previous = next; from = to;
            }
            return result;
        }

        static void AddCabinBack(Surface skin, Vector3[] points, int[] triangles)
        {
            // Fit the new bulkhead to the stock cross section, including the roof slopes.
            var edges = new List<(Vector2 a, Vector2 b)>();
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var hits = new List<Vector2>(2);
                for (int side = 0; side < 3; side++)
                {
                    var a = points[triangles[i + side]];
                    var b = points[triangles[i + (side + 1) % 3]];
                    if ((a.z < Cabin) == (b.z < Cabin)) continue;
                    var p = Vector3.Lerp(a, b, (Cabin - a.z) / (b.z - a.z));
                    hits.Add(new Vector2(p.x, p.y));
                }
                if (hits.Count == 2) edges.Add((hits[0], hits[1]));
            }
            // Use only the outer cut of the stock cab. Edges from internal panels below
            // the shelf must not create extra strips along the silhouette.
            var cut = edges.SelectMany(e => new[]{e.a, e.b}).ToArray();
            float roofY = cut.Max(v => v.y);
            Vector3 At(Vector2 v) => new Vector3(v.x, v.y, Cabin);
            (Vector3 roof, Vector3 ledge) Profile(int side)
            {
                var roof = cut.Where(v => Mathf.Abs(v.y - roofY) < .0001f)
                    .OrderByDescending(v => side * v.x).First();
                var shoulder = cut.Where(v => Mathf.Abs(v.x - side * Shoulder) < .00005f)
                    .OrderByDescending(v => v.y).First();
                var ledge = Vector2.Lerp(shoulder, roof, Mathf.InverseLerp(shoulder.y, roof.y, ShelfTop));
                // A small forward-facing triangle closes each exposed shelf corner.
                skin.Face(Vector3.forward, At(shoulder), new Vector3(side * Shoulder, ShelfTop, Cabin), At(ledge));
                return (At(roof), At(ledge));
            }
            var left = Profile(-1);
            var right = Profile(1);
            skin.Face(Vector3.back, left.ledge, left.roof, right.roof, right.ledge);
        }

        static void MakeDeck(Surface skin)
        {
            Vector2 ShelfPaint(Vector3 p) => AtlasPixel(
                Mathf.Lerp(3f, 174f, Mathf.InverseLerp(-1.499f, 1.499f, p.x)),
                Mathf.Lerp(185f, 106f, Mathf.InverseLerp(ShelfEnd, Cabin + .007f, p.z)));
            Vector2 FloorPaint(Vector3 p) => AtlasPixel(
                Mathf.Lerp(7f, 175f, Mathf.InverseLerp(-WellHalfWidth, WellHalfWidth, p.x)),
                Mathf.Lerp(1016f, 753f, Mathf.InverseLerp(Rear, ShelfEnd, p.z)));
            Quad(skin, Vector3.up, -Shoulder, Shoulder, ShelfTop, ShelfEnd, Cabin, ShelfPaint);
            skin.Face(Vector3.up, FloorPaint, new Vector3(-WellHalfWidth, Floor(Rear), Rear), new Vector3(WellHalfWidth, Floor(Rear), Rear),
                new Vector3(WellHalfWidth, Floor(ShelfEnd), ShelfEnd), new Vector3(-WellHalfWidth, Floor(ShelfEnd), ShelfEnd));
            // The ledge spans both rails. Only the section below the rails tapers into the well.
            Vector3 End(float x, float y) => new Vector3(x, y, ShelfEnd);
            Vector2 EndPaint(Vector3 p) => AtlasPixel(
                Mathf.Lerp(338f, 507f, Mathf.InverseLerp(-Shoulder, Shoulder, p.x)),
                Mathf.Lerp(1009f, 958f, Mathf.InverseLerp(Floor(ShelfEnd), ShelfTop, p.y)));
            skin.Face(Vector3.back, EndPaint,
                End(-Shoulder, ShelfTop), End(-Shoulder, RailBase), End(-RailInner, RailBase),
                End(RailInner, RailBase), End(Shoulder, RailBase), End(Shoulder, ShelfTop));
            skin.Face(Vector3.back, EndPaint, End(-RailInner, RailBase), End(-WellHalfWidth, Floor(ShelfEnd)),
                End(WellHalfWidth, Floor(ShelfEnd)), End(RailInner, RailBase));
            skin.Face(Vector3.back, new Vector3(-WellHalfWidth, Floor(Rear) - .02f, Rear), new Vector3(WellHalfWidth, Floor(Rear) - .02f, Rear),
                new Vector3(WellHalfWidth, Floor(Rear), Rear), new Vector3(-WellHalfWidth, Floor(Rear), Rear));
            foreach (int side in new[]{-1, 1})
            {
                float x = side * Shoulder;
                skin.Face(Vector3.right * side, new Vector3(x, RailBase, ShelfEnd), new Vector3(x, ShelfTop, ShelfEnd),
                    new Vector3(x, ShelfTop, Cabin), new Vector3(x, RailBase, Cabin));
                StowageCabinet(skin, side);
                Rail(skin, side);
                AccessCover(skin, side * .48f, -.27f, ShelfTop, .33f, .40f, .013f, new Rect(662, 363, 58, 58));
                AccessCover(skin, side * 1.19f, -3.04f, RailBase, .24f, .31f, .097f, new Rect(104, 689, 58, 56));
            }
        }

        static void StowageCabinet(Surface skin, int side)
        {
            const float rear = -.983f, front = .365f, bottom = -.142f, top = .353f;
            Vector3 P(float x, float y, float z) => new Vector3(side * x, y, z);
            var outward = Vector3.right * side;
            var lowA = P(1.526f, bottom, rear + .032f);
            var lowB = P(1.526f, bottom, front - .032f);
            var highA = P(1.526f, top, rear + .026f);
            var highB = P(1.526f, top, front - .026f);
            // Sample the stock AFV8's paired stowage markings, using a new cabinet
            // and bevels positioned along the forward shelf.
            Vector2 CabinetUV(Vector3 p) => new Vector2(Mathf.Lerp(.750819f, .711192f, (p.y - bottom) / (top - bottom)),
                Mathf.Lerp(.490192f, .595035f, (p.z - rear - .03f) / (front - rear - .06f)));
            skin.Face(outward, CabinetUV, lowA, lowB, highB, highA);
            skin.Face(Vector3.up, highA, highB, P(1.497f, ShelfTop, front), P(1.497f, ShelfTop, rear));
            skin.Face(Vector3.down, lowA, lowB, P(1.494f, bottom - .007f, front), P(1.494f, bottom - .007f, rear));
            skin.Face(Vector3.back, lowA, highA, P(1.495f, ShelfTop, rear), P(1.495f, bottom - .007f, rear));
            skin.Face(Vector3.forward, highB, lowB, P(1.495f, bottom - .007f, front), P(1.495f, ShelfTop, front));
        }

        static void Rail(Surface skin, int side)
        {
            Vector3 P(float x, float y, float z) => new Vector3(side * x, y, z);
            float shoulder = side * Shoulder, inner = side * RailInner;
            Vector2 GuidePaint(Vector3 p)
            {
                float across = Mathf.InverseLerp(.97f, 1.50f, Mathf.Abs(p.x));
                float along = Mathf.InverseLerp(Rear, ShelfEnd, p.z);
                return side > 0
                    ? AtlasPixel(Mathf.Lerp(790f, 818f, across), Mathf.Lerp(734f, 495f, along))
                    : AtlasPixel(Mathf.Lerp(228f, 473f, along), Mathf.Lerp(702f, 727f, across));
            }
            Quad(skin, Vector3.up, Mathf.Min(shoulder, inner), Mathf.Max(shoulder, inner), RailBase, Rear, ShelfEnd, GuidePaint);
            skin.Face(Vector3.up, P(WellHalfWidth, Floor(Rear), Rear), P(RailInner, RailBase, Rear),
                P(RailInner, RailBase, ShelfEnd), P(WellHalfWidth, Floor(ShelfEnd), ShelfEnd));
            skin.Face(Vector3.back, P(WellHalfWidth, Floor(Rear), Rear), P(.97f, RailBase, Rear),
                P(.97f, -.119f, Rear));
            // The lower mudguard panel and both lamp lenses are part of the
            // retained stock skin. Terminate the new fascia above their recess.
            skin.Face(Vector3.back, P(.97f, -.119f, Rear), P(.97f, RailBase, Rear),
                P(1.50f, RailBase, Rear), P(1.50f, -.119f, Rear));
            AccessCover(skin, side * 1.26f, -2.265f, RailBase, .124f, .315f, .128f, new Rect(674, 886, 38, 90));
            AccessCover(skin, side * 1.26f, -1.445f, RailBase, .124f, .315f, .128f, new Rect(148, 488, 35, 92));
        }

        static void Quad(Surface skin, Vector3 normal, float a, float b, float y, float z0, float z1,
            Func<Vector3, Vector2> map = null) => skin.Face(normal, map,
            new Vector3(a, y, z0), new Vector3(a, y, z1), new Vector3(b, y, z1), new Vector3(b, y, z0));

        static void AccessCover(Surface skin, float x, float z, float y, float w, float length, float height, Rect paint)
        {
            Vector3[] Ring(float width, float depth, float level, float bevel) => new[]{
                new Vector3(x-width+bevel,level,z-depth), new Vector3(x+width-bevel,level,z-depth),
                new Vector3(x+width,level,z-depth+bevel), new Vector3(x+width,level,z+depth-bevel),
                new Vector3(x+width-bevel,level,z+depth), new Vector3(x-width+bevel,level,z+depth),
                new Vector3(x-width,level,z+depth-bevel), new Vector3(x-width,level,z-depth+bevel)
            };
            var baseRing = Ring(w, length, y, .043f);
            float bevel = Mathf.Min(height * .48f, .025f);
            var top = Ring(w - bevel, length - bevel, y + height, .034f);
            Vector2 CoverPaint(Vector3 p) => AtlasPixel(
                Mathf.Lerp(paint.xMin, paint.xMax, Mathf.InverseLerp(x - w + bevel, x + w - bevel, p.x)),
                Mathf.Lerp(paint.yMax, paint.yMin, Mathf.InverseLerp(z - length + bevel, z + length - bevel, p.z)));
            skin.Face(Vector3.up, CoverPaint, (Vector3[])top.Clone());
            for (int i = 0; i < baseRing.Length; i++)
            {
                int j = (i+1) % baseRing.Length;
                skin.Face((baseRing[i] + baseRing[j]) * .5f - new Vector3(x, y, z), baseRing[i], baseRing[j], top[j], top[i]);
            }
        }
    }
}
