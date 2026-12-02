using System;
using System.Collections.Generic;
using UnityEngine;

namespace ARLab3D.Models
{
    /// <summary>
    /// Процедурные меши в тех же соглашениях, что и Three.js (оси, размеры, параметры),
    /// чтобы модели веб-прототипа переносились один в один.
    /// Ориентация треугольников выбирается по эталонной нормали, поэтому лицевые грани всегда смотрят наружу.
    /// </summary>
    public static class MeshKit
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        static Mesh Cached(string key, Func<Mesh> make)
        {
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = make();
            m.name = key;
            cache[key] = m;
            return m;
        }

        // ---------- базовые построители ----------

        static void AddTri(List<int> tris, List<Vector3> v, int a, int b, int c, Vector3 refN)
        {
            Vector3 n = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(n, refN) < 0f) { tris.Add(a); tris.Add(c); tris.Add(b); }
            else { tris.Add(a); tris.Add(b); tris.Add(c); }
        }

        /// <summary>Параметрическая поверхность (nu x nv квадов) с эталонными нормалями.</summary>
        static Mesh Grid(int nu, int nv, Func<float, float, Vector3> pos, Func<float, float, Vector3, Vector3> refNormal, bool recalc)
        {
            var v = new List<Vector3>((nu + 1) * (nv + 1));
            var n = new List<Vector3>(v.Capacity);
            var uv = new List<Vector2>(v.Capacity);
            for (int j = 0; j <= nv; j++)
            {
                for (int i = 0; i <= nu; i++)
                {
                    float fu = i / (float)nu, fv = j / (float)nv;
                    Vector3 p = pos(fu, fv);
                    v.Add(p);
                    n.Add(refNormal(fu, fv, p).normalized);
                    uv.Add(new Vector2(fu, fv));
                }
            }
            var tris = new List<int>(nu * nv * 6);
            int row = nu + 1;
            for (int j = 0; j < nv; j++)
            {
                for (int i = 0; i < nu; i++)
                {
                    int a = j * row + i, b = a + 1, c = a + row + 1, d = a + row;
                    Vector3 rn = n[a] + n[b] + n[c] + n[d];
                    AddTri(tris, v, a, b, c, rn);
                    AddTri(tris, v, a, c, d, rn);
                }
            }
            var m = new Mesh();
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(tris, 0);
            if (recalc) { m.RecalculateNormals(); SmoothByPosition(m); }
            else m.SetNormals(n);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Усредняет нормали у вершин с одинаковой позицией (убирает видимые швы).</summary>
        static void SmoothByPosition(Mesh m)
        {
            var verts = m.vertices;
            var norms = m.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 10000f), Mathf.RoundToInt(p.y * 10000f), Mathf.RoundToInt(p.z * 10000f));
            for (int i = 0; i < verts.Length; i++)
            {
                var k = Key(verts[i]);
                sum[k] = (sum.TryGetValue(k, out var s) ? s : Vector3.zero) + norms[i];
            }
            for (int i = 0; i < verts.Length; i++) norms[i] = sum[Key(verts[i])].normalized;
            m.normals = norms;
        }

        static Mesh FromLists(List<Vector3> v, List<Vector3> n, List<int> t)
        {
            var m = new Mesh();
            m.SetVertices(v);
            m.SetNormals(n);
            var uv = new List<Vector2>(v.Count);
            for (int i = 0; i < v.Count; i++) uv.Add(new Vector2(v[i].x, v[i].y));
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        // ---------- примитивы ----------

        public static Mesh Box(float w, float h, float d) => Cached($"box{w}_{h}_{d}", () =>
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            Vector3 e = new Vector3(w, h, d) * 0.5f;
            void Face(Vector3 normal, Vector3 u, Vector3 vv)
            {
                Vector3 c = Vector3.Scale(normal, e);
                Vector3 du = Vector3.Scale(u, e), dv = Vector3.Scale(vv, e);
                int s = v.Count;
                v.Add(c - du - dv); v.Add(c + du - dv); v.Add(c + du + dv); v.Add(c - du + dv);
                for (int k = 0; k < 4; k++) n.Add(normal);
                AddTri(t, v, s, s + 1, s + 2, normal);
                AddTri(t, v, s, s + 2, s + 3, normal);
            }
            Face(Vector3.right, Vector3.up, Vector3.forward);
            Face(Vector3.left, Vector3.up, Vector3.forward);
            Face(Vector3.up, Vector3.right, Vector3.forward);
            Face(Vector3.down, Vector3.right, Vector3.forward);
            Face(Vector3.forward, Vector3.right, Vector3.up);
            Face(Vector3.back, Vector3.right, Vector3.up);
            return FromLists(v, n, t);
        });

        /// <summary>Цилиндр/усеченный конус вдоль оси Y (как THREE.CylinderGeometry).</summary>
        public static Mesh Cylinder(float rTop, float rBottom, float h, int seg, bool openEnded = false) =>
            Cached($"cyl{rTop}_{rBottom}_{h}_{seg}_{openEnded}", () =>
            {
                float slope = (rBottom - rTop) / h;
                Mesh side = Grid(seg, 1,
                    (u, vv) =>
                    {
                        float a = u * Mathf.PI * 2f;
                        float r = Mathf.Lerp(rTop, rBottom, vv);
                        return new Vector3(r * Mathf.Sin(a), h * 0.5f - vv * h, r * Mathf.Cos(a));
                    },
                    (u, vv, p) => { float a = u * Mathf.PI * 2f; return new Vector3(Mathf.Sin(a), slope, Mathf.Cos(a)); },
                    false);
                if (openEnded) return side;

                var v = new List<Vector3>(side.vertices); var n = new List<Vector3>(side.normals);
                var t = new List<int>(side.triangles);
                void Cap(float y, float r, Vector3 normal)
                {
                    if (r <= 0.0001f) return;
                    int c = v.Count;
                    v.Add(new Vector3(0, y, 0)); n.Add(normal);
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i / (float)seg * Mathf.PI * 2f;
                        v.Add(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a))); n.Add(normal);
                    }
                    for (int i = 0; i < seg; i++) AddTri(t, v, c, c + 1 + i, c + 2 + i, normal);
                }
                Cap(h * 0.5f, rTop, Vector3.up);
                Cap(-h * 0.5f, rBottom, Vector3.down);
                return FromLists(v, n, t);
            });

        /// <summary>Конус с вершиной вверх по +Y (как THREE.ConeGeometry).</summary>
        public static Mesh Cone(float r, float h, int seg) => Cylinder(0f, r, h, seg);

        /// <summary>Сфера (как THREE.SphereGeometry); deform — необязательная деформация вершин.</summary>
        public static Mesh Sphere(float r, int wSeg, int hSeg, Func<Vector3, Vector3> deform = null, string deformKey = null)
        {
            Mesh Make() => Grid(wSeg, hSeg,
                (u, vv) =>
                {
                    float phi = u * Mathf.PI * 2f, theta = vv * Mathf.PI;
                    Vector3 p = new Vector3(-r * Mathf.Cos(phi) * Mathf.Sin(theta), r * Mathf.Cos(theta), r * Mathf.Sin(phi) * Mathf.Sin(theta));
                    return deform != null ? deform(p) : p;
                },
                (u, vv, p) =>
                {
                    float phi = u * Mathf.PI * 2f, theta = vv * Mathf.PI;
                    return new Vector3(-Mathf.Cos(phi) * Mathf.Sin(theta), Mathf.Cos(theta), Mathf.Sin(phi) * Mathf.Sin(theta));
                },
                deform != null);
            if (deform != null && deformKey == null) return Make();
            return Cached($"sph{r}_{wSeg}_{hSeg}_{deformKey}", Make);
        }

        /// <summary>Тор в плоскости XY с осью Z (как THREE.TorusGeometry), arc — угол дуги.</summary>
        public static Mesh Torus(float radius, float tube, int radialSeg, int tubularSeg, float arc = Mathf.PI * 2f) =>
            Cached($"tor{radius}_{tube}_{radialSeg}_{tubularSeg}_{arc}", () => Grid(tubularSeg, radialSeg,
                (u, vv) =>
                {
                    float a = u * arc, b = vv * Mathf.PI * 2f;
                    float rr = radius + tube * Mathf.Cos(b);
                    return new Vector3(rr * Mathf.Cos(a), rr * Mathf.Sin(a), tube * Mathf.Sin(b));
                },
                (u, vv, p) =>
                {
                    float a = u * arc;
                    return p - new Vector3(radius * Mathf.Cos(a), radius * Mathf.Sin(a), 0f);
                },
                false));

        /// <summary>Тело вращения профиля (x = радиус, y = высота) вокруг оси Y (как THREE.LatheGeometry).</summary>
        public static Mesh Lathe(Vector2[] pts, int seg, string key)
        {
            return Cached("lathe" + key + seg, () =>
            {
                Vector2 centroid = Vector2.zero;
                foreach (var p in pts) centroid += p;
                centroid /= pts.Length;
                var prof = new Vector2[pts.Length];
                for (int i = 0; i < pts.Length; i++)
                {
                    Vector2 a = pts[Mathf.Max(0, i - 1)], b = pts[Mathf.Min(pts.Length - 1, i + 1)];
                    Vector2 d = b - a;
                    Vector2 nn = new Vector2(d.y, -d.x).normalized;
                    if (Vector2.Dot(nn, pts[i] - centroid) < 0) nn = -nn;
                    prof[i] = nn;
                }
                return Grid(seg, pts.Length - 1,
                    (u, vv) =>
                    {
                        int i = Mathf.RoundToInt(vv * (pts.Length - 1));
                        float a = u * Mathf.PI * 2f;
                        return new Vector3(pts[i].x * Mathf.Sin(a), pts[i].y, pts[i].x * Mathf.Cos(a));
                    },
                    (u, vv, p) =>
                    {
                        int i = Mathf.RoundToInt(vv * (pts.Length - 1));
                        float a = u * Mathf.PI * 2f;
                        return new Vector3(prof[i].x * Mathf.Sin(a), prof[i].y, prof[i].x * Mathf.Cos(a));
                    },
                    true);
            });
        }

        /// <summary>Каплевидная лопасть орбитали (как createOrbitalLobeGeometry).</summary>
        public static Mesh OrbitalLobe(float length, float maxRadius)
        {
            var pts = new Vector2[17];
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                pts[i] = new Vector2(Mathf.Max(0.001f, Mathf.Sin(t * Mathf.PI) * Mathf.Pow(t, 0.45f) * maxRadius), t * length);
            }
            return Lathe(pts, 28, $"lobe{length}_{maxRadius}");
        }

        // ---------- трубки по кривой ----------

        public static Vector3 CatmullRom(Vector3[] p, float t, bool closed)
        {
            int n = p.Length;
            int segs = closed ? n : n - 1;
            float f = Mathf.Clamp01(t) * segs;
            int i = Mathf.Min(Mathf.FloorToInt(f), segs - 1);
            float u = f - i;
            Vector3 P(int k) => closed ? p[((k % n) + n) % n] : p[Mathf.Clamp(k, 0, n - 1)];
            Vector3 p0 = P(i - 1), p1 = P(i), p2 = P(i + 1), p3 = P(i + 2);
            if (!closed && i == 0) p0 = p1 + (p1 - p2);
            if (!closed && i + 2 > n - 1) p3 = p2 + (p2 - p1);
            float u2 = u * u, u3 = u2 * u;
            return 0.5f * ((2f * p1) + (-p0 + p2) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 + (-p0 + 3f * p1 - 3f * p2 + p3) * u3);
        }

        public static Vector3 CurveTangent(Vector3[] p, float t, bool closed)
        {
            const float e = 0.002f;
            float a = closed ? t - e : Mathf.Max(0f, t - e);
            float b = closed ? t + e : Mathf.Min(1f, t + e);
            return (CatmullRom(p, b, closed) - CatmullRom(p, a, closed)).normalized;
        }

        /// <summary>Трубка вдоль сплайна Catmull-Rom (как THREE.TubeGeometry), с параллельным переносом рамок.</summary>
        public static Mesh Tube(Vector3[] pts, int tubularSeg, float radius, int radialSeg, bool closed)
        {
            var centers = new Vector3[tubularSeg + 1];
            var normals = new Vector3[tubularSeg + 1];
            var binormals = new Vector3[tubularSeg + 1];
            Vector3 prevT = CurveTangent(pts, 0f, closed);
            Vector3 helper = Mathf.Abs(prevT.y) < 0.9f ? Vector3.up : Vector3.right;
            Vector3 nrm = Vector3.Cross(prevT, helper).normalized;
            for (int i = 0; i <= tubularSeg; i++)
            {
                float t = i / (float)tubularSeg;
                centers[i] = CatmullRom(pts, closed ? t % 1f : t, closed);
                Vector3 tan = CurveTangent(pts, closed ? t % 1f : t, closed);
                Vector3 axis = Vector3.Cross(prevT, tan);
                if (axis.sqrMagnitude > 1e-8f)
                {
                    float ang = Mathf.Asin(Mathf.Clamp(axis.magnitude, -1f, 1f)) * Mathf.Rad2Deg;
                    if (Vector3.Dot(prevT, tan) < 0) ang = 180f - ang;
                    nrm = Quaternion.AngleAxis(ang, axis.normalized) * nrm;
                }
                nrm = Vector3.ProjectOnPlane(nrm, tan).normalized;
                normals[i] = nrm;
                binormals[i] = Vector3.Cross(tan, nrm).normalized;
                prevT = tan;
            }
            return Grid(radialSeg, tubularSeg,
                (u, vv) =>
                {
                    int i = Mathf.RoundToInt(vv * tubularSeg);
                    float a = u * Mathf.PI * 2f;
                    return centers[i] + radius * (Mathf.Cos(a) * normals[i] + Mathf.Sin(a) * binormals[i]);
                },
                (u, vv, p) => p - centers[Mathf.RoundToInt(vv * tubularSeg)],
                false);
        }

        // ---------- плоские и прочие формы ----------

        /// <summary>Диск/сектор в плоскости XY, нормаль +Z (как THREE.CircleGeometry).</summary>
        public static Mesh Circle(float r, int seg, float thetaStart = 0f, float thetaLength = Mathf.PI * 2f) =>
            Cached($"circ{r}_{seg}_{thetaStart}_{thetaLength}", () =>
            {
                var v = new List<Vector3> { Vector3.zero }; var n = new List<Vector3> { Vector3.forward }; var t = new List<int>();
                for (int i = 0; i <= seg; i++)
                {
                    float a = thetaStart + i / (float)seg * thetaLength;
                    v.Add(new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), 0)); n.Add(Vector3.forward);
                }
                for (int i = 0; i < seg; i++) AddTri(t, v, 0, i + 1, i + 2, Vector3.forward);
                return FromLists(v, n, t);
            });

        public static Mesh Octahedron(float r) => Cached($"oct{r}", () =>
        {
            Vector3[] c = { Vector3.right * r, Vector3.left * r, Vector3.up * r, Vector3.down * r, Vector3.forward * r, Vector3.back * r };
            int[,] f = { { 0, 2, 4 }, { 2, 1, 4 }, { 1, 3, 4 }, { 3, 0, 4 }, { 2, 0, 5 }, { 1, 2, 5 }, { 3, 1, 5 }, { 0, 3, 5 } };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < 8; i++)
            {
                Vector3 a = c[f[i, 0]], b = c[f[i, 1]], d = c[f[i, 2]];
                Vector3 nn = ((a + b + d) / 3f).normalized;
                int s = v.Count;
                v.Add(a); v.Add(b); v.Add(d); n.Add(nn); n.Add(nn); n.Add(nn);
                AddTri(t, v, s, s + 1, s + 2, nn);
            }
            return FromLists(v, n, t);
        });

        /// <summary>Саблевидная лопатка вентилятора с круткой (как createScimitarBladeGeometry, но с круткой по высоте).</summary>
        public static Mesh ScimitarBlade() => Cached("scimitar", () =>
        {
            const int steps = 14;
            const float depth = 0.016f;
            var left = new Vector3[steps + 1];
            var right = new Vector3[steps + 1];
            Vector2 Q(Vector2 a, Vector2 b, Vector2 c, float t) => (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Vector2 r = Q(new Vector2(0, 0), new Vector2(0.095f, 0.25f), new Vector2(0.045f, 0.64f), t);
                Vector2 l = Q(new Vector2(-0.05f, 0), new Vector2(-0.04f, 0.28f), new Vector2(-0.07f, 0.62f), t);
                left[i] = new Vector3(l.x, l.y - 0.32f, 0);
                right[i] = new Vector3(r.x, r.y - 0.32f, 0);
            }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var tr = new List<int>();
            Vector3 Twist(Vector3 p, float z, float t)
            {
                Quaternion q = Quaternion.AngleAxis(Mathf.Lerp(-18f, 22f, t), Vector3.up);
                return q * new Vector3(p.x, p.y, z);
            }
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? depth * 0.5f : -depth * 0.5f;
                Vector3 nn = side == 0 ? Vector3.forward : Vector3.back;
                int s = v.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    v.Add(Twist(left[i], z, t)); v.Add(Twist(right[i], z, t));
                    Vector3 tn = Quaternion.AngleAxis(Mathf.Lerp(-18f, 22f, t), Vector3.up) * nn;
                    n.Add(tn); n.Add(tn);
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = s + i * 2, b = a + 1, c = a + 3, d = a + 2;
                    Vector3 refN = n[a];
                    AddTri(tr, v, a, b, c, refN); AddTri(tr, v, a, c, d, refN);
                }
            }
            // боковые кромки
            for (int edge = 0; edge < 2; edge++)
            {
                var line = edge == 0 ? left : right;
                int s = v.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    v.Add(Twist(line[i], depth * 0.5f, t)); v.Add(Twist(line[i], -depth * 0.5f, t));
                    Vector3 outward = Quaternion.AngleAxis(Mathf.Lerp(-18f, 22f, t), Vector3.up) * (edge == 0 ? Vector3.left : Vector3.right);
                    n.Add(outward); n.Add(outward);
                }
                for (int i = 0; i < steps; i++)
                {
                    int a = s + i * 2, b = a + 1, c = a + 3, d = a + 2;
                    AddTri(tr, v, a, b, c, n[a]); AddTri(tr, v, a, c, d, n[a]);
                }
            }
            return FromLists(v, n, tr);
        });

        // ---------- облака светящихся точек ----------

        /// <summary>Меш облака: каждая точка — квадрат из 4 вершин (uv = угол, uv2 = фаза/позиция в потоке).</summary>
        public static Mesh Cloud(IList<Vector3> centers, IList<float> flowT, float boundsPad)
        {
            int count = centers.Count;
            var v = new Vector3[count * 4];
            var uv = new Vector2[count * 4];
            var uv2 = new Vector2[count * 4];
            var t = new int[count * 6];
            Vector2[] corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) };
            var rnd = new System.Random(count * 7919);
            for (int i = 0; i < count; i++)
            {
                float phase = (float)rnd.NextDouble();
                float ft = flowT != null ? flowT[i] : 0f;
                for (int k = 0; k < 4; k++)
                {
                    v[i * 4 + k] = centers[i];
                    uv[i * 4 + k] = corners[k];
                    uv2[i * 4 + k] = new Vector2(phase, ft);
                }
                t[i * 6 + 0] = i * 4; t[i * 6 + 1] = i * 4 + 1; t[i * 6 + 2] = i * 4 + 2;
                t[i * 6 + 3] = i * 4; t[i * 6 + 4] = i * 4 + 2; t[i * 6 + 5] = i * 4 + 3;
            }
            var m = new Mesh();
            if (v.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = v;
            m.uv = uv;
            m.uv2 = uv2;
            m.triangles = t;
            m.RecalculateBounds();
            var b = m.bounds;
            b.Expand(boundsPad);
            m.bounds = b;
            return m;
        }

        /// <summary>Распределение точек как в createQuantumCloudPoints: s, px, py, pz, donut.</summary>
        public static Vector3[] QuantumCloud(int count, string type, float scale, int seed)
        {
            var rnd = new System.Random(seed);
            float R() => (float)rnd.NextDouble();
            var pts = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                float x = 0, y = 0, z = 0;
                if (type == "s")
                {
                    float theta = R() * 2f * Mathf.PI;
                    float phi = Mathf.Acos(2f * R() - 1f);
                    float r = Mathf.Pow(R(), 0.7f) * scale;
                    x = r * Mathf.Sin(phi) * Mathf.Cos(theta); y = r * Mathf.Sin(phi) * Mathf.Sin(theta); z = r * Mathf.Cos(phi);
                }
                else if (type == "px" || type == "py" || type == "pz")
                {
                    float sign = R() > 0.5f ? 1f : -1f;
                    float t = Mathf.Pow(R(), 0.55f);
                    float along = sign * (0.14f + t * scale);
                    float spread = Mathf.Sin(t * Mathf.PI) * scale * 0.36f * Mathf.Sqrt(R());
                    float ang = R() * Mathf.PI * 2f;
                    if (type == "py") { y = along; x = Mathf.Cos(ang) * spread; z = Mathf.Sin(ang) * spread; }
                    else if (type == "px") { x = along; y = Mathf.Cos(ang) * spread; z = Mathf.Sin(ang) * spread; }
                    else { z = along; x = Mathf.Cos(ang) * spread; y = Mathf.Sin(ang) * spread; }
                }
                else if (type == "donut")
                {
                    float ang = R() * Mathf.PI * 2f;
                    float r = scale + (R() - 0.5f) * 0.28f;
                    x = Mathf.Cos(ang) * r; z = Mathf.Sin(ang) * r; y = (R() - 0.5f) * 0.22f;
                }
                pts[i] = new Vector3(x, y, z);
            }
            return pts;
        }
    }
}
