using UnityEngine;

namespace ARLab3D
{
    public class LaserCutawayController : MonoBehaviour
    {
        public ARDeskPlacementManager placementManager;
        public bool sliceEnabled = false;
        [Range(-0.5f, 0.5f)] public float sliceOffsetZ = 0.05f;

        private static readonly int SliceEnabledID = Shader.PropertyToID("_SliceEnabled");
        private static readonly int SlicePlaneID = Shader.PropertyToID("_SlicePlane");

        private void Update()
        {
            Shader.SetGlobalFloat(SliceEnabledID, sliceEnabled ? 1.0f : 0.0f);
            if (!sliceEnabled) return;

            Vector3 center = placementManager != null && placementManager.ActiveModel != null
                ? placementManager.ActiveModel.transform.position
                : Vector3.zero;

            Camera cam = Camera.main;
            // остается часть модели ЗА плоскостью, ближняя к камере срезается — так видно внутренние полости
            Vector3 normal = cam != null ? cam.transform.forward : Vector3.forward;
            Vector3 planePoint = center + normal * (sliceOffsetZ - 0.06f);
            float dist = Vector3.Dot(normal, planePoint);
            Shader.SetGlobalVector(SlicePlaneID, new Vector4(normal.x, normal.y, normal.z, dist));
        }

        public void ToggleSlice() => sliceEnabled = !sliceEnabled;
        public void SetSliceOffset(float value) => sliceOffsetZ = value;
    }
}
