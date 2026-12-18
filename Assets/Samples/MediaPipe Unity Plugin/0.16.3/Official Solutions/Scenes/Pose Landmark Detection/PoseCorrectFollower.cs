
using System.Diagnostics;
using UnityEngine;

namespace Mediapipe.Unity.Sample.PoseLandmarkDetection
{
    public class PoseCorrectFollower : MonoBehaviour
    {
        public RectTransform p1CorrectText;
        public RectTransform p2CorrectText;

        public float heightOffset = 60f;
        public bool mirrorX = false;

        private struct PoseState
        {
            public float x;
            public float y;
            public bool correct;
            public long timestamp;
        }

        private static readonly object sync = new object();

        private static PoseState p1;
        private static PoseState p2;

        public static void Report(
            int player,
            float headX,
            float headY,
            bool correct)
        {
            var state = new PoseState
            {
                x = headX,
                y = headY,
                correct = correct,
                timestamp = Stopwatch.GetTimestamp()
            };

            lock (sync)
            {
                if (player == 1) p1 = state;
                else if (player == 2) p2 = state;
            }
        }

        void Awake()
        {
            if (p1CorrectText != null)
                p1CorrectText.gameObject.SetActive(false);

            if (p2CorrectText != null)
                p2CorrectText.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            PoseState first;
            PoseState second;

            lock (sync)
            {
                first = p1;
                second = p2;
            }

            UpdateText(p1CorrectText, first);
            UpdateText(p2CorrectText, second);
        }

        void UpdateText(RectTransform label, PoseState state)
        {
            if (label == null) return;

            double age = state.timestamp == 0
                ? double.MaxValue
                : (Stopwatch.GetTimestamp() - state.timestamp)
                  / (double)Stopwatch.Frequency;

            bool show = state.correct && age < 0.35;

            label.gameObject.SetActive(show);

            if (!show) return;

            RectTransform screen = (RectTransform)transform;

            float x = mirrorX ? 1f - state.x : state.x;

            label.anchoredPosition = new Vector2(
                (x - 0.5f) * screen.rect.width,
                (0.5f - state.y) * screen.rect.height
                    + heightOffset
            );
        }
    }
}
