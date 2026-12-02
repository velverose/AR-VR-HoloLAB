using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ARLab3D
{
    /// <summary>Подключает учебную панель и ПК-режим к уже собранной сцене ARLabMain.</summary>
    public static class ARLabBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            var ui = Object.FindFirstObjectByType<ARLabUIController>();
            if (ui == null) return;

            FixLegacyLayout(ui);
            TuneRendering();

            if (ui.GetComponent<ARLabInfoPanel>() == null)
            {
                var panel = ui.gameObject.AddComponent<ARLabInfoPanel>();
                panel.uiController = ui;
                panel.placementManager = ui.placementManager;
            }

            if (ARDeskPlacementManager.IsDesktopPreview && ui.placementManager != null &&
                ui.placementManager.GetComponent<ARLabDesktopPreview>() == null)
            {
                // на экране ПК модель крупнее, чем на парте в AR
                var pm = ui.placementManager;
                pm.defaultDeskScale = Screen.width > Screen.height ? 0.40f : 0.26f;
                pm.minScale = 0.12f;
                pm.maxScale = 1.2f;
                ui.placementManager.gameObject.AddComponent<ARLabDesktopPreview>();
            }

            ARLabAutoShot.TryAttach(ui.gameObject);
        }

        /// <summary>Модели настольного размера: короткая дистанция теней = четкие тени, сглаживание краев.</summary>
        static void TuneRendering()
        {
            var urp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.shadowDistance = 6f;
                urp.shadowCascadeCount = 1;
                urp.msaaSampleCount = ARDeskPlacementManager.IsDesktopPreview ? 4 : 2;
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.85f;
                l.shadowBias = 0.02f;
                l.shadowNormalBias = 0.2f;
            }
        }

        /// <summary>
        /// Чинит раскладку интерфейса, собранного генератором сцены: растягивает кнопки по панелям,
        /// растягивает строку статуса и дорисовывает ползункам заливку и круглую ручку.
        /// </summary>
        static void FixLegacyLayout(ARLabUIController ui)
        {
            foreach (var lg in ui.GetComponentsInChildren<HorizontalOrVerticalLayoutGroup>(true))
            {
                lg.childControlWidth = true;
                lg.childControlHeight = true;
                if (lg is HorizontalLayoutGroup && lg.GetComponentInChildren<UnityEngine.UI.Slider>(true) != null)
                    lg.childForceExpandWidth = false;

                if (lg is VerticalLayoutGroup)
                {
                    // строка кнопок получает больше высоты, чем строки ползунков
                    lg.childForceExpandHeight = false;
                    foreach (Transform row in lg.transform)
                    {
                        var le = row.GetComponent<LayoutElement>();
                        if (le == null) le = row.gameObject.AddComponent<LayoutElement>();
                        bool isButtons = row.GetComponentInChildren<UnityEngine.UI.Slider>(true) == null;
                        le.minHeight = isButtons ? 44f : 30f;
                        le.flexibleHeight = isButtons ? 1.5f : 1f;
                    }
                }
            }

            foreach (var btn in ui.GetComponentsInChildren<Button>(true))
            {
                var t = btn.GetComponentInChildren<Text>(true);
                if (t == null) continue;
                t.resizeTextForBestFit = true;
                t.resizeTextMinSize = 10;
                t.resizeTextMaxSize = t.fontSize;
            }

            if (ui.statusText != null)
            {
                var rt = ui.statusText.rectTransform;
                rt.anchorMin = new Vector2(0.03f, 0f); rt.anchorMax = new Vector2(0.97f, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                ui.statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
                ui.statusText.resizeTextForBestFit = true;
                ui.statusText.resizeTextMinSize = 12;
                ui.statusText.resizeTextMaxSize = ui.statusText.fontSize;
            }

            Sprite circle = ARLabInfoPanel.CreateCircleSprite(64);
            foreach (var s in ui.GetComponentsInChildren<UnityEngine.UI.Slider>(true)) FixSlider(s, circle);
        }

        static void FixSlider(UnityEngine.UI.Slider s, Sprite circle)
        {
            var bg = s.transform.Find("Background") as RectTransform;
            if (bg != null)
            {
                bg.anchorMin = new Vector2(0f, 0.40f); bg.anchorMax = new Vector2(1f, 0.60f);
                bg.offsetMin = bg.offsetMax = Vector2.zero;
            }

            if (s.fillRect == null)
            {
                var area = new GameObject("Fill Area", typeof(RectTransform));
                area.transform.SetParent(s.transform, false);
                area.transform.SetSiblingIndex(bg != null ? bg.GetSiblingIndex() + 1 : 0);
                var art = (RectTransform)area.transform;
                art.anchorMin = new Vector2(0f, 0.40f); art.anchorMax = new Vector2(1f, 0.60f);
                art.offsetMin = art.offsetMax = Vector2.zero;

                var fill = new GameObject("Fill", typeof(RectTransform));
                fill.transform.SetParent(area.transform, false);
                var frt = (RectTransform)fill.transform;
                frt.offsetMin = frt.offsetMax = Vector2.zero;
                var img = fill.AddComponent<Image>();
                img.color = new Color(0.22f, 0.74f, 0.97f, 0.85f);
                img.raycastTarget = false;
                s.fillRect = frt;
            }

            if (s.handleRect != null)
            {
                var areaRt = s.handleRect.parent as RectTransform;
                if (areaRt != null)
                {
                    // Slider растягивает ручку на всю высоту контейнера, поэтому сам контейнер делаем высотой 40
                    areaRt.anchorMin = new Vector2(0f, 0.5f); areaRt.anchorMax = new Vector2(1f, 0.5f);
                    areaRt.offsetMin = new Vector2(20f, -20f); areaRt.offsetMax = new Vector2(-20f, 20f);
                }
                s.handleRect.sizeDelta = new Vector2(40f, 0f);
                var himg = s.handleRect.GetComponent<Image>();
                if (himg != null) himg.sprite = circle;
            }
            s.value = s.value;
        }
    }

    /// <summary>
    /// Автоскриншот для проверки сборки: запускается только с аргументом -arlabShot путь.png
    /// (доп. аргументы: -arlabModule N, -arlabPart N, -arlabExplode 0..1, -arlabQuiz, -arlabXray, -arlabSlice).
    /// </summary>
    public class ARLabAutoShot : MonoBehaviour
    {
        string path;
        int module = -1, part = -1;
        float explode = -1f;
        bool quiz, xray, slice, boost;

        public static void TryAttach(GameObject host)
        {
            var args = System.Environment.GetCommandLineArgs();
            string shot = null;
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-arlabShot") shot = args[i + 1];
            if (string.IsNullOrEmpty(shot)) return;

            var s = host.AddComponent<ARLabAutoShot>();
            s.path = shot;
            for (int i = 0; i < args.Length; i++)
            {
                string next = i + 1 < args.Length ? args[i + 1] : "";
                switch (args[i])
                {
                    case "-arlabModule": int.TryParse(next, out s.module); break;
                    case "-arlabPart": int.TryParse(next, out s.part); break;
                    case "-arlabExplode": float.TryParse(next, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out s.explode); break;
                    case "-arlabQuiz": s.quiz = true; break;
                    case "-arlabXray": s.xray = true; break;
                    case "-arlabSlice": s.slice = true; break;
                    case "-arlabBoost": s.boost = true; break;
                }
            }
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            var ui = GetComponent<ARLabUIController>();
            var info = GetComponent<ARLabInfoPanel>();
            if (module >= 0 && ui != null) ui.SelectModule(module);
            yield return new WaitForSeconds(0.6f);
            if (part >= 0 && info != null) info.SelectPart(part);
            if (explode >= 0f && ui != null && ui.explodeSlider != null) ui.explodeSlider.value = explode;
            if (xray && ui != null) ui.OnToggleXRay();
            if (slice && ui != null) ui.OnToggleSlice();
            if (boost && ui != null) ui.OnToggleBoost();
            if (quiz && info != null) info.OpenQuiz();
            yield return new WaitForSeconds(1.5f);
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSeconds(1.0f);
            Application.Quit();
        }
    }
}
