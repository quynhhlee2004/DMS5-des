using Mediapipe.Unity;
using UnityEngine;

namespace DMS5.Tho
{
    /// <summary>
    /// The MediaPipe point annotation ignores landmark visibility. Apply Thọ's per-point
    /// validity after it draws, then redraw connections so either hidden endpoint hides its bone.
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class ThoPoseAnnotationVisibility : MonoBehaviour
    {
        [SerializeField] private MultiPoseLandmarkListWithMaskAnnotation annotationRoot;
        private ThoPoseLandmarkerRunner runner;

        private void Awake()
        {
            runner = GetComponent<ThoPoseLandmarkerRunner>();
        }

        private void LateUpdate()
        {
            if (runner == null || annotationRoot == null) return;
            for (int poseIndex = 0; poseIndex < annotationRoot.count; poseIndex++)
            {
                var pose = annotationRoot[poseIndex];
                if (pose == null || !pose.isActiveInHierarchy) continue;
                var landmarks = pose.GetComponentInChildren<PoseLandmarkListAnnotation>(true);
                if (landmarks == null) continue;
                var points = landmarks.GetComponentInChildren<PointListAnnotation>(true);
                if (points == null || points.count < 33) continue;
                bool hasFlags = runner.TryGetAnnotationVisibility(poseIndex, out var visible);
                for (int i = 0; i < 33; i++)
                    landmarks[i].SetActive(hasFlags && visible[i]);
                var connections = landmarks.GetComponentInChildren<ConnectionListAnnotation>(true);
                if (connections != null) connections.Redraw();
            }
        }
    }
}
