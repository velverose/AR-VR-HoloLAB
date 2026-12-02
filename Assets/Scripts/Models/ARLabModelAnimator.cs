using System.Collections.Generic;
using UnityEngine;

namespace ARLab3D.Models
{
    /// <summary>
    /// Анимации, специфичные для моделей веб-прототипа: створки сопла и диски Маха на форсаже,
    /// ИК-колебания атомов водорода, скорость потоков частиц.
    /// </summary>
    public class ARLabModelAnimator : MonoBehaviour
    {
        public ModelExplodeAndEffects ctrl;
        public GameObject machDiamonds;

        public readonly List<(Transform t, float angle)> petals = new List<(Transform, float)>();
        public readonly List<(Transform t, float side)> vibrators = new List<(Transform, float)>();
        public readonly List<(Material m, float speed)> flows = new List<(Material, float)>();

        float petalZ = -0.18f;

        void LateUpdate()
        {
            bool boost = ctrl != null && ctrl.specialBoost;
            float sim = ctrl != null ? ctrl.simSpeed : 1f;
            float dt = Time.deltaTime;

            if (petals.Count > 0)
            {
                float target = boost ? -0.38f : -0.18f;
                petalZ += (target - petalZ) * Mathf.Min(1f, dt * 8f);
                foreach (var p in petals)
                    if (p.t != null) p.t.localRotation = MNode.E(p.angle, 0f, petalZ);
            }

            if (machDiamonds != null)
            {
                if (machDiamonds.activeSelf != boost) machDiamonds.SetActive(boost);
                if (boost) machDiamonds.transform.localScale = new Vector3(1f + Mathf.Sin(Time.time * 45f) * 0.08f, 1f, 1f);
            }

            if (vibrators.Count > 0 && ctrl != null && ctrl.CurrentExplode < 0.05f)
            {
                float amp = (boost ? 0.065f : 0.018f) * sim;
                float freq = boost ? 24f : 9f;
                float offset = Mathf.Sin(Time.time * freq) * amp;
                foreach (var v in vibrators)
                    if (v.t != null) v.t.localPosition += new Vector3(v.side * offset, -offset * 0.6f, 0f);
            }

            foreach (var f in flows)
                if (f.m != null) f.m.SetFloat("_FlowSpeed", f.speed * sim * (boost ? 2.4f : 1f));
        }
    }
}
