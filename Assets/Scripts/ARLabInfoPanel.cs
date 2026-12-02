using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ARLab3D
{
    /// <summary>
    /// Учебная панель поверх AR: карточка модуля и узла, 3 пронумерованные 3D-метки на модели,
    /// кнопки узлов и мини-тест. Весь интерфейс строится кодом, сцену пересобирать не нужно.
    /// </summary>
    public class ARLabInfoPanel : MonoBehaviour
    {
        public ARDeskPlacementManager placementManager;
        public ARLabUIController uiController;

        static readonly Color Accent = new Color(0.22f, 0.74f, 0.97f, 1f);
        static readonly Color AccentSoft = new Color(0.49f, 0.82f, 0.99f, 1f);
        static readonly Color Metric = new Color(0.98f, 0.62f, 0.20f, 1f);
        static readonly Color PanelBg = new Color(0.03f, 0.06f, 0.12f, 0.86f);
        static readonly Color ButtonBg = new Color(0.10f, 0.16f, 0.27f, 0.92f);
        static readonly Color Good = new Color(0.13f, 0.62f, 0.38f, 0.95f);
        static readonly Color Bad = new Color(0.78f, 0.22f, 0.28f, 0.95f);

        Font font;
        Sprite circle;

        RectTransform card, partsRow, quizRect;
        Text titleText, subjectText, partNameText, descText, metricText;
        readonly List<Image> partButtonImages = new List<Image>();
        readonly List<Text> partButtonLabels = new List<Text>();

        GameObject quizPanel;
        Text quizQuestion, quizFeedback;
        readonly List<Button> quizButtons = new List<Button>();
        readonly List<Text> quizButtonLabels = new List<Text>();
        int[] quizOrder = { 0, 1, 2 };

        readonly List<RectTransform> pins = new List<RectTransform>();
        readonly List<Image> pinInner = new List<Image>();
        readonly List<Text> pinNumbers = new List<Text>();
        readonly List<GameObject> pinLabels = new List<GameObject>();
        readonly List<Text> pinLabelTexts = new List<Text>();

        int shownModule = -1;
        int selectedPart = 0;
        GameObject trackedModel;
        Transform[] groups = new Transform[0];
        Vector3[] groupBaseScales = new Vector3[0];
        Renderer[][] groupRenderers = new Renderer[0][];
        Transform[] groupAnchors = new Transform[0];
        int layoutMode = -1;

        public int SelectedPart => selectedPart;

        IEnumerator Start()
        {
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            circle = CreateCircleSprite(64);
            BuildUI();
            ApplyLayout(true);
            yield return null;
            yield return null;
            if (ARDeskPlacementManager.IsDesktopPreview && uiController != null && uiController.statusText != null)
                uiController.statusText.text = "Тяните мышью — вращение, колесо — масштаб, цифры на модели — узлы";
        }

        // ---------- UI construction ----------

        void BuildUI()
        {
            Transform root = transform;

            for (int i = 0; i < 3; i++) BuildPin(root, i);

            card = Panel(root, "InfoCard", PanelBg);
            titleText = Label(card, "Title", "", 30, Color.white, TextAnchor.UpperLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.96f), 16);
            subjectText = Label(card, "Subject", "", 20, AccentSoft, TextAnchor.MiddleLeft, FontStyle.Normal,
                new Vector2(0.04f, 0.61f), new Vector2(0.96f, 0.72f), 12);
            partNameText = Label(card, "PartName", "", 23, Accent, TextAnchor.MiddleLeft, FontStyle.Bold,
                new Vector2(0.04f, 0.45f), new Vector2(0.70f, 0.61f), 13);
            metricText = Label(card, "Metric", "", 23, Metric, TextAnchor.MiddleRight, FontStyle.Bold,
                new Vector2(0.70f, 0.45f), new Vector2(0.96f, 0.61f), 13);
            descText = Label(card, "Desc", "", 20, new Color(0.86f, 0.90f, 0.96f), TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.45f), 11);

            partsRow = Panel(root, "PartsRow", new Color(0, 0, 0, 0));
            var hl = partsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8; hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
            hl.childControlWidth = true; hl.childControlHeight = true;
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                Button b = MakeButton(partsRow, (i + 1).ToString(), ButtonBg, out Text t);
                b.onClick.AddListener(() => SelectPart(idx));
                partButtonImages.Add(b.GetComponent<Image>());
                partButtonLabels.Add(t);
            }
            Button quizBtn = MakeButton(partsRow, "Тест ?", new Color(0.42f, 0.22f, 0.68f, 0.92f), out _);
            quizBtn.onClick.AddListener(ToggleQuiz);

            BuildQuiz(root);
        }

        void BuildPin(Transform root, int i)
        {
            var go = new GameObject("Pin_" + (i + 1), typeof(RectTransform));
            go.transform.SetParent(root, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(54, 54);
            var outer = go.AddComponent<Image>();
            outer.sprite = circle; outer.color = Accent;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = outer;
            int idx = i;
            btn.onClick.AddListener(() => SelectPart(idx));

            var innerGo = new GameObject("Inner", typeof(RectTransform));
            innerGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)innerGo.transform;
            irt.anchorMin = new Vector2(0.12f, 0.12f); irt.anchorMax = new Vector2(0.88f, 0.88f);
            irt.offsetMin = irt.offsetMax = Vector2.zero;
            var inner = innerGo.AddComponent<Image>();
            inner.sprite = circle; inner.color = new Color(0.03f, 0.06f, 0.12f, 0.95f);
            inner.raycastTarget = false;

            Text num = Label(rt, "Num", (i + 1).ToString(), 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold,
                Vector2.zero, Vector2.one, 10);

            var label = Panel(rt, "Label", PanelBg);
            label.anchorMin = label.anchorMax = new Vector2(1f, 0.5f);
            label.pivot = new Vector2(0f, 0.5f);
            label.anchoredPosition = new Vector2(10f, 0f);
            label.sizeDelta = new Vector2(170f, 40f);
            label.GetComponent<Image>().raycastTarget = false;
            Text lt = Label(label, "Text", "", 20, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.05f, 0f), new Vector2(0.95f, 1f), 10);

            pins.Add(rt); pinInner.Add(inner); pinNumbers.Add(num);
            pinLabels.Add(label.gameObject); pinLabelTexts.Add(lt);
            go.SetActive(false);
        }

        void BuildQuiz(Transform root)
        {
            quizRect = Panel(root, "QuizPanel", new Color(0.02f, 0.04f, 0.09f, 0.96f));
            quizPanel = quizRect.gameObject;
            Label(quizRect, "Header", "Мини-тест", 26, AccentSoft, TextAnchor.UpperLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.88f), new Vector2(0.80f, 0.97f), 14);
            Button close = MakeButton(quizRect, "×", ButtonBg, out _);
            var crt = (RectTransform)close.transform;
            crt.anchorMin = new Vector2(0.86f, 0.87f); crt.anchorMax = new Vector2(0.97f, 0.97f);
            crt.offsetMin = crt.offsetMax = Vector2.zero;
            close.onClick.AddListener(() => quizPanel.SetActive(false));

            quizQuestion = Label(quizRect, "Question", "", 26, Color.white, TextAnchor.UpperLeft, FontStyle.Bold,
                new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.86f), 14);
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                Button b = MakeButton(quizRect, "", ButtonBg, out Text t);
                var brt = (RectTransform)b.transform;
                float top = 0.63f - i * 0.15f;
                brt.anchorMin = new Vector2(0.05f, top - 0.13f); brt.anchorMax = new Vector2(0.95f, top);
                brt.offsetMin = brt.offsetMax = Vector2.zero;
                b.onClick.AddListener(() => OnQuizOption(k));
                quizButtons.Add(b); quizButtonLabels.Add(t);
            }
            quizFeedback = Label(quizRect, "Feedback", "", 21, Color.white, TextAnchor.UpperLeft, FontStyle.Normal,
                new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.17f), 11);
            quizPanel.SetActive(false);
        }

        void ApplyLayout(bool force)
        {
            int mode = Screen.width > Screen.height ? 1 : 0;
            if (!force && mode == layoutMode) return;
            layoutMode = mode;
            if (mode == 0) // телефон, портрет
            {
                SetAnchors(card, 0.04f, 0.685f, 0.96f, 0.845f);
                SetAnchors(partsRow, 0.04f, 0.222f, 0.96f, 0.272f);
                SetAnchors(quizRect, 0.05f, 0.29f, 0.95f, 0.67f);
            }
            else // ПК, альбом
            {
                SetAnchors(card, 0.015f, 0.30f, 0.31f, 0.845f);
                SetAnchors(partsRow, 0.015f, 0.225f, 0.31f, 0.29f);
                SetAnchors(quizRect, 0.33f, 0.24f, 0.70f, 0.84f);
            }
        }

        // ---------- Runtime ----------

        void Update()
        {
            if (card == null) return;
            ApplyLayout(false);
            if (placementManager == null) return;

            if (placementManager.CurrentModuleIndex != shownModule)
                ShowModule(placementManager.CurrentModuleIndex);

            if (placementManager.ActiveModel != trackedModel)
                BindModel(placementManager.ActiveModel);

            UpdatePins();

            if (selectedPart < groups.Length && groups[selectedPart] != null)
            {
                float pulse = 1f + 0.06f * (0.5f + 0.5f * Mathf.Sin(Time.time * 5f));
                groups[selectedPart].localScale = groupBaseScales[selectedPart] * pulse;
            }
        }

        void BindModel(GameObject model)
        {
            RestoreGroupScale();
            trackedModel = model;
            if (model == null) { groups = new Transform[0]; return; }

            int n = Mathf.Min(3, model.transform.childCount);
            groups = new Transform[n];
            groupBaseScales = new Vector3[n];
            groupRenderers = new Renderer[n][];
            groupAnchors = new Transform[n];
            for (int i = 0; i < n; i++)
            {
                groups[i] = model.transform.GetChild(i);
                groupBaseScales[i] = groups[i].localScale;
                groupRenderers[i] = groups[i].GetComponentsInChildren<Renderer>();
                groupAnchors[i] = groups[i].Find("PinAnchor");
            }

            var ctrl = model.GetComponent<ModelExplodeAndEffects>();
            if (ctrl != null && uiController != null && uiController.explodeSlider != null && uiController.explodeSlider.value > 0.001f)
                ctrl.SetExplodeAmount(uiController.explodeSlider.value);
        }

        Canvas rootCanvas;

        void UpdatePins()
        {
            Camera cam = Camera.main;
            if (rootCanvas == null) rootCanvas = GetComponentInParent<Canvas>();
            float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
            for (int i = 0; i < pins.Count; i++)
            {
                bool ok = cam != null && i < groups.Length && groups[i] != null &&
                          (groupRenderers[i].Length > 0 || (i < groupAnchors.Length && groupAnchors[i] != null));
                if (ok)
                {
                    Vector3 world;
                    if (i < groupAnchors.Length && groupAnchors[i] != null) world = groupAnchors[i].position;
                    else
                    {
                        Bounds b = groupRenderers[i][0].bounds;
                        for (int r = 1; r < groupRenderers[i].Length; r++) b.Encapsulate(groupRenderers[i][r].bounds);
                        world = b.center + Vector3.up * b.extents.y * 0.35f;
                    }
                    Vector3 sp = cam.WorldToScreenPoint(world);
                    ok = sp.z > 0f;
                    if (ok)
                    {
                        // если метки совпали на экране (центры узлов рядом) — раздвигаем их
                        Vector2 p = new Vector2(sp.x, sp.y);
                        for (int j = 0; j < i; j++)
                        {
                            if (!pins[j].gameObject.activeSelf) continue;
                            Vector2 q = pins[j].position;
                            if (Vector2.Distance(p, q) < 50f * scale) p = q + new Vector2(0f, -60f * scale);
                        }
                        pins[i].position = new Vector3(p.x, p.y, 0f);
                    }
                }
                if (pins[i].gameObject.activeSelf != ok) pins[i].gameObject.SetActive(ok);
            }
        }

        void RestoreGroupScale()
        {
            if (selectedPart < groups.Length && groups[selectedPart] != null)
                groups[selectedPart].localScale = groupBaseScales[selectedPart];
        }

        public void ShowModule(int index)
        {
            var mods = ARLabContent.Modules;
            index = Mathf.Clamp(index, 0, mods.Length - 1);
            shownModule = index;
            var m = mods[index];
            titleText.text = m.title;
            subjectText.text = m.subject;
            for (int i = 0; i < partButtonLabels.Count && i < m.parts.Length; i++)
                partButtonLabels[i].text = m.parts[i].badge;
            for (int i = 0; i < pinLabelTexts.Count && i < m.parts.Length; i++)
                pinLabelTexts[i].text = m.parts[i].badge;
            if (quizPanel != null) quizPanel.SetActive(false);
            SelectPart(0);
        }

        public void SelectPart(int index)
        {
            var m = ARLabContent.Modules[Mathf.Clamp(shownModule < 0 ? 0 : shownModule, 0, ARLabContent.Modules.Length - 1)];
            index = Mathf.Clamp(index, 0, m.parts.Length - 1);
            RestoreGroupScale();
            selectedPart = index;

            var p = m.parts[index];
            partNameText.text = (index + 1) + ". " + p.name;
            metricText.text = p.metric;
            descText.text = p.desc;

            // выбранная метка рисуется поверх остальных, чтобы ее подпись не перекрывалась
            int topPin = 0;
            foreach (var pin in pins) topPin = Mathf.Max(topPin, pin.GetSiblingIndex());
            if (index < pins.Count) pins[index].SetSiblingIndex(topPin);

            for (int i = 0; i < pins.Count; i++)
            {
                bool sel = i == index;
                pinInner[i].color = sel ? Accent : new Color(0.03f, 0.06f, 0.12f, 0.95f);
                pinNumbers[i].color = sel ? new Color(0.02f, 0.05f, 0.10f) : Color.white;
                pinLabels[i].SetActive(sel);
            }
            for (int i = 0; i < partButtonImages.Count; i++)
            {
                partButtonImages[i].color = i == index ? new Color(0.14f, 0.52f, 0.88f, 0.95f) : ButtonBg;
            }
        }

        public void ToggleQuiz()
        {
            if (quizPanel.activeSelf) { quizPanel.SetActive(false); return; }
            OpenQuiz();
        }

        public void OpenQuiz()
        {
            var q = ARLabContent.Modules[Mathf.Max(0, shownModule)].quiz;
            quizQuestion.text = q.question;
            // перемешиваем варианты, чтобы правильный не был всегда первым
            for (int i = quizOrder.Length - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (quizOrder[i], quizOrder[j]) = (quizOrder[j], quizOrder[i]);
            }
            for (int i = 0; i < quizButtons.Count; i++)
            {
                quizButtonLabels[i].text = q.options[quizOrder[i]];
                quizButtons[i].GetComponent<Image>().color = ButtonBg;
                quizButtons[i].interactable = true;
            }
            quizFeedback.text = "Выберите один ответ";
            quizFeedback.color = new Color(0.70f, 0.76f, 0.86f);
            quizPanel.SetActive(true);
        }

        void OnQuizOption(int buttonIndex)
        {
            var q = ARLabContent.Modules[Mathf.Max(0, shownModule)].quiz;
            bool correct = quizOrder[buttonIndex] == q.correctIndex;
            quizButtons[buttonIndex].GetComponent<Image>().color = correct ? Good : Bad;
            if (correct)
            {
                quizFeedback.text = q.explanation;
                quizFeedback.color = new Color(0.55f, 0.93f, 0.70f);
                foreach (var b in quizButtons) b.interactable = false;
                quizButtons[buttonIndex].interactable = true;
            }
            else
            {
                quizFeedback.text = "Не совсем. Попробуйте другой вариант!";
                quizFeedback.color = new Color(0.98f, 0.60f, 0.62f);
            }
        }

        // ---------- helpers ----------

        static void SetAnchors(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            rt.anchorMin = new Vector2(x0, y0); rt.anchorMax = new Vector2(x1, y1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        RectTransform Panel(Transform parent, string name, Color col)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.AddComponent<Image>();
            img.color = col;
            return rt;
        }

        Text Label(Transform parent, string name, string txt, int size, Color col, TextAnchor align, FontStyle style,
            Vector2 aMin, Vector2 aMax, int minSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = go.AddComponent<Text>();
            t.font = font; t.text = txt; t.fontSize = size; t.color = col;
            t.alignment = align; t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = minSize; t.resizeTextMaxSize = size;
            t.raycastTarget = false;
            return t;
        }

        Button MakeButton(Transform parent, string label, Color bg, out Text text)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            text = Label(go.transform, "Label", label, 24, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.95f), 12);
            return btn;
        }

        public static Sprite CreateCircleSprite(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            float r = size * 0.5f;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    float a = Mathf.Clamp01(r - d);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
