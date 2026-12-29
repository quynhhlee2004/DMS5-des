using UnityEngine;
using UnityEngine.UI;

namespace DMS5.Tho
{
    /// <summary>Lightweight overlay for one already smoothed player track. It never changes tracking data.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ThoLiveSkeletonGraphic : MaskableGraphic
    {
        [SerializeField] private ThoPoseLandmarkerRunner runner;
        [SerializeField, Range(1, 2)] private int player = 1;
        [SerializeField, Range(2f, 14f)] private float lineWidth = 5f;
        [SerializeField] private bool showSkeleton = true;
        private bool horizontalFlip;
        private ThoPoseLandmarkerRunner.SmoothedLandmark[] landmarks;
        private static readonly int[,] Bones = { {11,12}, {11,23}, {12,24}, {23,24},
            {11,13}, {13,15}, {12,14}, {14,16}, {23,25}, {25,27}, {24,26}, {26,28} };

        public void SetVisible(bool visible)
        {
            if (showSkeleton == visible) return;
            showSkeleton = visible;
            SetVerticesDirty();
        }

        public void SetHorizontalFlip(bool flipped)
        {
            if (horizontalFlip == flipped) return;
            horizontalFlip = flipped;
            SetVerticesDirty();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

        private void LateUpdate()
        {
            landmarks = showSkeleton && runner != null && runner.TryGetSmoothedLandmarks(player, out var current)
                ? current : null;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (!showSkeleton || landmarks == null || landmarks.Length < 33) return;
            Rect rect = rectTransform.rect;
            float radius = lineWidth * 0.5f;
            for (int i = 0; i < Bones.GetLength(0); i++)
            {
                int a = Bones[i,0], b = Bones[i,1];
                // Rendering is independent from scoring validity. A short held position can
                // remain visible, but a lost endpoint never draws a bone toward (0,0).
                if (!landmarks[a].IsRenderable || !landmarks[b].IsRenderable) continue;
                Vector2 start = Point(rect, landmarks[a].Position);
                Vector2 end = Point(rect, landmarks[b].Position);
                if (!Inside(rect, start) || !Inside(rect, end)) continue;
                Segment(vh, start, end, radius);
                Circle(vh, start, radius * 1.45f);
                Circle(vh, end, radius * 1.45f);
            }
        }

        private Vector2 Point(Rect r, Vector3 p)
        {
            float x = horizontalFlip ? 1f - p.x : p.x;
            return new Vector2(r.xMin + x * r.width, r.yMax - p.y * r.height);
        }

        private static bool Inside(Rect r, Vector2 p) =>
            p.x >= r.xMin && p.x <= r.xMax && p.y >= r.yMin && p.y <= r.yMax;

        private void Segment(VertexHelper vh, Vector2 a, Vector2 b, float halfWidth)
        {
            Vector2 d = b - a;
            if (d.sqrMagnitude < 0.001f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * halfWidth;
            int first = vh.currentVertCount;
            Add(vh,a+n); Add(vh,a-n); Add(vh,b-n); Add(vh,b+n);
            vh.AddTriangle(first,first+1,first+2);
            vh.AddTriangle(first,first+2,first+3);
        }

        private void Circle(VertexHelper vh, Vector2 c, float radius)
        {
            const int steps = 8;
            int first = vh.currentVertCount;
            Add(vh,c);
            for (int i=0;i<=steps;i++)
            {
                float angle = i * Mathf.PI * 2f / steps;
                Add(vh,c + new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)) * radius);
            }
            for (int i=0;i<steps;i++) vh.AddTriangle(first,first+i+1,first+i+2);
        }

        private void Add(VertexHelper vh, Vector2 p)
        {
            var vertex = UIVertex.simpleVert;
            vertex.position = p;
            vertex.color = color;
            vh.AddVert(vertex);
        }
    }
}
