using UnityEngine;
using UnityEngine.UI;

namespace PEGA.Presentation.Actor
{
    /// <summary>Displays a normalized remaining-progress value in world space.</summary>
    [DisallowMultipleComponent]
    public sealed class PegaWorldSpaceProgressBarView : MonoBehaviour
    {
        [SerializeField] private Canvas worldSpaceCanvas;
        [SerializeField] private Image fillImage;

        private void Awake()
        {
            if (worldSpaceCanvas == null)
                worldSpaceCanvas = GetComponent<Canvas>();

            if (fillImage == null)
                fillImage = GetComponentInChildren<Image>(true);
        }

        public void SetVisible(bool visible)
        {
            if (worldSpaceCanvas != null)
                worldSpaceCanvas.enabled = visible;
        }

        public void SetRemainingFraction(float fraction)
        {
            if (fillImage != null)
                fillImage.fillAmount = Mathf.Clamp01(fraction);
        }

        public void FaceCamera(Camera camera)
        {
            if (camera == null)
                return;

            Vector3 directionToCamera = camera.transform.position - transform.position;
            if (directionToCamera.sqrMagnitude <= 0.0001f)
                return;

            transform.rotation = Quaternion.LookRotation(directionToCamera, camera.transform.up);
        }
    }
}