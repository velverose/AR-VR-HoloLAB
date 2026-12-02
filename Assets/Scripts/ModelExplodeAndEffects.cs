using System.Collections.Generic;
using UnityEngine;

namespace ARLab3D
{
    public enum EducationalModuleType { Engine, Heart, Molecule, Atom }

    public class ModelExplodeAndEffects : MonoBehaviour
    {
        [Header("Module Settings")]
        public EducationalModuleType moduleType = EducationalModuleType.Engine;
        public float explodeDistanceMultiplier = 0.75f;
        public float smoothSpeed = 8.0f;

        [Header("Animated Sub-Parts")]
        public List<Transform> spinningRotors = new List<Transform>();
        public List<Renderer> xrayTargetRenderers = new List<Renderer>();
        public Material xrayGhostMaterial;

        [Range(0f, 1f)] public float targetExplode = 0f;
        public float simSpeed = 1.0f;
        public bool autoRotate = true;
        public bool autoShowDemo = false;
        public bool specialBoost = false;
        public bool xrayEnabled = false;

        private struct PartOrigin
        {
            public Transform target;
            public Vector3 localStartPos;
            public Vector3 explodeDir;
        }

        private struct SubPart
        {
            public Transform target;
            public Vector3 basePos;
            public Vector3 dir;
        }

        private struct SpinTarget
        {
            public Transform target;
            public float speed;
        }

        private readonly List<PartOrigin> parts = new List<PartOrigin>();
        private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
        private readonly List<SubPart> subParts = new List<SubPart>();
        private readonly List<SpinTarget> spinTargets = new List<SpinTarget>();
        private readonly Dictionary<Transform, Vector3> groupExplodeDirs = new Dictionary<Transform, Vector3>();
        private float currentExplode = 0f;
        private Vector3 baseScale;

        public float CurrentExplode => currentExplode;

        /// <summary>Точное направление разлета узла (в координатах модели), без нормализации.</summary>
        public void SetGroupExplodeDir(Transform group, Vector3 dir) => groupExplodeDirs[group] = dir;

        /// <summary>Мелкая деталь, которая при разборе смещается от своей позиции на dir * explode.</summary>
        public void RegisterSubExplode(Transform t, Vector3 dir) =>
            subParts.Add(new SubPart { target = t, basePos = t.localPosition, dir = dir });

        /// <summary>Вращение детали вокруг оси X родителя; speed — в единицах веб-прототипа (≈110°/с).</summary>
        public void RegisterSpin(Transform t, float speed) =>
            spinTargets.Add(new SpinTarget { target = t, speed = speed });

        private void Start()
        {
            baseScale = transform.localScale;
            CacheSubParts();
            CacheOriginalMaterials();
        }

        private void CacheSubParts()
        {
            parts.Clear();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (groupExplodeDirs.TryGetValue(child, out Vector3 exact))
                {
                    parts.Add(new PartOrigin { target = child, localStartPos = child.localPosition, explodeDir = exact / Mathf.Max(0.0001f, explodeDistanceMultiplier) });
                    continue;
                }
                Vector3 dir = child.localPosition;
                if (dir.sqrMagnitude < 0.02f)
                {
                    float angle = (i / (float)Mathf.Max(1, transform.childCount)) * Mathf.PI * 2f;
                    dir = new Vector3(Mathf.Cos(angle), (i % 2 == 0 ? 0.35f : -0.25f), Mathf.Sin(angle));
                }
                parts.Add(new PartOrigin
                {
                    target = child,
                    localStartPos = child.localPosition,
                    explodeDir = dir.normalized
                });
            }
        }

        private void CacheOriginalMaterials()
        {
            originalMaterials.Clear();
            if (xrayTargetRenderers == null || xrayTargetRenderers.Count == 0)
            {
                xrayTargetRenderers = new List<Renderer>(GetComponentsInChildren<Renderer>());
            }
            foreach (var r in xrayTargetRenderers)
            {
                if (r != null && !originalMaterials.ContainsKey(r))
                    originalMaterials[r] = r.sharedMaterials;
            }
        }

