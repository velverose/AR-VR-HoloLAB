using System.Collections.Generic;
using UnityEngine;

namespace ARLab3D.Models
{
    /// <summary>Общий контекст сборки одной модели.</summary>
    public class ModelContext
    {
        public ModelExplodeAndEffects ctrl;
        public ARLabModelAnimator anim;
        public readonly List<Renderer> solidRenderers = new List<Renderer>();
        public Shader mainShader, glowShader, particleShader;
    }

    /// <summary>
    /// Узел модели. Статическая геометрия узла сливается в один меш на материал (мало draw call),
    /// а подвижные детали (вращение, разлет) создаются как дочерние узлы.
    /// </summary>
    public class MNode
    {
        public readonly Transform t;
        readonly ModelContext ctx;
        readonly List<MNode> children = new List<MNode>();
        readonly Dictionary<Material, Buf> bufs = new Dictionary<Material, Buf>();

        class Buf
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> tri = new List<int>();
        }

        public MNode(string name, Transform parent, ModelContext ctx)
        {
            this.ctx = ctx;
            var go = new GameObject(name);
            t = go.transform;
            t.SetParent(parent, false);
        }

        /// <summary>Поворот в радианах в порядке Three.js 'XYZ'.</summary>
        public static Quaternion E(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) *
            Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) *
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);

        public static Matrix4x4 TRS(Vector3 p, Quaternion r, Vector3 s) => Matrix4x4.TRS(p, r, s);
        public static Matrix4x4 TR(Vector3 p, float rx = 0, float ry = 0, float rz = 0) => Matrix4x4.TRS(p, E(rx, ry, rz), Vector3.one);

        public MNode Child(string name, Vector3 pos, float rx = 0, float ry = 0, float rz = 0)
        {
            var c = new MNode(name, t, ctx);
            c.t.localPosition = pos;
            c.t.localRotation = E(rx, ry, rz);
            children.Add(c);
            return c;
        }

        public MNode Child(string name) => Child(name, Vector3.zero);

        /// <summary>Добавить меш в статическую геометрию узла.</summary>
        public MNode Add(Mesh m, Material mat, Vector3 pos, float rx = 0, float ry = 0, float rz = 0) =>
            Add(m, mat, TR(pos, rx, ry, rz));

        public MNode AddScaled(Mesh m, Material mat, Vector3 pos, Vector3 scale, float rx = 0, float ry = 0, float rz = 0) =>
            Add(m, mat, Matrix4x4.TRS(pos, E(rx, ry, rz), scale));

        public MNode Add(Mesh m, Material mat, Matrix4x4 xf)
        {
            if (m == null || mat == null) return this;
            if (!bufs.TryGetValue(mat, out var b)) { b = new Buf(); bufs[mat] = b; }
            var nx = xf.inverse.transpose;
            int baseIndex = b.v.Count;
            var verts = m.vertices;
            var norms = m.normals;
            var uvs = m.uv;
            for (int i = 0; i < verts.Length; i++)
            {
                b.v.Add(xf.MultiplyPoint3x4(verts[i]));
                b.n.Add(norms.Length > i ? nx.MultiplyVector(norms[i]).normalized : Vector3.up);
                b.uv.Add(uvs.Length > i ? uvs[i] : Vector2.zero);
            }
            var tris = m.triangles;
            bool flip = xf.determinant < 0f;
            for (int i = 0; i < tris.Length; i += 3)
            {
                b.tri.Add(baseIndex + tris[i]);
                b.tri.Add(baseIndex + (flip ? tris[i + 2] : tris[i + 1]));
                b.tri.Add(baseIndex + (flip ? tris[i + 1] : tris[i + 2]));
            }
            return this;
        }

        /// <summary>Облако светящихся частиц — отдельный объект (свой материал и анимация в шейдере).</summary>
        public GameObject AddCloud(string name, Mesh cloud, Material mat, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(t, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = cloud;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public void Finish()
        {
            foreach (var c in children) c.Finish();
            foreach (var kv in bufs)
            {
                var b = kv.Value;
                if (b.v.Count == 0) continue;
                var mesh = new Mesh { name = t.name + "_" + kv.Key.name };
                if (b.v.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(b.v);
                mesh.SetNormals(b.n);
                mesh.SetUVs(0, b.uv);
                mesh.SetTriangles(b.tri, 0);
                mesh.RecalculateBounds();

                var go = new GameObject("mesh_" + kv.Key.name);
                go.transform.SetParent(t, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                bool solid = kv.Key.shader == ctx.mainShader;
                r.shadowCastingMode = solid ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = solid;
                if (solid) ctx.solidRenderers.Add(r);
            }
            bufs.Clear();
        }
    }
}
