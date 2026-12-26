using UnityEngine;

namespace JpT.Mods.NuclearOption.GroundUnits
{
    internal static class NativeBreechFit
    {
        // Authored cut planes in the neutral Terminator assembly frame.
        static readonly float[] CutPlanes = { -.431692f, -.287f, .31849238f };

        public static Vector3[] Positions(Vector3[] stock, Vector3 offset, int[] references, float[] contour,
            float[] interpolations)
        {
            for (int i = 0; i < stock.Length; i++)
            {
                var point = stock[i];
                float taper = .15f * Mathf.Clamp01((point.z - .45f) / 1.2f);
                point.x *= 1 - taper;
                point.y = .1901f + (point.y - .1901f) * (1 - taper);
                if (point.z > 0) point.z *= .48f;
                stock[i] = point + offset;
            }

            var result = new Vector3[references.Length];
            for (int i = 0; i < result.Length; i++)
            {
                int reference = references[i];
                if (reference >= 0) result[i] = stock[reference];
                else if (reference <= -1000000)
                {
                    int entry = (-reference - 1000000) * 5;
                    var a = stock[(int)interpolations[entry]];
                    var b = stock[(int)interpolations[entry + 1]];
                    var c = stock[(int)interpolations[entry + 2]];
                    result[i] = a + (b - a) * interpolations[entry + 3] + (c - a) * interpolations[entry + 4];
                }
                else
                {
                    int entry = (-1 - reference) * 3;
                    result[i] = new Vector3(contour[entry], contour[entry + 1], CutPlanes[(int)contour[entry + 2]]);
                }
            }
            return result;
        }

        public static Vector3[] Normals(Vector3[] positions, int[][] submeshes, float[] slopes)
        {
            var result = new Vector3[positions.Length];
            foreach (var faces in submeshes)
            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                var tangent = (positions[b] - positions[a]).normalized;
                var up = Vector3.Cross(tangent, positions[c] - positions[a]).normalized;
                var across = Vector3.Cross(up, tangent);
                for (int corner = i; corner < i + 3; corner++)
                {
                    int index = faces[corner];
                    float x = slopes[2 * index], y = slopes[2 * index + 1];
                    result[index] = tangent * x + across * y + up * Mathf.Sqrt(Mathf.Max(0, 1 - x * x - y * y));
                }
            }
            return result;
        }
    }
}
