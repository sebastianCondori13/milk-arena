using System.Collections.Generic;
using UnityEngine;

namespace MilkArena.EditorTools
{
    /// <summary>Bloques del mapa con esquinas redondeadas al tamaño exacto, sin deformar el bisel.</summary>
    public static class MilkMeshKit
    {
        public static Mesh RoundedBox(string name, Vector3 size, float radius, int segments = 2)
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            for (int axis = 0; axis < 3; axis++)
            {
                AddFace(axis, 1f, h, r, segments, verts, norms, tris);
                AddFace(axis, -1f, h, r, segments, verts, norms, tris);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<float> Grid(float half, float r, int seg)
        {
            var list = new List<float>();
            float inner = half - r;
            if (r <= 1e-4f)
            {
                list.Add(-half);
                list.Add(half);
                return list;
            }
            for (int i = seg; i >= 1; i--) list.Add(-(inner + r * Mathf.Tan(i / (float)seg * Mathf.PI * 0.25f)));
            list.Add(-inner);
            if (inner > 1e-4f) list.Add(inner);
            for (int i = 1; i <= seg; i++) list.Add(inner + r * Mathf.Tan(i / (float)seg * Mathf.PI * 0.25f));
            return list;
        }

        static void AddFace(int axis, float sign, Vector3 h, float r, int seg, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            int ua = (axis + 1) % 3;
            int va = (axis + 2) % 3;
            List<float> us = Grid(h[ua], r, seg);
            List<float> vs = Grid(h[va], r, seg);
            int start = verts.Count;
            Vector3 inner = new Vector3(Mathf.Max(0f, h.x - r), Mathf.Max(0f, h.y - r), Mathf.Max(0f, h.z - r));
            Vector3 faceNormal = Vector3.zero;
            faceNormal[axis] = sign;

            foreach (float v in vs)
                foreach (float u in us)
                {
                    Vector3 p = Vector3.zero;
                    p[axis] = sign * h[axis];
                    p[ua] = u;
                    p[va] = v;
                    Vector3 q = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                    Vector3 d = p - q;
                    Vector3 n = d.sqrMagnitude > 1e-8f ? d.normalized : faceNormal;
                    verts.Add(r > 1e-4f ? q + n * r : p);
                    norms.Add(r > 1e-4f ? n : faceNormal);
                }

            int nu = us.Count;
            int nv = vs.Count;
            for (int j = 0; j < nv - 1; j++)
                for (int i = 0; i < nu - 1; i++)
                {
                    int a = start + j * nu + i;
                    int b = a + 1;
                    int c = a + nu;
                    int d = c + 1;
                    Vector3 cross = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    if (Vector3.Dot(cross, norms[a] + norms[d]) > 0f)
                    {
                        tris.Add(a); tris.Add(b); tris.Add(c);
                        tris.Add(b); tris.Add(d); tris.Add(c);
                    }
                    else
                    {
                        tris.Add(a); tris.Add(c); tris.Add(b);
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
        }
    }
}
