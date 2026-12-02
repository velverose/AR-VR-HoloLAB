using System.Collections.Generic;
using UnityEngine;

namespace ARLab3D.Models
{
    /// <summary>
    /// Детализированные процедурные 3D-модели, перенесенные из веб-прототипа AR Lab 3D Max (Three.js):
    /// турбовентиляторный двигатель, анатомическое сердце, молекула H2O и квантовый атом.
    /// Вызывается сразу после Instantiate префаба: заменяет упрощенную геометрию на подробную.
    /// </summary>
    public static class ARLabModelFactory
    {
        const float S = 0.55f; // масштаб единиц веб-прототипа к единицам префаба
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static ModelContext ctx;

        public static bool Upgrade(GameObject root)
        {
            var ctrl = root.GetComponent<ModelExplodeAndEffects>();
            if (ctrl == null) return false;

            var oldRenderer = root.GetComponentInChildren<Renderer>();
            ctx = new ModelContext
            {
                ctrl = ctrl,
                mainShader = oldRenderer != null && oldRenderer.sharedMaterial != null ? oldRenderer.sharedMaterial.shader : Shader.Find("ARLab3D/URP_LaserCutaway"),
                glowShader = Shader.Find("ARLab3D/Glow"),
                particleShader = Shader.Find("ARLab3D/GlowParticles"),
            };
            if (ctx.mainShader == null) return false;

            // убираем упрощенную геометрию префаба
            var old = new List<Transform>();
            foreach (Transform c in root.transform) old.Add(c);
            foreach (var c in old) { c.SetParent(null, false); Object.Destroy(c.gameObject); }
            ctrl.spinningRotors.Clear();

            ctx.anim = root.GetComponent<ARLabModelAnimator>();
            if (ctx.anim == null) ctx.anim = root.AddComponent<ARLabModelAnimator>();
            ctx.anim.ctrl = ctrl;

            var groups = new List<MNode>();
            switch (ctrl.moduleType)
            {
                case EducationalModuleType.Engine: BuildEngine(root.transform, groups); break;
                case EducationalModuleType.Heart: BuildHeart(root.transform, groups); break;
                case EducationalModuleType.Molecule: BuildMolecule(root.transform, groups); break;
                case EducationalModuleType.Atom: BuildAtom(root.transform, groups); break;
            }
            foreach (var g in groups) g.Finish();

            ctrl.xrayTargetRenderers = new List<Renderer>(ctx.solidRenderers);
            ctx = null;
            return true;
        }

        // ================= helpers =================

        static Color Hex(int h) => new Color(((h >> 16) & 255) / 255f, ((h >> 8) & 255) / 255f, (h & 255) / 255f, 1f);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static Vector3 Mirror(Vector3 v) => new Vector3(v.x, v.y, -v.z);
        const float PI = Mathf.PI;

        static Material M(string key, int hex, float metal, float smooth, int pattern = 0, float patternScale = 10f,
            int emisHex = -1, float emisMul = 0f, float clearcoat = 0f, int interiorHex = -1)
        {
            if (mats.TryGetValue(key, out var m) && m != null && m.shader == ctx.mainShader) return m;
            m = new Material(ctx.mainShader) { name = key };
            m.SetColor("_BaseColor", Hex(hex));
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Pattern", pattern);
            m.SetFloat("_PatternScale", patternScale);
            m.SetFloat("_Clearcoat", clearcoat);
            m.SetColor("_EmissionColor", emisHex >= 0 ? Hex(emisHex) * emisMul : Color.black);
            m.SetColor("_InteriorColor", interiorHex >= 0 ? Hex(interiorHex) : new Color(0, 0, 0, 0));
            mats[key] = m;
            return m;
        }

        static Material G(string key, int hex, float intensity, float fresnel = 2f, float core = 0.15f)
        {
            if (ctx.glowShader == null) return null;
            if (mats.TryGetValue("g_" + key, out var m) && m != null) return m;
            m = new Material(ctx.glowShader) { name = "glow_" + key };
            m.SetColor("_Color", Hex(hex));
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_FresnelPower", fresnel);
            m.SetFloat("_Core", core);
            mats["g_" + key] = m;
            return m;
        }

        static Material P(string key, int hex, float webSize, float intensity, float twinkle = 0.45f)
        {
            if (ctx.particleShader == null) return null;
            if (mats.TryGetValue("p_" + key, out var m) && m != null) return m;
            m = new Material(ctx.particleShader) { name = "pts_" + key };
            m.SetColor("_Color", Hex(hex));
            m.SetFloat("_Size", webSize * 0.6f);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_Twinkle", twinkle);
            m.SetFloat("_FlowSpeed", 0f);
            mats["p_" + key] = m;
            return m;
        }

        static MNode Group(Transform root, string name, Vector3 basePos, Vector3 explodeDir, Vector3? pinOffset = null)
        {
            var g = new MNode(name, root, ctx);
            g.t.localPosition = Mirror(basePos) * S;
            g.t.localScale = new Vector3(S, S, -S); // зеркалим Z: модель смотрит на камеру, как в веб-версии
            ctx.ctrl.SetGroupExplodeDir(g.t, Mirror(explodeDir) * S);
            if (pinOffset.HasValue)
            {
                // точка, к которой крепится экранная метка узла (как pinOffset в веб-прототипе)
                var anchor = new GameObject("PinAnchor").transform;
                anchor.SetParent(g.t, false);
                anchor.localPosition = pinOffset.Value;
            }
            return g;
        }

        static MNode Sub(MNode n, Vector3 dir) { ctx.ctrl.RegisterSubExplode(n.t, dir); return n; }
        static MNode Spin(MNode n, float speed) { ctx.ctrl.RegisterSpin(n.t, speed); return n; }

        static void Cloud(MNode n, string name, Vector3[] pts, Material mat, Vector3 pos)
        {
            if (mat == null) return;
            n.AddCloud(name, MeshKit.Cloud(pts, null, 0.2f), mat, pos);
        }

