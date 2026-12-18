
using System.Diagnostics;
using Mediapipe.Tasks.Vision.HandLandmarker;

namespace Mediapipe.Unity.Sample.HandLandmarkDetection
{
    public static class NativeHandBridge
    {
        private static readonly object sync = new object();

        private static float leftX;
        private static float rightX;

        private static bool hasLeft;
        private static bool hasRight;

        private static long lastUpdate;

        public static void Publish(HandLandmarkerResult result)
        {
            float lx = 0f;
            float rx = 0f;

            bool leftDetected = false;
            bool rightDetected = false;

            if (result.handLandmarks != null &&
                result.handedness != null)
            {
                for (int i = 0;
                     i < result.handLandmarks.Count &&
                     i < result.handedness.Count;
                     i++)
                {
                    var hand = result.handLandmarks[i].landmarks;
                    var categories = result.handedness[i].categories;

                    if (hand == null || hand.Count < 21 ||
                        categories == null || categories.Count == 0)
                        continue;

                    string handType = categories[0].categoryName;

                    float palmX = (
                        hand[0].x +
                        hand[5].x +
                        hand[9].x +
                        hand[13].x +
                        hand[17].x
                    ) / 5f;

                    if (handType == "Left" && !leftDetected)
                    {
                        lx = palmX;
                        leftDetected = true;
                    }
                    else if (handType == "Right" && !rightDetected)
                    {
                        rx = palmX;
                        rightDetected = true;
                    }
                }
            }

            lock (sync)
            {
                leftX = lx;
                rightX = rx;

                hasLeft = leftDetected;
                hasRight = rightDetected;

                lastUpdate = Stopwatch.GetTimestamp();
            }
        }

        public static bool TryReadHands(
            out float left,
            out float right,
            out bool leftDetected,
            out bool rightDetected)
        {
            lock (sync)
            {
                left = leftX;
                right = rightX;

                double age =
                    (Stopwatch.GetTimestamp() - lastUpdate)
                    / (double)Stopwatch.Frequency;

                leftDetected = hasLeft && age < 0.3;
                rightDetected = hasRight && age < 0.3;

                return leftDetected || rightDetected;
            }
        }

        public static bool TryRead(
            out float first,
            out float second,
            out int detected)
        {
            bool valid = TryReadHands(
                out float left,
                out float right,
                out bool l,
                out bool r
            );

            first = l ? left : right;
            second = l && r ? right : 0f;
            detected = (l ? 1 : 0) + (r ? 1 : 0);

            return valid;
        }
    }
}
