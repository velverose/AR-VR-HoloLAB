using System.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace ARLab3D
{
    /// <summary>
    /// Режим просмотра на ПК и в Unity Editor (без AR): выключает AR-компоненты,
    /// ставит студийный фон, контровой свет и подиум под моделью.
    /// </summary>
    public class ARLabDesktopPreview : MonoBehaviour
    {
        public Color background = new Color(0.035f, 0.055f, 0.10f, 1f);

        IEnumerator Start()
        {
            foreach (var bg in FindObjectsByType<ARCameraBackground>(FindObjectsSortMode.None)) bg.enabled = false;
            foreach (var cm in FindObjectsByType<ARCameraManager>(FindObjectsSortMode.None)) cm.enabled = false;
            foreach (var pm in FindObjectsByType<ARPlaneManager>(FindObjectsSortMode.None)) pm.enabled = false;
            foreach (var s in FindObjectsByType<ARSession>(FindObjectsSortMode.None)) s.gameObject.SetActive(false);

            Camera cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background;
            }

            var rim = new GameObject("Rim Light (Desktop)").AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.45f, 0.65f, 1f);
            rim.intensity = 0.9f;
            rim.transform.rotation = Quaternion.Euler(25f, 150f, 0f);

            yield return null;

            var placement = GetComponent<ARDeskPlacementManager>();
            GameObject model = placement != null ? placement.ActiveModel : null;
            if (model != null) BuildPedestal(model);
        }

        void BuildPedestal(GameObject model)
        {
            Shader sh = Shader.Find("ARLab3D/URP_LaserCutaway");
            if (sh == null)
            {
                var r = model.GetComponentInChildren<Renderer>();
                sh = r != null && r.sharedMaterial != null ? r.sharedMaterial.shader : null;
            }
            if (sh == null) return;

            var placement = GetComponent<ARDeskPlacementManager>();
            float s = placement != null ? placement.defaultDeskScale : 0.25f;
            Vector3 basePos = model.transform.position + Vector3.down * (0.82f * s);

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "Desk Pedestal";
            Destroy(disc.GetComponent<Collider>());
            disc.transform.position = basePos;
            disc.transform.localScale = new Vector3(1.6f * s, 0.012f, 1.6f * s);
            disc.GetComponent<Renderer>().sharedMaterial = MakeMat(sh, new Color(0.10f, 0.13f, 0.20f), Color.black, 0.7f);

            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Pedestal Glow";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.position = basePos + Vector3.down * 0.008f;
            ring.transform.localScale = new Vector3(1.7f * s, 0.006f, 1.7f * s);
            ring.GetComponent<Renderer>().sharedMaterial = MakeMat(sh, new Color(0.10f, 0.45f, 0.70f), new Color(0.10f, 0.50f, 0.85f), 0.5f);
        }

        static Material MakeMat(Shader sh, Color col, Color emission, float smooth)
        {
            var m = new Material(sh);
            if (m.HasProperty("_SliceImmune")) m.SetFloat("_SliceImmune", 1f); // подиум не режется лазером
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emission);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.3f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