        static void Flow(MNode n, string key, int count, int hex, float start, float end, float radius, float speed, bool axisY, int seed)
        {
            var mat = P(key, hex, 0.068f, 1.1f, 0.2f);
            if (mat == null) return;
            mat.SetVector("_FlowAxis", axisY ? new Vector4(0, 1, 0, 0) : new Vector4(1, 0, 0, 0));
            mat.SetFloat("_FlowStart", start);
            mat.SetFloat("_FlowEnd", end);
            var rnd = new System.Random(seed);
            var pts = new Vector3[count];
            var ft = new float[count];
            for (int i = 0; i < count; i++)
            {
                float r = (float)rnd.NextDouble() * radius, a = (float)rnd.NextDouble() * PI * 2f;
                pts[i] = axisY ? V(Mathf.Cos(a) * r, start, Mathf.Sin(a) * r) : V(start, Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                ft[i] = (float)rnd.NextDouble();
            }
            var mesh = MeshKit.Cloud(pts, ft, 0.3f);
            var b = mesh.bounds;
            b.Encapsulate(axisY ? V(0, end, 0) : V(end, 0, 0));
            b.Encapsulate(axisY ? V(0, start, 0) : V(start, 0, 0));
            b.Expand(radius);
            mesh.bounds = b;
            n.AddCloud("flow_" + key, mesh, mat, Vector3.zero);
            ctx.anim.flows.Add((mat, speed / Mathf.Max(0.01f, Mathf.Abs(end - start))));
        }

        static void BoltRing(MNode n, float radius, int count, float x, Material mat)
        {
            var bolt = MeshKit.Cylinder(0.024f, 0.024f, 0.048f, 6);
            for (int i = 0; i < count; i++)
            {
                float a = i / (float)count * PI * 2f;
                n.Add(bolt, mat, V(x, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius), 0, 0, PI / 2f);
            }
        }

        static void BallBearing(MNode parent, float radius, int balls, float x, Material race, Material ball)
        {
            var g = parent.Child("Bearing", V(x, 0, 0));
            g.Add(MeshKit.Torus(radius + 0.042f, 0.02f, 12, 32), race, Vector3.zero, 0, PI / 2f, 0);
            g.Add(MeshKit.Torus(radius - 0.042f, 0.02f, 12, 32), race, Vector3.zero, 0, PI / 2f, 0);
            var bm = MeshKit.Sphere(0.034f, 12, 12);
            for (int i = 0; i < balls; i++)
            {
                float a = i / (float)balls * PI * 2f;
                g.Add(bm, ball, V(0, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius));
            }
        }

        /// <summary>Сосуд: трубка + утолщенный край + темный просвет на конце (как createSurgicalVessel).</summary>
        static MNode Vessel(MNode parent, string name, Vector3[] pts, float radius, Material mat)
        {
            var n = parent.Child(name);
            n.Add(MeshKit.Tube(pts, 36, radius, 18, false), mat, Matrix4x4.identity);
            Vector3 end = MeshKit.CatmullRom(pts, 1f, false);
            Vector3 tan = MeshKit.CurveTangent(pts, 1f, false);
            Quaternion q = Quaternion.FromToRotation(Vector3.forward, tan);
            n.Add(MeshKit.Torus(radius * 0.9f, radius * 0.16f, 10, 24), mat, Matrix4x4.TRS(end, q, Vector3.one));
            n.Add(MeshKit.Circle(radius * 0.78f, 20), M("lumen", 0x1a0408, 0f, 0.3f), Matrix4x4.TRS(end, q, Vector3.one));
            return n;
        }

        static Vector3[] Pts(params float[] xyz)
        {
            var p = new Vector3[xyz.Length / 3];
            for (int i = 0; i < p.Length; i++) p[i] = V(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2]);
            return p;
        }

        static Vector3 Fib(int i, int count, float r)
        {
            float phi = Mathf.Acos(1f - 2f * (i + 0.5f) / count);
            float theta = PI * (1f + Mathf.Sqrt(5f)) * i;
            return V(r * Mathf.Sin(phi) * Mathf.Cos(theta), r * Mathf.Sin(phi) * Mathf.Sin(theta), r * Mathf.Cos(phi));
        }

        static Mesh DeBroglie(float radius, int waves, float amplitude)
        {
            var pts = new Vector3[128];
            for (int i = 0; i < 128; i++)
            {
                float a = i / 128f * PI * 2f;
                float r = radius + Mathf.Sin(a * waves) * amplitude;
                pts[i] = V(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Cos(a * waves) * (amplitude * 0.45f));
            }
            return MeshKit.Tube(pts, 128, 0.016f, 8, true);
        }

        // ================= 1. ТУРБОВЕНТИЛЯТОРНЫЙ ДВИГАТЕЛЬ =================

        static void BuildEngine(Transform root, List<MNode> groups)
        {
            var ti = M("brushedTitanium", 0xd4dfec, 0.94f, 0.80f, 1, 8f);
            var chrome = M("chromeSteel", 0xf8fafc, 0.98f, 0.93f);
            var carbon = M("carbonCowling", 0x334155, 0.74f, 0.70f, 2, 14f);
            var copper = M("copperAlloy", 0xd97706, 0.94f, 0.84f);
            var brass = M("brassAlloy", 0xeab308, 0.92f, 0.80f);
            var heat = M("heatTint", 0xf2f2f2, 0.92f, 0.78f, 3, 6f);
            var dark = M("darkAnodized", 0x1e293b, 0.86f, 0.70f);
            var whiteMat = M("whitePaint", 0xffffff, 0.1f, 0.8f);
            var plasma = M("plasmaCore", 0xf97316, 0.25f, 0.65f, 0, 10f, 0xea580c, 1.65f);

            // ---- Узел 1: гондола, пилон, FADEC, 22 лопатки вентилятора, 4-ступенчатый компрессор ----
            var gFan = Group(root, "01_FanAndCompressor", V(-1.08f, 0, 0), V(-0.8f, 0, 0), V(-0.2f, 1.08f, 0));
            groups.Add(gFan);

            var cowl = Sub(gFan.Child("Cowling"), V(-0.7f, 0.65f, 0));
            var nacelle = MeshKit.Lathe(new[]
            {
                new Vector2(0.88f, -0.46f), new Vector2(0.96f, -0.49f), new Vector2(1.05f, -0.36f), new Vector2(1.07f, 0f),
                new Vector2(1.02f, 0.36f), new Vector2(0.94f, 0.49f), new Vector2(0.90f, 0.46f)
            }, 56, "nacelle");
            cowl.Add(nacelle, carbon, Vector3.zero, 0, 0, -PI / 2f);
            cowl.Add(MeshKit.Box(0.82f, 0.28f, 0.22f), ti, V(0.12f, 1.14f, 0));
            var bracket = MeshKit.Cylinder(0.04f, 0.04f, 0.28f, 12);
            cowl.Add(bracket, chrome, V(-0.15f, 1.24f, 0), PI / 2f);
            cowl.Add(bracket, chrome, V(0.35f, 1.24f, 0), PI / 2f);
            cowl.Add(MeshKit.Cylinder(1.075f, 1.075f, 0.22f, 56, true), ti, Vector3.zero, 0, 0, PI / 2f);
            cowl.Add(MeshKit.Torus(0.95f, 0.065f, 24, 64), chrome, V(-0.47f, 0, 0), 0, PI / 2f, 0);
            cowl.Add(MeshKit.Torus(0.94f, 0.04f, 12, 56), ti, V(0.46f, 0, 0), 0, PI / 2f, 0);
            BoltRing(cowl, 0.94f, 24, 0.47f, chrome);
            {
                var fadec = cowl.Child("FADEC", V(0.05f, 0.2f, 1.09f));
                fadec.Add(MeshKit.Box(0.38f, 0.24f, 0.14f), dark, Vector3.zero);
                var fin = MeshKit.Box(0.36f, 0.012f, 0.16f);
                for (int f = -3; f <= 3; f++) fadec.Add(fin, ti, V(0, f * 0.032f, 0));
                var conn = MeshKit.Cylinder(0.025f, 0.025f, 0.08f, 12);
                fadec.Add(conn, brass, V(0.22f, -0.08f, 0), 0, 0, PI / 2f);
                fadec.Add(conn, brass, V(0.22f, 0.08f, 0), 0, 0, PI / 2f);
            }
            var strut = MeshKit.Box(0.14f, 0.36f, 0.028f);
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * PI * 2f;
                cowl.Add(strut, ti, V(0.34f, Mathf.Cos(a) * 0.72f, Mathf.Sin(a) * 0.72f), a);
            }

