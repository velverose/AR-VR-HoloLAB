using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.EventSystems;

namespace ARLab3D
{
    /// <summary>
    /// Привязка 3D-моделей к реальной парте через AR Foundation (ARKit / ARCore / LiDAR).
    /// Также работает в Unity Editor через мышь для мгновенного тестирования без телефона.
    /// </summary>
    public class ARDeskPlacementManager : MonoBehaviour
    {
        [Header("AR Foundation Components")]
        public ARRaycastManager raycastManager;
        public ARPlaneManager planeManager;

        [Header("Educational 3D Prefabs (Engine, Heart, H2O, Atom)")]
        public GameObject[] modelPrefabs;
        public float defaultDeskScale = 0.25f;
        public float minScale = 0.10f;
        public float maxScale = 0.75f;

        [Header("Editor Preview Settings")]
        public bool spawnInEditorOnStart = true;
        public Vector3 editorSpawnOffset = new Vector3(0f, -0.05f, 1.15f);

        [Header("Interaction Settings")]
        public float rotationSpeed = 0.35f;
        public float rotationDamping = 5.0f;

        private GameObject spawnedModel;
        private GameObject anchorObject;
        private int currentModuleIndex = 0;
        private bool isPlacementLocked = false;
        private float rotVelocityY = 0f;
        private float initialPinchDistance = 0f;
        private Vector3 initialScale;
        private Vector3 lastMousePos;
        private bool isMouseDragging = false;
        private static readonly List<ARRaycastHit> hits = new List<ARRaycastHit>();

        public GameObject ActiveModel => spawnedModel;
        public ModelExplodeAndEffects ActiveController =>
            spawnedModel != null ? spawnedModel.GetComponent<ModelExplodeAndEffects>() : null;
        public int CurrentModuleIndex => currentModuleIndex;

        /// <summary>ПК / Unity Editor: AR нет, модель ставится сразу перед камерой и крутится мышью.</summary>
        public static bool IsDesktopPreview => !Application.isMobilePlatform;

        private void Start()
        {
            if (IsDesktopPreview && spawnInEditorOnStart && modelPrefabs != null && modelPrefabs.Length > 0)
            {
                Camera cam = Camera.main;
                Vector3 pos = cam != null ? cam.transform.position + cam.transform.forward * 1.25f + Vector3.up * 0.04f : editorSpawnOffset;
                SpawnCurrentModule(new Pose(pos, Quaternion.Euler(0f, -25f, 0f)));
                isPlacementLocked = true;
            }
        }

        private void Update()
        {
            if (IsDesktopPreview) HandleEditorMouseInput();
            if (Input.touchCount == 0)
            {
                ApplyRotationInertia();
                return;
            }

            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId))
                return;

            if (Input.touchCount == 1)
            {
                Touch touch = Input.GetTouch(0);
                if (spawnedModel == null || !isPlacementLocked)
                {
                    if (touch.phase == TouchPhase.Began)
                        TryPlaceOrMoveOnDesk(touch.position);
                }
                else if (touch.phase == TouchPhase.Moved)
                {
                    float deltaY = -touch.deltaPosition.x * rotationSpeed;
                    spawnedModel.transform.Rotate(0f, deltaY, 0f, Space.World);
                    rotVelocityY = deltaY;
                }
            }
            else if (Input.touchCount == 2 && spawnedModel != null)
            {
                HandlePinchToZoom(Input.GetTouch(0), Input.GetTouch(1));
            }
        }

        private void HandleEditorMouseInput()
        {
            if (spawnedModel == null) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;

            if (Input.GetMouseButtonDown(0))
            {
                isMouseDragging = true;
                lastMousePos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(0))
            {
                isMouseDragging = false;
            }
            else if (isMouseDragging)
            {
                Vector3 delta = Input.mousePosition - lastMousePos;
                float rotY = -delta.x * rotationSpeed;
                spawnedModel.transform.Rotate(0f, rotY, 0f, Space.World);
                rotVelocityY = rotY;
                lastMousePos = Input.mousePosition;
            }

            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float next = Mathf.Clamp(spawnedModel.transform.localScale.x + scroll * 0.02f, minScale, maxScale);
                spawnedModel.transform.localScale = Vector3.one * next;
            }
        }

        private void TryPlaceOrMoveOnDesk(Vector2 screenPos)
        {
            if (raycastManager == null) return;

            if (raycastManager.Raycast(screenPos, hits, TrackableType.PlaneWithinPolygon))
            {
                Pose hitPose = hits[0].pose;

                if (anchorObject != null) Destroy(anchorObject);
                anchorObject = new GameObject("ARDeskAnchor");
                anchorObject.transform.SetPositionAndRotation(hitPose.position, hitPose.rotation);
                anchorObject.AddComponent<ARAnchor>();

                if (spawnedModel == null)
                {
                    SpawnCurrentModule(hitPose);
                }
                else
                {
                    spawnedModel.transform.SetPositionAndRotation(hitPose.position, hitPose.rotation);
                    spawnedModel.transform.SetParent(anchorObject.transform, true);
                }

                isPlacementLocked = true;
            }
        }

        public void SpawnCurrentModule(Pose pose)
        {
            if (modelPrefabs == null || modelPrefabs.Length == 0) return;
            if (spawnedModel != null) Destroy(spawnedModel);

            GameObject prefab = modelPrefabs[Mathf.Clamp(currentModuleIndex, 0, modelPrefabs.Length - 1)];
            spawnedModel = Instantiate(prefab, pose.position, pose.rotation);
            // заменяем упрощенную геометрию префаба на детализированную модель из веб-прототипа
            ARLab3D.Models.ARLabModelFactory.Upgrade(spawnedModel);
            spawnedModel.transform.localScale = Vector3.one * defaultDeskScale;

            if (anchorObject != null)
                spawnedModel.transform.SetParent(anchorObject.transform, true);
        }

        public void SwitchModule(int index)
        {
            if (index < 0 || modelPrefabs == null || index >= modelPrefabs.Length) return;
            currentModuleIndex = index;

            if (spawnedModel != null)
            {
                Pose currentPose = new Pose(spawnedModel.transform.position, spawnedModel.transform.rotation);
                SpawnCurrentModule(currentPose);
            }
        }

        public void UnlockPlacementForReposition() => isPlacementLocked = false;

        public void ResetTransform()
        {
            if (spawnedModel == null) return;
            spawnedModel.transform.localScale = Vector3.one * defaultDeskScale;
            spawnedModel.transform.rotation = Quaternion.Euler(0f, -25f, 0f);
            var ctrl = ActiveController;
            if (ctrl != null) ctrl.ResetState();
        }

        private void HandlePinchToZoom(Touch t0, Touch t1)
        {
            float currentDist = Vector2.Distance(t0.position, t1.position);
            if (t0.phase == TouchPhase.Began || t1.phase == TouchPhase.Began)
            {
                initialPinchDistance = currentDist;
                initialScale = spawnedModel.transform.localScale;
            }
            else if (initialPinchDistance > 0.01f)
            {
                float factor = currentDist / initialPinchDistance;
                float clamped = Mathf.Clamp(initialScale.x * factor, minScale, maxScale);
                spawnedModel.transform.localScale = Vector3.one * clamped;
            }
        }

        private void ApplyRotationInertia()
        {
            if (spawnedModel != null && Mathf.Abs(rotVelocityY) > 0.01f)
            {
                spawnedModel.transform.Rotate(0f, rotVelocityY, 0f, Space.World);
                rotVelocityY = Mathf.Lerp(rotVelocityY, 0f, Time.deltaTime * rotationDamping);
            }
        }
    }
}
