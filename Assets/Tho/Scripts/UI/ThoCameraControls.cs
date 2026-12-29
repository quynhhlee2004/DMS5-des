using Mediapipe.Unity;
using Mediapipe.Unity.Sample;
using Mediapipe.Unity.Sample.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DMS5.Tho
{
    /// <summary>Thọ-only view of the existing MediaPipe screen texture and settings modals.</summary>
    public sealed class ThoCameraControls : MonoBehaviour
    {
        [SerializeField] private RawImage mediaPipeScreenImage;
        [SerializeField] private RawImage previewImage;
        [Header("Editable layout")]
        [SerializeField] private RectTransform previewFrame;
        [SerializeField] private RectTransform previewBounds;
        [SerializeField] private RectTransform leftStone;
        [SerializeField] private RectTransform rightStone;
        [SerializeField] private Vector2 previewDimensions = new Vector2(900f, 650f);
        [SerializeField] private RectTransform skeletonBounds;
        [SerializeField] private ThoLiveSkeletonGraphic playerOneSkeleton;
        [SerializeField] private ThoLiveSkeletonGraphic playerTwoSkeleton;
        [SerializeField] private ModalButton imageSourceSettings;
        [SerializeField] private ModalButton poseLandmarkSettings;
        [SerializeField] private bool showPreview = true;
        [SerializeField] private bool showSkeletons = true;
        [SerializeField, Min(0f)] private float previewPadding = 6f;

        public bool SkeletonsVisible => showSkeletons;

        [ContextMenu("Apply preview dimensions")]
        public void ApplyPreviewDimensions()
        {
            if (previewBounds != null) previewBounds.sizeDelta = previewDimensions;
        }

        private Texture lastTexture;
        private Vector2 lastBounds;
        private Vector3 lastRotation;

        public void OpenCameraSettings()
        {
            if (imageSourceSettings == null) Debug.LogWarning("Thọ camera controls: Image Source Settings is not assigned.", this);
            else if (EnsureSettingsModalOnTop(imageSourceSettings)) imageSourceSettings.OpenAndPause();
        }

        public void OpenPoseSettings()
        {
            if (poseLandmarkSettings == null) Debug.LogWarning("Thọ camera controls: Pose Landmark Detection Configuration is not assigned.", this);
            else if (EnsureSettingsModalOnTop(poseLandmarkSettings)) poseLandmarkSettings.OpenAndPause();
        }

        private static bool EnsureSettingsModalOnTop(ModalButton button)
        {
            // A nested canvas under a Screen Space - Camera canvas cannot cover Thọ's
            // Screen Space - Overlay art, regardless of its numeric sorting order.
            Canvas settingsCanvas = button.GetComponentInParent<Canvas>();
            Modal modal = settingsCanvas != null ? settingsCanvas.GetComponentInChildren<Modal>(true) : null;
            Canvas modalCanvas = modal != null ? modal.GetComponent<Canvas>() : null;
            GraphicRaycaster raycaster = modal != null ? modal.GetComponent<GraphicRaycaster>() : null;
            if (settingsCanvas == null || modalCanvas == null || raycaster == null)
            {
                Debug.LogError("Thọ camera controls: original MediaPipe modal canvas or raycaster is missing.", button);
                return false;
            }
            settingsCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            modalCanvas.overrideSorting = true;
            modalCanvas.sortingOrder = 100;
            raycaster.enabled = true;
            return true;
        }

        public void TogglePreview() => SetPreviewVisible(!showPreview);

        public void SetPreviewVisible(bool visible)
        {
            showPreview = visible;
            if (previewImage != null) previewImage.gameObject.SetActive(visible);
            SetSkeletonVisibility(showSkeletons);
        }

        public void SetSkeletonVisibility(bool visible)
        {
            showSkeletons = visible;
            playerOneSkeleton?.SetVisible(visible && showPreview);
            playerTwoSkeleton?.SetVisible(visible && showPreview);
        }

        private void OnEnable() => SetPreviewVisible(showPreview);

        private void LateUpdate()
        {
            playerOneSkeleton?.SetVisible(showSkeletons && showPreview);
            playerTwoSkeleton?.SetVisible(showSkeletons && showPreview);
            if (!showPreview || mediaPipeScreenImage == null || previewImage == null || previewBounds == null) return;
            Texture texture = mediaPipeScreenImage.texture;
            if (texture == null || texture.width <= 16 || texture.height <= 16) return;
            // Screen.Initialize owns the UV mirror and rotation. Copy both exactly, so this is
            // a second view of the same texture, never another WebCamTexture or camera source.
            previewImage.texture = texture;
            previewImage.uvRect = mediaPipeScreenImage.uvRect;
            Vector3 rotation = mediaPipeScreenImage.rectTransform.localEulerAngles;
            Vector2 bounds = previewBounds.rect.size;
            if (texture == lastTexture && bounds == lastBounds && rotation == lastRotation) return;
            lastTexture = texture;
            lastBounds = bounds;
            lastRotation = rotation;
            float z = Mathf.Repeat(rotation.z, 180f);
            bool quarterTurn = z > 45f && z < 135f;
            float sourceWidth = quarterTurn ? texture.height : texture.width;
            float sourceHeight = quarterTurn ? texture.width : texture.height;
            float availableWidth = Mathf.Max(1f, bounds.x - previewPadding * 2f);
            float availableHeight = Mathf.Max(1f, bounds.y - previewPadding * 2f);
            float scale = Mathf.Min(availableWidth / sourceWidth, availableHeight / sourceHeight);
            var rect = previewImage.rectTransform;
            rect.sizeDelta = new Vector2(texture.width * scale, texture.height * scale);
            rect.localEulerAngles = rotation;
            if (skeletonBounds != null) skeletonBounds.sizeDelta = new Vector2(sourceWidth * scale, sourceHeight * scale);
            bool horizontalFlip = ImageSourceProvider.ImageSource is ImageSource source && source.isHorizontallyFlipped;
            playerOneSkeleton?.SetHorizontalFlip(horizontalFlip);
            playerTwoSkeleton?.SetHorizontalFlip(horizontalFlip);
        }
    }
}