            var spinner = Spin(Sub(gFan.Child("Spinner"), V(-1.42f, 0, 0)), 1.2f);
            var spinnerGeo = MeshKit.Lathe(new[] { new Vector2(0.001f, 0.38f), new Vector2(0.12f, 0.24f), new Vector2(0.24f, 0.04f), new Vector2(0.29f, -0.22f) }, 32, "spinner");
            spinner.Add(spinnerGeo, dark, V(-0.35f, 0, 0), 0, 0, PI / 2f);
            spinner.Add(MeshKit.Torus(0.14f, 0.015f, 8, 28), whiteMat, V(-0.5f, 0, 0), 0, PI / 2f, 0);
            BoltRing(spinner, 0.27f, 12, -0.15f, chrome);

            var fanWheel = Spin(Sub(gFan.Child("FanBlades"), V(-0.78f, 0, 0)), 1.2f);
            fanWheel.Add(MeshKit.Cylinder(0.28f, 0.3f, 0.22f, 32), ti, Vector3.zero, 0, 0, PI / 2f);
            var blade = MeshKit.ScimitarBlade();
            var edge = MeshKit.Box(0.012f, 0.62f, 0.025f);
            for (int i = 0; i < 22; i++)
            {
                var pivot = Matrix4x4.Rotate(MNode.E(i / 22f * PI * 2f, 0, 0));
                fanWheel.Add(blade, ti, pivot * MNode.TR(V(-0.1f, 0.56f, 0), 0, 0.42f, 0));
                fanWheel.Add(edge, chrome, pivot * MNode.TR(V(-0.14f, 0.56f, 0.055f), 0, 0.42f, 0));
            }

            var stages = new[]
            {
                (x: 0.14f, r: 0.52f, h: 0.46f, count: 24, dir: -0.35f, speed: -0.95f),
                (x: 0.28f, r: 0.47f, h: 0.40f, count: 28, dir: -0.08f, speed: 1.35f),
                (x: 0.41f, r: 0.42f, h: 0.34f, count: 32, dir: 0.18f, speed: -1.15f),
                (x: 0.53f, r: 0.38f, h: 0.28f, count: 36, dir: 0.42f, speed: 1.45f),
            };
            int si = 0;
            foreach (var c in stages)
            {
                var st = Spin(Sub(gFan.Child("CompressorStage" + (++si), V(c.x, 0, 0)), V(c.dir, 0, 0)), c.speed);
                st.Add(MeshKit.Cylinder(c.r * 0.58f, c.r * 0.58f, 0.075f, 28), dark, Vector3.zero, 0, 0, PI / 2f);
                var cb = MeshKit.Box(0.018f, c.h, 0.06f);
                for (int i = 0; i < c.count; i++)
                {
                    var pivot = Matrix4x4.Rotate(MNode.E(i / (float)c.count * PI * 2f, 0, 0));
                    st.Add(cb, chrome, pivot * MNode.TR(V(0, c.r, 0), 0, c.speed > 0 ? 0.35f : -0.35f, 0));
                }
            }

            // ---- Узел 2: валы, подшипники, жаровая камера, форсунки, коробка приводов ----
            var gComb = Group(root, "02_CombustorCore", Vector3.zero, Vector3.zero, V(0, 0.9f, 0));
            groups.Add(gComb);
            gComb.Add(MeshKit.Cylinder(0.095f, 0.095f, 1.85f, 24), chrome, Vector3.zero, 0, 0, PI / 2f);
            gComb.Add(MeshKit.Cylinder(0.16f, 0.16f, 1.15f, 24), ti, Vector3.zero, 0, 0, PI / 2f);
            BallBearing(gComb, 0.21f, 14, -0.58f, ti, chrome);
            BallBearing(gComb, 0.21f, 14, 0.58f, ti, chrome);

            var flame = Spin(Sub(gComb.Child("FlameTube"), V(0, -0.45f, 0)), 0.55f);
            flame.Add(MeshKit.Cylinder(0.42f, 0.42f, 0.94f, 36), plasma, Vector3.zero, 0, 0, PI / 2f);
            var flameGlow = G("flame", 0xff7a1a, 1.3f, 1.4f, 0.35f);
            if (flameGlow != null) flame.Add(MeshKit.Cylinder(0.47f, 0.47f, 1.0f, 36), flameGlow, Vector3.zero, 0, 0, PI / 2f);
            var louver = MeshKit.Torus(0.45f, 0.018f, 10, 36);
            foreach (float lx in new[] { -0.36f, -0.18f, 0f, 0.18f, 0.36f }) flame.Add(louver, heat, V(lx, 0, 0), 0, PI / 2f, 0);

            var casing = Sub(gComb.Child("Casing"), V(0, 0.72f, 0));
            casing.Add(MeshKit.Cylinder(0.68f, 0.68f, 1.08f, 40, true), heat, Vector3.zero, 0, 0, PI / 2f);
            var rib = MeshKit.Torus(0.7f, 0.028f, 12, 48);
            foreach (float xo in new[] { -0.5f, -0.16f, 0.16f, 0.5f }) casing.Add(rib, ti, V(xo, 0, 0), 0, PI / 2f, 0);
            BoltRing(casing, 0.71f, 20, -0.5f, chrome);
            BoltRing(casing, 0.71f, 20, 0.5f, chrome);
            foreach (float zo in new[] { -0.55f, 0.55f })
                casing.Add(MeshKit.Tube(Pts(-0.52f, 0.48f, zo, 0f, 0.62f, zo * 1.12f, 0.52f, 0.45f, zo), 24, 0.042f, 12, false), ti, Matrix4x4.identity);

