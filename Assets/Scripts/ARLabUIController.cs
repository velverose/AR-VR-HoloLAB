using UnityEngine;
using UnityEngine.UI;

namespace ARLab3D
{
    public class ARLabUIController : MonoBehaviour
    {
        [Header("Core Managers")]
        public ARDeskPlacementManager placementManager;
        public LaserCutawayController cutawayController;
        public ProceduralAudioLab audioLab;

        [Header("UI Elements")]
        public Text statusText;
        public Slider explodeSlider;
        public Slider sliceSlider;
        public GameObject sliceRow;

        private void Start()
        {
            if (explodeSlider != null)
                explodeSlider.onValueChanged.AddListener(OnExplodeChanged);

            if (sliceSlider != null)
                sliceSlider.onValueChanged.AddListener(OnSliceChanged);

            if (sliceRow != null)
                sliceRow.SetActive(false);

            SetStatus("Наведите камеру на парту и нажмите, чтобы поставить 3D-модель");
        }

        public void SelectModule(int index)
        {
            if (placementManager != null) placementManager.SwitchModule(index);
            if (audioLab != null) audioLab.currentMode = (EducationalModuleType)index;

            string[] names = { "Турбореактивный двигатель", "Анатомия сердца", "Молекула H2O", "Квантовый атом" };
            SetStatus("Модуль: " + names[Mathf.Clamp(index, 0, names.Length - 1)]);
        }

        public void OnExplodeChanged(float val)
        {
            var ctrl = placementManager != null ? placementManager.ActiveController : null;
            if (ctrl != null) ctrl.SetExplodeAmount(val);
        }

        public void OnSliceChanged(float val)
        {
            if (cutawayController != null) cutawayController.SetSliceOffset(val);
        }

        public void OnToggleSlice()
        {
            if (cutawayController == null) return;
            cutawayController.ToggleSlice();
            if (sliceRow != null) sliceRow.SetActive(cutawayController.sliceEnabled);
            SetStatus(cutawayController.sliceEnabled ? "Лазерный срез: ВКЛ" : "Лазерный срез: ВЫКЛ");
        }

        public void OnToggleXRay()
        {
            var ctrl = placementManager != null ? placementManager.ActiveController : null;
            if (ctrl != null)
            {
                ctrl.ToggleXRay();
                SetStatus(ctrl.xrayEnabled ? "Режим Рентген: ВКЛ" : "Режим Рентген: ВЫКЛ");
            }
        }

        public void OnToggleDemo()
        {
            var ctrl = placementManager != null ? placementManager.ActiveController : null;
            if (ctrl != null)
            {
                ctrl.autoShowDemo = !ctrl.autoShowDemo;
                SetStatus(ctrl.autoShowDemo ? "Авто-демо запущено" : "Авто-демо остановлено");
            }
        }

        public void OnToggleBoost()
        {
            var ctrl = placementManager != null ? placementManager.ActiveController : null;
            if (ctrl != null)
            {
                ctrl.specialBoost = !ctrl.specialBoost;
                if (audioLab != null) audioLab.boostActive = ctrl.specialBoost;
                SetStatus(ctrl.specialBoost ? "Форсаж / Пульс x2: ВКЛ" : "Обычный режим");
            }
        }

        public void OnToggleAudio()
        {
            if (audioLab != null)
            {
                audioLab.ToggleSound();
                SetStatus(audioLab.soundEnabled ? "Звук: ВКЛ" : "Звук: ВЫКЛ");
            }
        }

        public void OnRepositionOnDesk()
        {
            if (placementManager != null)
            {
                placementManager.UnlockPlacementForReposition();
                SetStatus("Нажмите на новую точку парты для переноса модели");
            }
        }

        public void OnResetAll()
        {
            if (explodeSlider != null) explodeSlider.value = 0f;
            if (cutawayController != null && cutawayController.sliceEnabled) OnToggleSlice();
            if (placementManager != null) placementManager.ResetTransform();
            SetStatus("Сцена сброшена");
        }

        private void SetStatus(string msg)
        {
            if (statusText != null) statusText.text = msg;
        }
    }
}