        private void Update()
        {
            if (autoShowDemo)
            {
                targetExplode = (Mathf.Sin(Time.time * 0.65f) + 1f) * 0.48f;
            }

            currentExplode = Mathf.Lerp(currentExplode, targetExplode, Time.deltaTime * smoothSpeed);

            foreach (var p in parts)
            {
                if (p.target != null)
                    p.target.localPosition = p.localStartPos + p.explodeDir * (currentExplode * explodeDistanceMultiplier);
            }

            if (autoRotate)
            {
                transform.Rotate(0f, 16f * simSpeed * Time.deltaTime, 0f, Space.Self);
            }

            float boostMult = specialBoost ? 2.4f : 1.0f;
            for (int i = 0; i < spinningRotors.Count; i++)
            {
                if (spinningRotors[i] != null)
                {
                    float dir = (i % 2 == 0) ? 1f : -1f;
                    spinningRotors[i].Rotate(220f * simSpeed * boostMult * dir * Time.deltaTime, 0f, 0f, Space.Self);
                }
            }

            foreach (var s in subParts)
            {
                if (s.target != null)
                    s.target.localPosition = s.basePos + s.dir * currentExplode;
            }

            foreach (var s in spinTargets)
            {
                if (s.target == null) continue;
                float deg = 110f * s.speed * simSpeed * boostMult * Time.deltaTime;
                s.target.localRotation = Quaternion.AngleAxis(deg, Vector3.right) * s.target.localRotation;
            }

            if (moduleType == EducationalModuleType.Heart)
            {
                float bpm = 72f * simSpeed * (specialBoost ? 1.72f : 1.0f);
                float phase = (Time.time * (bpm / 60f)) % 1.0f;
                float pulse = 1.0f;
                if (phase < 0.12f) pulse = 1.0f + Mathf.Sin((phase / 0.12f) * Mathf.PI) * 0.085f;
                else if (phase > 0.18f && phase < 0.30f) pulse = 1.0f + Mathf.Sin(((phase - 0.18f) / 0.12f) * Mathf.PI) * 0.045f;
                transform.localScale = baseScale * pulse;
            }
        }

        public void SetExplodeAmount(float value)
        {
            autoShowDemo = false;
            targetExplode = Mathf.Clamp01(value);
        }

        public void ToggleXRay()
        {
            xrayEnabled = !xrayEnabled;
            if (xrayGhostMaterial == null)
            {
                // Настоящий «рентген»: светящийся контур через френель (шейдер лежит в Resources и всегда попадает в билд).
                Shader glow = Shader.Find("ARLab3D/Glow");
                if (glow != null)
                {
                    xrayGhostMaterial = new Material(glow);
                    xrayGhostMaterial.SetColor("_Color", new Color(0.22f, 0.70f, 1.0f));
                    xrayGhostMaterial.SetFloat("_Intensity", 0.9f);
                    xrayGhostMaterial.SetFloat("_FresnelPower", 2.2f);
                    xrayGhostMaterial.SetFloat("_Core", 0.06f);
                }
            }
            if (xrayGhostMaterial == null)
            {
                // В сборке Shader.Find находит только шейдеры, попавшие в билд, поэтому берем шейдер самой модели.
                Shader sh = null;
                foreach (var r in xrayTargetRenderers)
                    if (r != null && r.sharedMaterial != null) { sh = r.sharedMaterial.shader; break; }
                if (sh == null) sh = Shader.Find("ARLab3D/URP_LaserCutaway");
                if (sh == null) return;
                xrayGhostMaterial = new Material(sh);
                Color ghost = new Color(0.10f, 0.45f, 0.70f, 1f);
                if (xrayGhostMaterial.HasProperty("_BaseColor")) xrayGhostMaterial.SetColor("_BaseColor", ghost);
                if (xrayGhostMaterial.HasProperty("_EmissionColor")) xrayGhostMaterial.SetColor("_EmissionColor", new Color(0.05f, 0.30f, 0.50f));
                if (xrayGhostMaterial.HasProperty("_Smoothness")) xrayGhostMaterial.SetFloat("_Smoothness", 0.95f);
            }

            foreach (var r in xrayTargetRenderers)
            {
                if (r == null) continue;
                if (xrayEnabled)
                {
                    Material[] ghosts = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ghosts.Length; i++) ghosts[i] = xrayGhostMaterial;
                    r.sharedMaterials = ghosts;
                }
                else if (originalMaterials.TryGetValue(r, out var orig))
                {
                    r.sharedMaterials = orig;
                }
            }
        }

        public void ResetState()
        {
            targetExplode = 0f;
            autoShowDemo = false;
            specialBoost = false;
            if (xrayEnabled) ToggleXRay();
        }
    }
}