            var fuel = Sub(gComb.Child("FuelManifold"), V(0, 1.34f, 0));
            var mRing = MeshKit.Torus(0.77f, 0.022f, 12, 48);
            fuel.Add(mRing, copper, V(-0.28f, 0, 0), 0, PI / 2f, 0);
            fuel.Add(mRing, copper, V(0.22f, 0, 0), 0, PI / 2f, 0);
            var inj = MeshKit.Cylinder(0.022f, 0.034f, 0.2f, 10);
            var pipe = MeshKit.Cylinder(0.013f, 0.013f, 0.94f, 8);
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * PI * 2f;
                fuel.Add(inj, copper, V(-0.28f, Mathf.Cos(a) * 0.68f, Mathf.Sin(a) * 0.68f), a);
                if (i % 2 == 0) fuel.Add(pipe, brass, V(0.04f, Mathf.Cos(a) * 0.78f, Mathf.Sin(a) * 0.78f), 0, 0, PI / 2f);
            }

            var gear = Sub(gComb.Child("Gearbox"), V(0, -1.08f, 0));
            gear.Add(MeshKit.Box(0.66f, 0.24f, 0.46f), dark, V(-0.08f, -0.85f, 0));
            gear.Add(MeshKit.Cylinder(0.09f, 0.09f, 0.36f, 20), ti, V(-0.24f, -0.87f, 0.28f), 0, 0, PI / 2f);
            gear.Add(MeshKit.Cylinder(0.105f, 0.105f, 0.38f, 20), brass, V(0.12f, -0.87f, -0.28f), 0, 0, PI / 2f);
            gear.Add(MeshKit.Cylinder(0.07f, 0.07f, 0.24f, 16), copper, V(0.18f, -1.04f, 0.14f));
            foreach (float zs in new[] { -0.22f, 0.22f })
                gear.Add(MeshKit.Tube(Pts(-0.25f, -0.8f, zs, 0.15f, -0.82f, zs * 2.2f, 0.46f, -0.35f, zs * 2.9f, 0.42f, 0.1f, zs * 2.7f), 24, 0.018f, 8, false), chrome, Matrix4x4.identity);

            // ---- Узел 3: двухступенчатая турбина, сопло, створки, диски Маха ----
            var gTurb = Group(root, "03_TurbineNozzle", V(1.06f, 0, 0), V(0.85f, 0, 0), V(0.25f, 0.92f, 0));
            groups.Add(gTurb);
            var wheels = new[]
            {
                (x: -0.38f, r: 0.44f, blades: 26, dir: -0.45f, spd: 1.45f, mat: copper),
                (x: -0.20f, r: 0.48f, blades: 30, dir: -0.15f, spd: -1.25f, mat: heat),
            };
            int wi = 0;
            foreach (var w in wheels)
            {
                var wheel = Spin(Sub(gTurb.Child("TurbineWheel" + (++wi), V(w.x, 0, 0)), V(w.dir, 0, 0)), w.spd);
                wheel.Add(MeshKit.Cylinder(0.32f, 0.32f, 0.11f, 32), dark, Vector3.zero, 0, 0, PI / 2f);
                var tb = MeshKit.Box(0.022f, 0.34f, 0.07f);
                for (int i = 0; i < w.blades; i++)
                {
                    var pivot = Matrix4x4.Rotate(MNode.E(i / (float)w.blades * PI * 2f, 0, 0));
                    wheel.Add(tb, w.mat, pivot * MNode.TR(V(0, w.r, 0), 0, 0.42f, 0));
                }
            }

            var nozzle = Sub(gTurb.Child("NozzleHousing"), V(0.32f, 0.58f, 0));
            nozzle.Add(MeshKit.Cylinder(0.56f, 0.72f, 0.66f, 40, true), heat, V(0.06f, 0, 0), 0, 0, PI / 2f);
            BoltRing(nozzle, 0.71f, 20, -0.26f, chrome);
            nozzle.Add(MeshKit.Torus(0.67f, 0.022f, 10, 48), ti, V(0.12f, 0, 0), 0, PI / 2f, 0);
            var act = MeshKit.Cylinder(0.016f, 0.016f, 0.36f, 8);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * PI * 2f;
                nozzle.Add(act, chrome, V(0.24f, Mathf.Cos(a) * 0.67f, Mathf.Sin(a) * 0.67f), 0, 0, PI / 2f);
            }

            var bullet = Sub(gTurb.Child("TailCone"), V(0.45f, -0.45f, 0));
            bullet.Add(MeshKit.Cone(0.24f, 0.64f, 32), dark, V(0.16f, 0, 0), 0, 0, -PI / 2f);
            var ab = G("afterburner", 0x38bdf8, 1.4f, 1.2f, 0.45f);
            if (ab != null) bullet.Add(MeshKit.Cone(0.3f, 0.72f, 28), ab, V(0.44f, 0, 0), 0, 0, -PI / 2f);

            var mach = gTurb.Child("MachDiamonds");
            for (int d = 0; d < 3; d++)
            {
                var dm = G("mach" + d, d == 0 ? 0x7dd3fc : 0xfb923c, 1.6f - d * 0.3f, 1.0f, 0.6f);
                if (dm != null) mach.AddScaled(MeshKit.Octahedron(0.24f - d * 0.045f), dm, V(0.85f + d * 0.52f, 0, 0), V(1.9f, 0.85f, 0.85f));
            }
            ctx.anim.machDiamonds = mach.t.gameObject;

            var petal = MeshKit.Box(0.46f, 0.028f, 0.175f);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * PI * 2f;
                var p = gTurb.Child("Petal" + i, V(0.5f, Mathf.Cos(a) * 0.52f, Mathf.Sin(a) * 0.52f), a, 0, -0.2f);
                p.Add(petal, i % 2 == 0 ? carbon : heat, Vector3.zero);
                Sub(p, V(1.14f, Mathf.Cos(a) * 0.48f, Mathf.Sin(a) * 0.48f));
                ctx.anim.petals.Add((p.t, a));
            }

            // потоки воздуха на входе и раскаленного газа на выходе
            var flow = Group(root, "04_Flow", Vector3.zero, Vector3.zero);
            groups.Add(flow);
            Flow(flow, "intake", 50, 0x38bdf8, -2.5f, -1.25f, 0.78f, 1.5f, false, 11);
            Flow(flow, "exhaust", 75, 0xf97316, 1.45f, 3.2f, 0.38f, 2.8f, false, 12);
            mach.t.gameObject.SetActive(false);
        }

        // ================= 2. СЕРДЦЕ =================

        static Mesh VentricleGeo(bool isLeft)
        {
            float R = isLeft ? 0.68f : 0.58f;
            return MeshKit.Sphere(R, 52, 52, v =>
            {
                float yNorm = v.y / R;
                v.y *= isLeft ? 1.40f : 1.18f;
                if (yNorm < 0)
                {
                    float taper = 1f + yNorm * 0.54f;
                    v.x *= Mathf.Max(0.22f, taper);
                    v.z *= Mathf.Max(0.22f, taper * 0.86f);
                    v.x += Mathf.Pow(-yNorm, 1.65f) * (isLeft ? 0.18f : 0.24f);
                }
                else v.z *= 0.82f;
                float ripple = 1f + 0.032f * Mathf.Sin(v.y * 10f + v.x * 7f) * Mathf.Cos(v.z * 8f);
                return v * ripple;
            }, isLeft ? "ventL" : "ventR");
        }

        static Mesh AuricleGeo() => MeshKit.Sphere(0.26f, 28, 28, v =>
        {
            v.x *= 1.38f; v.z *= 0.54f;
            return v * (1f + 0.095f * Mathf.Sin(v.x * 16f) * Mathf.Cos(v.y * 12f));
        }, "auricle");

        static void BuildHeart(Transform root, List<MNode> groups)
        {
            var myo = M("myocardium", 0xa3222c, 0.04f, 0.72f, 4, 7f, -1, 0, 0.94f, 0x4c0913);
            var arterial = M("arterial", 0xc22126, 0.04f, 0.74f, 4, 12f, -1, 0, 0.88f, 0x3a0508);
            var coronary = M("coronary", 0xdc2626, 0.0f, 0.78f, 0, 10f, 0x5c0b0b, 0.25f, 0.92f);
            var venous = M("venous", 0x264482, 0.0f, 0.72f, 4, 12f, -1, 0, 0.84f, 0x0c1530);
            var fat = M("fatPad", 0xeab308, 0.0f, 0.60f, 4, 18f, -1, 0, 0.58f);
            var valve = M("valveTissue", 0xfef3c7, 0.0f, 0.76f, 0, 10f, -1, 0, 0.72f);
            var septumMat = M("septum", 0x73141b, 0.0f, 0.60f, 4, 10f, -1, 0, 0.6f);

            // ---- Отдел 1: желудочки, жировые борозды, перегородка, клапаны, хорды ----
            var gV = Group(root, "01_Ventricles", Vector3.zero, V(0, -0.22f, 0), V(0.55f, -0.45f, 0.4f));
            groups.Add(gV);
            var leftV = Sub(gV.Child("LeftVentricle", V(0.2f, -0.15f, -0.02f), 0, 0, 0.24f), V(0.55f, -0.32f, 0.12f));
            leftV.Add(VentricleGeo(true), myo, Vector3.zero);
            var rightV = Sub(gV.Child("RightVentricle", V(-0.24f, -0.1f, 0.16f), 0, 0, -0.18f), V(-0.55f, -0.28f, 0.28f));
            rightV.Add(VentricleGeo(false), myo, Vector3.zero);

            var fatPaths = new[]
            {
                (pts: Pts(-0.08f, 0.32f, 0.46f, -0.02f, -0.05f, 0.56f, 0.06f, -0.48f, 0.44f, 0.24f, -0.85f, 0.22f), r: 0.072f, dir: V(0, -0.15f, 0.62f)),
                (pts: Pts(-0.52f, 0.22f, 0.32f, -0.15f, 0.30f, 0.46f, 0.28f, 0.28f, 0.38f, 0.56f, 0.14f, 0.05f), r: 0.058f, dir: V(0, 0.25f, 0.62f)),
            };
            int fi = 0;
            foreach (var fp in fatPaths)
            {
                var fs = Sub(gV.Child("FatGroove" + (++fi)), fp.dir);
                fs.AddScaled(MeshKit.Tube(fp.pts, 24, fp.r, 10, false), fat, Vector3.zero, V(1.15f, 1f, 0.45f));
            }

            var inner = gV.Child("InternalValves");
            inner.Add(MeshKit.Box(0.11f, 1.05f, 0.56f), septumMat, V(-0.02f, -0.26f, 0.06f), 0, 0, 0.08f);
            var trab = MeshKit.Cylinder(0.018f, 0.014f, 0.34f, 8);
            for (int t = 0; t < 10; t++)
                inner.Add(trab, arterial, V(t % 2 == 0 ? 0.18f : -0.18f, -0.6f + t * 0.05f, 0.06f + (t % 3 - 1) * 0.12f), 0, 0, t % 2 == 0 ? 0.5f : -0.5f);
            var valves = new[]
            {
                (pos: V(0.22f, 0.26f, -0.02f), r: 0.18f, chords: true),
                (pos: V(-0.22f, 0.22f, 0.12f), r: 0.19f, chords: true),
                (pos: V(0.04f, 0.34f, 0.02f), r: 0.13f, chords: false),
                (pos: V(-0.08f, 0.36f, 0.22f), r: 0.13f, chords: false),
            };
            var chord = MeshKit.Cylinder(0.007f, 0.007f, 0.44f, 6);
            foreach (var vd in valves)
            {
                inner.Add(MeshKit.Torus(vd.r, 0.03f, 14, 28), valve, vd.pos, PI / 2f);
                int cusps = vd.chords ? 2 : 3;
                for (int c = 0; c < cusps; c++)
                {
                    float a = c / (float)cusps * PI * 2f;
                    inner.Add(MeshKit.Circle(vd.r * 0.62f, 12, 0, PI), valve,
                        vd.pos + V(Mathf.Cos(a) * vd.r * 0.25f, 0, Mathf.Sin(a) * vd.r * 0.25f), PI / 2f + 0.25f, 0, a);
                }
                if (vd.chords)
                {
                    for (int c = 0; c < 8; c++)
                    {
                        float a = c / 8f * PI * 2f;
                        inner.Add(chord, valve, vd.pos + V(Mathf.Cos(a) * vd.r * 0.65f, -0.22f, Mathf.Sin(a) * vd.r * 0.65f));
                    }
                    inner.Add(MeshKit.Cone(0.095f, 0.24f, 12), myo, vd.pos + V(0, -0.48f, 0));
                }
            }

            // ---- Сосуд 2: дуга аорты, ветви, артериальная связка, коронарное дерево ----
            var gA = Group(root, "02_AorticArch", Vector3.zero, V(0, 0.62f, 0), V(0.08f, 1.34f, 0));
            groups.Add(gA);
            Vessel(gA, "Aorta", Pts(0.02f, 0.32f, 0.02f, -0.08f, 0.72f, 0.04f, 0.04f, 1.06f, -0.02f, 0.32f, 0.96f, -0.18f, 0.34f, 0.35f, -0.32f, 0.30f, -0.78f, -0.34f), 0.145f, arterial);
            var branches = new[]
            {
                (pts: Pts(-0.06f, 0.98f, 0f, -0.14f, 1.24f, 0.02f, -0.22f, 1.44f, 0f), r: 0.064f),
                (pts: Pts(0.06f, 1.04f, -0.02f, 0.06f, 1.28f, -0.03f, 0.04f, 1.48f, -0.04f), r: 0.05f),
                (pts: Pts(0.19f, 1.01f, -0.09f, 0.24f, 1.24f, -0.12f, 0.30f, 1.42f, -0.14f), r: 0.052f),
            };
            int bi = 0;
            foreach (var b in branches) Sub(Vessel(gA, "Branch" + (++bi), b.pts, b.r, arterial), V(b.pts[0].x * 0.85f, 0.55f, 0));
            gA.Add(MeshKit.Cylinder(0.026f, 0.028f, 0.24f, 10), valve, V(0.08f, 0.88f, 0.08f), 0, 0, 0.25f);
            var cor = new[]
            {
                (Pts(-0.04f, 0.34f, 0.44f, -0.01f, -0.02f, 0.58f, 0.06f, -0.44f, 0.50f, 0.24f, -0.92f, 0.25f), 0.032f, coronary, V(0, 0, 0.82f)),
                (Pts(-0.01f, -0.02f, 0.58f, 0.26f, -0.22f, 0.56f, 0.48f, -0.48f, 0.38f), 0.022f, coronary, V(0.32f, -0.08f, 0.82f)),
                (Pts(0.04f, -0.32f, 0.52f, 0.28f, -0.56f, 0.44f, 0.42f, -0.78f, 0.28f), 0.017f, coronary, V(0.28f, -0.18f, 0.82f)),
                (Pts(0.02f, 0.32f, 0.42f, 0.45f, 0.22f, 0.35f, 0.64f, 0.04f, -0.05f, 0.46f, -0.22f, -0.38f), 0.026f, coronary, V(0.55f, 0.1f, 0.25f)),
                (Pts(0.45f, 0.22f, 0.35f, 0.56f, -0.15f, 0.28f, 0.48f, -0.55f, 0.16f), 0.018f, coronary, V(0.58f, -0.15f, 0.35f)),
                (Pts(-0.12f, 0.32f, 0.42f, -0.50f, 0.06f, 0.44f, -0.52f, -0.34f, 0.32f, -0.18f, -0.74f, 0.26f), 0.028f, coronary, V(-0.48f, 0, 0.72f)),
                (Pts(-0.48f, -0.08f, 0.44f, -0.30f, -0.45f, 0.48f, -0.12f, -0.68f, 0.40f), 0.018f, coronary, V(-0.35f, -0.12f, 0.78f)),
                (Pts(-0.09f, 0.28f, 0.46f, -0.07f, -0.06f, 0.60f, 0.0f, -0.46f, 0.51f, 0.16f, -0.88f, 0.27f), 0.024f, venous, V(-0.12f, -0.1f, 0.90f)),
                (Pts(0.42f, 0.12f, -0.36f, 0.08f, 0.08f, -0.46f, -0.34f, 0.14f, -0.34f), 0.042f, venous, V(0, 0.1f, -0.78f)),
                (Pts(0.06f, 0.06f, -0.46f, 0.08f, -0.42f, -0.42f, 0.22f, -0.85f, -0.18f), 0.022f, venous, V(0, -0.15f, -0.78f)),
            };
            int ci = 0;
            foreach (var c in cor)
            {
                var n = Sub(gA.Child("Coronary" + (++ci)), c.Item4);
                n.Add(MeshKit.Tube(c.Item1, 32, c.Item2, 10, false), c.Item3, Matrix4x4.identity);
            }

            // ---- Отдел 3: предсердия, ушки, полые вены, легочные вены и ствол ----
            var gAt = Group(root, "03_AtriaAndVessels", Vector3.zero, V(0, 0.18f, 0), V(-0.72f, 0.78f, 0.1f));
            groups.Add(gAt);
            Sub(gAt.Child("RightAtrium", V(-0.46f, 0.34f, 0)), V(-0.68f, 0.25f, 0))
                .AddScaled(MeshKit.Sphere(0.42f, 32, 32), venous, Vector3.zero, V(1f, 1.15f, 0.9f));
            Sub(gAt.Child("RightAuricle", V(-0.42f, 0.48f, 0.28f), 0.2f, 0.5f, -0.35f), V(-0.68f, 0.38f, 0.45f)).Add(AuricleGeo(), myo, Vector3.zero);
            Sub(Vessel(gAt, "SuperiorVenaCava", Pts(-0.48f, 0.45f, -0.06f, -0.50f, 0.85f, -0.05f, -0.56f, 1.24f, -0.04f), 0.135f, venous), V(-0.78f, 0.52f, 0));
            Sub(Vessel(gAt, "InferiorVenaCava", Pts(-0.46f, -0.25f, -0.20f, -0.48f, -0.58f, -0.22f, -0.50f, -0.84f, -0.24f), 0.13f, venous), V(-0.72f, -0.55f, -0.2f));
            Sub(gAt.Child("LeftAtrium", V(0.42f, 0.36f, -0.18f)), V(0.68f, 0.25f, -0.28f)).Add(MeshKit.Sphere(0.38f, 32, 32), arterial, Vector3.zero);
            Sub(gAt.Child("LeftAuricle", V(0.46f, 0.44f, 0.18f), 0.1f, -0.5f, 0.3f), V(0.72f, 0.35f, 0.38f))
                .AddScaled(AuricleGeo(), myo, Vector3.zero, V(0.85f, 0.85f, 0.85f));
            var pv = new[]
            {
                Pts(0.52f, 0.48f, -0.18f, 0.84f, 0.52f, -0.22f), Pts(0.52f, 0.30f, -0.20f, 0.84f, 0.26f, -0.26f),
                Pts(0.12f, 0.44f, -0.34f, -0.24f, 0.48f, -0.46f), Pts(0.12f, 0.28f, -0.34f, -0.24f, 0.24f, -0.48f),
            };
            for (int i = 0; i < pv.Length; i++) Sub(Vessel(gAt, "PulmonaryVein" + i, pv[i], 0.056f, arterial), V(i < 2 ? 0.85f : -0.45f, 0.2f, -0.45f));
            var pulm = Sub(gAt.Child("PulmonaryTrunk"), V(-0.18f, 0.42f, 0.75f));
            Vessel(pulm, "Trunk", Pts(-0.14f, 0.22f, 0.34f, -0.08f, 0.56f, 0.32f, 0.06f, 0.78f, 0.22f), 0.125f, venous);
            Vessel(pulm, "RightPA", Pts(0.04f, 0.76f, 0.22f, 0.32f, 0.80f, 0.16f, 0.60f, 0.74f, 0.08f), 0.092f, venous);
            Vessel(pulm, "LeftPA", Pts(0.02f, 0.76f, 0.20f, -0.28f, 0.76f, 0.08f, -0.64f, 0.70f, -0.02f), 0.092f, venous);

            var flow = Group(root, "04_Flow", Vector3.zero, Vector3.zero);
            groups.Add(flow);
            Flow(flow, "arterialBlood", 30, 0xef4444, 0.4f, 1.55f, 0.14f, 1.15f, true, 21);
            Flow(flow, "venousBlood", 25, 0x3b82f6, -0.7f, 0.9f, 0.14f, -0.95f, true, 22);
        }

        // ================= 3. МОЛЕКУЛА H2O =================

        static void BuildMolecule(Transform root, List<MNode> groups)
        {
            var pMat = M("proton", 0xf43f5e, 0.6f, 0.82f, 0, 10f, 0x9f1239, 0.45f);
            var nMat = M("neutron", 0xf59e0b, 0.65f, 0.80f, 0, 10f, 0x92400e, 0.35f);
            var arcMat = M("angleArc", 0xfacc15, 0.2f, 0.7f, 0, 10f, 0xfacc15, 0.9f);

            // ---- Атом 1: кислород ----
            var gO = Group(root, "01_OxygenCore", V(0, 0.28f, 0), V(0, 0.25f, 0), V(0, 0.96f, 0));
            groups.Add(gO);
            var nucleus = Spin(gO.Child("OxygenNucleus"), 0.6f);
            var nucGeo = MeshKit.Sphere(0.105f, 20, 20);
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = Fib(i, 16, 0.18f);
                Sub(nucleus.Child("Nucleon" + i, p), p * 2.4f).Add(nucGeo, i % 2 == 0 ? pMat : nMat, Vector3.zero);
            }
            Cloud(gO, "cloud_O", MeshKit.QuantumCloud(750, "s", 0.85f, 31), P("oxyCloud", 0xfb7185, 0.055f, 0.55f), Vector3.zero);
            var esp = G("oxyEsp", 0xe11d48, 1.0f, 1.8f, 0.10f);
            if (esp != null) Sub(gO.Child("OxygenESP"), V(0, 0.72f, 0)).Add(MeshKit.Sphere(0.68f, 48, 48), esp, Vector3.zero);
            var lobeGeo = MeshKit.OrbitalLobe(1.02f, 0.28f);
            var lobeMat = G("lonePair", 0x38bdf8, 0.9f, 1.6f, 0.12f);
            var dashMat = G("lonePairDash", 0x38bdf8, 1.2f, 1f, 0.8f);
            foreach (int side in new[] { -1, 1 })
            {
                var lobe = Sub(gO.Child(side < 0 ? "LonePairA" : "LonePairB", V(0, 0.18f, 0), side * 0.92f), V(0, 0.88f, side * 0.85f));
                if (lobeMat != null) lobe.Add(lobeGeo, lobeMat, Vector3.zero);
                Cloud(lobe, "cloud_lp", MeshKit.QuantumCloud(160, "py", 0.72f, 40 + side), P("lpCloud", 0x7dd3fc, 0.042f, 0.6f), V(0, 0.28f, 0));
                if (dashMat != null)
                    for (int d = 0; d < 5; d++) lobe.Add(MeshKit.Sphere(0.025f, 8, 8), dashMat, V(0, 1.05f + d * 0.16f, 0));
            }

            // ---- Атом 2: два протона водорода ----
            var gH = Group(root, "02_HydrogenPair", Vector3.zero, Vector3.zero, V(-1.15f, -0.65f, 0.35f));
            groups.Add(gH);
            var hEspMat = G("hEsp", 0x0ea5e9, 1.0f, 1.8f, 0.10f);
            var waveMat = G("hWave", 0x7dd3fc, 1.3f, 1f, 0.9f);
            foreach (var (hx, hy, side) in new[] { (-1.12f, -0.64f, -1f), (1.12f, -0.64f, 1f) })
            {
                var h = gH.Child(side < 0 ? "HydrogenA" : "HydrogenB", V(hx, hy, 0));
                Sub(h, V(side * 0.62f, -0.52f, 0));
                ctx.anim.vibrators.Add((h.t, side));
                h.Add(MeshKit.Sphere(0.135f, 24, 24), pMat, Vector3.zero);
                if (hEspMat != null) Sub(h.Child("ESP"), V(side * 0.42f, -0.42f, 0)).Add(MeshKit.Sphere(0.42f, 36, 36), hEspMat, Vector3.zero);
                Cloud(h, "cloud_H", MeshKit.QuantumCloud(280, "s", 0.52f, side < 0 ? 51 : 52), P("hCloud", 0x38bdf8, 0.048f, 0.6f), Vector3.zero);
                if (waveMat != null) Spin(h.Child("DeBroglie", Vector3.zero, 0, PI / 4f), side * 1.4f).Add(DeBroglie(0.48f, 4, 0.025f), waveMat, Vector3.zero);
            }
            Sub(gH.Child("BondAngle", V(0, 0.25f, 0), 0, 0, -PI / 2f - 0.91f), V(0, -0.85f, 0.35f))
                .Add(MeshKit.Torus(0.72f, 0.014f, 12, 48, 1.82f), arcMat, Vector3.zero);

            // ---- Связь 3: σ-связи O–H ----
            var gB = Group(root, "03_CovalentBonds", Vector3.zero, Vector3.zero, V(0.65f, -0.2f, 0.3f));
            groups.Add(gB);
            var bondMat = G("bond", 0x34d399, 1.0f, 1.5f, 0.18f);
            var bondCore = G("bondCore", 0xa7f3d0, 1.2f, 1f, 0.9f);
            foreach (var (bx, by, rz, side) in new[] { (-0.56f, -0.18f, -0.92f, -1f), (0.56f, -0.18f, 0.92f, 1f) })
            {
                var br = Sub(gB.Child(side < 0 ? "BondA" : "BondB", V(bx, by, 0), 0, 0, rz), V(side * 0.45f, -0.22f, 0.72f));
                if (bondMat != null) br.Add(MeshKit.Cylinder(0.18f, 0.13f, 0.92f, 24), bondMat, Vector3.zero);
                if (bondCore != null) br.Add(MeshKit.Cylinder(0.032f, 0.032f, 1.15f, 16), bondCore, Vector3.zero);
                Cloud(br, "cloud_bond", MeshKit.QuantumCloud(160, "py", 0.52f, side < 0 ? 61 : 62), P("bondCloud", 0x6ee7b7, 0.045f, 0.6f), Vector3.zero);
            }
        }

        // ================= 4. КВАНТОВЫЙ АТОМ =================

        static void BuildAtom(Transform root, List<MNode> groups)
        {
            var pMat = M("atomProton", 0xf43f5e, 0.55f, 0.85f, 0, 10f, 0xbe123c, 0.55f);
            var nMat = M("atomNeutron", 0xf59e0b, 0.65f, 0.82f, 0, 10f, 0xb45309, 0.45f);

            // ---- Центр 1: ядро и глюонное поле ----
            var gN = Group(root, "01_Nucleus", Vector3.zero, Vector3.zero, V(0, 0.52f, 0));
            groups.Add(gN);
            Spin(gN, 0.5f);
            var nucGeo = MeshKit.Sphere(0.115f, 20, 20);
            for (int i = 0; i < 32; i++)
            {
                Vector3 p = Fib(i, 32, i < 12 ? 0.15f : 0.28f);
                Sub(gN.Child("Nucleon" + i, p), p * 3.1f).Add(nucGeo, i % 2 == 0 ? pMat : nMat, Vector3.zero);
            }
            var gluon = G("gluon", 0x38bdf8, 0.9f, 1.4f, 0.22f);
            if (gluon != null) Sub(gN.Child("GluonField"), V(0, 0.95f, 0)).Add(MeshKit.Sphere(0.46f, 32, 32), gluon, Vector3.zero);

            // ---- Облако 2: орбитали 1s, 2p, 3d ----
            var gI = Group(root, "02_InnerShell", Vector3.zero, Vector3.zero, V(-1.12f, 0.55f, 0));
            groups.Add(gI);
            Cloud(gI, "cloud_1s", MeshKit.QuantumCloud(420, "s", 0.65f, 71), P("c1s", 0x38bdf8, 0.048f, 0.6f), Vector3.zero);
            var clouds = new[]
            {
                (name: "2px", type: "px", hex: 0x818cf8, dir: V(0.6f, 0, 0), seed: 72),
                (name: "2py", type: "py", hex: 0x38bdf8, dir: V(0, 0.6f, 0), seed: 73),
                (name: "2pz", type: "pz", hex: 0x2dd4bf, dir: V(0, 0, 0.6f), seed: 74),
            };
            foreach (var c in clouds)
                Cloud(Sub(gI.Child("Orbital" + c.name), c.dir), "cloud_" + c.name, MeshKit.QuantumCloud(360, c.type, 1.38f, c.seed), P("c" + c.name, c.hex, 0.056f, 0.55f), Vector3.zero);
            Cloud(Sub(gI.Child("Orbital3d"), V(0, -0.65f, 0)), "cloud_3d", MeshKit.QuantumCloud(340, "donut", 1.55f, 75), P("c3d", 0xc084fc, 0.052f, 0.55f), Vector3.zero);
            var lobe = MeshKit.OrbitalLobe(1.05f, 0.25f);
            var lobes = new[]
            {
                (rot: V(0, 0, 0), hex: 0x38bdf8, dir: V(0, 0.58f, 0)),
                (rot: V(PI, 0, 0), hex: 0x38bdf8, dir: V(0, -0.58f, 0)),
                (rot: V(0, 0, -PI / 2f), hex: 0x818cf8, dir: V(0.58f, 0, 0)),
                (rot: V(0, 0, PI / 2f), hex: 0x818cf8, dir: V(-0.58f, 0, 0)),
                (rot: V(PI / 2f, 0, 0), hex: 0x2dd4bf, dir: V(0, 0, 0.58f)),
                (rot: V(-PI / 2f, 0, 0), hex: 0x2dd4bf, dir: V(0, 0, -0.58f)),
            };
            int li = 0;
            foreach (var l in lobes)
            {
                var lm = G("pLobe" + l.hex, l.hex, 0.55f, 1.6f, 0.06f);
                if (lm == null) continue;
                Sub(gI.Child("PLobe" + (++li), Vector3.zero, l.rot.x, l.rot.y, l.rot.z), l.dir).Add(lobe, lm, Vector3.zero);
            }

            // ---- Волна 3: стоячие волны де Бройля ----
            var gO = Group(root, "03_ValenceShell", Vector3.zero, Vector3.zero, V(1.28f, 0.92f, 0));
            groups.Add(gO);
            var waves = new[]
            {
                (r: 1.15f, n: 4, amp: 0.055f, hex: 0x38bdf8, rx: PI / 3f, ry: 0f, spd: 1.1f, dir: V(-0.85f, 0.3f, 0)),
                (r: 1.72f, n: 6, amp: 0.072f, hex: 0xc084fc, rx: -PI / 4f, ry: PI / 4f, spd: -0.9f, dir: V(0, -0.7f, 0.85f)),
            };
            int wi = 0;
            foreach (var w in waves)
            {
                var wg = Sub(gO.Child("WaveGroup" + (++wi)), w.dir);
                var wave = Spin(wg.Child("Wave", Vector3.zero, w.rx, w.ry, 0), w.spd);
                var wm = G("wave" + w.hex, w.hex, 1.5f, 1f, 0.9f);
                if (wm != null) wave.Add(DeBroglie(w.r, w.n, w.amp), wm, Vector3.zero);
                var bead = M("bead" + w.hex, 0xffffff, 0.3f, 0.9f, 0, 10f, w.hex, 1.4f);
                for (int t = 0; t < 4; t++)
                {
                    float ta = -t * 0.14f;
                    wave.Add(MeshKit.Sphere(0.115f - t * 0.02f, 16, 16), bead, V(Mathf.Cos(ta) * w.r, Mathf.Sin(ta) * w.r, 0));
                }
            }
        }
    }
}
