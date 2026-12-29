using UnityEngine;

namespace DMS5.Tho
{
    /// <summary>Compares camera-aligned limb directions and bends, independent of body size.</summary>
    public static class ThoPoseComparison
    {
        private static readonly int[,] Segments = { {11,13}, {13,15}, {12,14}, {14,16},
            {23,25}, {25,27}, {24,26}, {26,28} };
        private static readonly int[,] Limbs = { {11,15}, {12,16}, {23,27}, {24,28} };
        private static readonly int[,] Bends = { {11,13,15}, {12,14,16},
            {23,25,27}, {24,26,28} };
        private static readonly int[,] LeftRight = { {11,12}, {13,14}, {15,16},
            {23,24}, {25,26}, {27,28} };

        public static bool TryNormalize(ThoPoseLandmarkerRunner.SmoothedLandmark[] source,
            int[] required, float minimumConfidence, out Vector2[] normalized)
        {
            return TryNormalize(source, required, minimumConfidence, out normalized, out _);
        }

        public static bool TryNormalize(ThoPoseLandmarkerRunner.SmoothedLandmark[] source,
            int[] required, float minimumConfidence, out Vector2[] normalized, out float[] confidence)
        {
            normalized = null;
            confidence = null;
            if (source == null || source.Length < 33 || required == null || required.Length == 0) return false;
            foreach (int j in required) if (!Reliable(source, j, minimumConfidence)) return false;
            foreach (int j in new[] { 11, 12, 23, 24 })
                if (!Reliable(source, j, minimumConfidence)) return false;
            Vector2 shoulders = (To2(source[11].Position) + To2(source[12].Position)) * 0.5f;
            Vector2 hips = (To2(source[23].Position) + To2(source[24].Position)) * 0.5f;
            float shoulderWidth = Vector2.Distance(To2(source[11].Position), To2(source[12].Position));
            float torso = Vector2.Distance(shoulders, hips);
            float scale = Mathf.Max(shoulderWidth * 1.3f, torso * 1.7f);
            if (scale < 0.025f || scale > 2f) return false;
            normalized = new Vector2[33];
            confidence = new float[33];
            for (int i = 0; i < 33; i++)
            {
                if (!source[i].IsValid || !Finite(source[i].Position.x) || !Finite(source[i].Position.y)) continue;
                normalized[i] = (To2(source[i].Position) - hips) / scale;
                confidence[i] = Mathf.Clamp01(source[i].Confidence);
            }
            return true;
        }

        public static Vector2[] NormalizeTemplate(Vector2[] raw)
        {
            Vector2 shoulders = (raw[11] + raw[12]) * 0.5f;
            Vector2 hips = (raw[23] + raw[24]) * 0.5f;
            float scale = Mathf.Max(Vector2.Distance(raw[11], raw[12]) * 1.3f,
                Vector2.Distance(shoulders, hips) * 1.7f);
            var result = new Vector2[33];
            for (int i = 0; i < 33; i++) result[i] = (raw[i] - hips) / Mathf.Max(scale, 0.001f);
            return result;
        }

        public static float Accuracy(Vector2[] live, ThoPoseTemplate target, bool allowMirrored = true,
            float angleToleranceDegrees = 50f, float[] confidence = null)
        {
            if (live == null || live.Length < 33 || target?.landmarks == null ||
                target.landmarks.Length < 33 || target.requiredIndices == null) return 0f;
            float direct = Compare(live, confidence, target, angleToleranceDegrees);
            if (!allowMirrored) return direct;
            var reflected = (Vector2[])live.Clone();
            for (int i = 0; i < reflected.Length; i++) reflected[i].x = -reflected[i].x;
            float reflectedScore = Compare(reflected, confidence, target, angleToleranceDegrees);
            // Try the label convention used when a mirrored webcam reverses left and right.
            var swapped = (Vector2[])reflected.Clone();
            float[] swappedConfidence = confidence == null ? null : (float[])confidence.Clone();
            for (int i = 0; i < LeftRight.GetLength(0); i++)
            {
                int a = LeftRight[i, 0], b = LeftRight[i, 1];
                (swapped[a], swapped[b]) = (swapped[b], swapped[a]);
                if (swappedConfidence != null)
                    (swappedConfidence[a], swappedConfidence[b]) = (swappedConfidence[b], swappedConfidence[a]);
            }
            return Mathf.Max(direct, reflectedScore,
                Compare(swapped, swappedConfidence, target, angleToleranceDegrees));
        }

        private static float Compare(Vector2[] live, float[] confidence, ThoPoseTemplate pose, float angleTolerance)
        {
            var target = pose.landmarks;
            var required = new bool[33];
            foreach (int j in pose.requiredIndices)
            {
                if (j < 0 || j >= 33) return 0f;
                required[j] = true;
            }
            float tolerance = Mathf.Max(10f, angleTolerance) *
                Mathf.Max(0.25f, pose.accuracyTolerance / 0.55f);
            float error = 0f, total = 0f;
            for (int i = 0; i < Limbs.GetLength(0); i++)
                AddDirection(Limbs[i, 0], Limbs[i, 1], 1.2f);
            for (int i = 0; i < Segments.GetLength(0); i++)
                AddDirection(Segments[i, 0], Segments[i, 1], 0.42f);
            for (int i = 0; i < Bends.GetLength(0); i++)
            {
                int a = Bends[i, 0], b = Bends[i, 1], c = Bends[i, 2];
                if (!required[a] || !required[b] || !required[c]) continue;
                float weight = 0.55f * JointWeight(pose, b) * Confidence(confidence, a, b, c);
                float liveBend = Vector2.Angle(live[a] - live[b], live[c] - live[b]);
                float targetBend = Vector2.Angle(target[a] - target[b], target[c] - target[b]);
                error += weight * Mathf.Clamp01(Mathf.Abs(liveBend - targetBend) / (tolerance * 2.2f));
                total += weight;
            }
            if (required[11] && required[12] && required[23] && required[24])
            {
                Vector2 liveTorso = Mid(live, 11, 12) - Mid(live, 23, 24);
                Vector2 targetTorso = Mid(target, 11, 12) - Mid(target, 23, 24);
                float weight = 0.65f * Confidence(confidence, 11, 12, 23, 24);
                error += weight * DirectionError(liveTorso, targetTorso, tolerance);
                total += weight;
                AddDirection(11, 12, 0.25f);
                AddDirection(23, 24, 0.25f);
            }
            return total <= 0f ? 0f : Mathf.Clamp01(1f - error / total) * 100f;

            void AddDirection(int a, int b, float baseWeight)
            {
                if (!required[a] || !required[b]) return;
                float weight = baseWeight * (JointWeight(pose, a) + JointWeight(pose, b)) * 0.5f *
                    Confidence(confidence, a, b);
                error += weight * DirectionError(live[b] - live[a], target[b] - target[a], tolerance);
                total += weight;
            }
        }

        private static float DirectionError(Vector2 live, Vector2 target, float tolerance)
        {
            if (live.sqrMagnitude < 0.0001f || target.sqrMagnitude < 0.0001f) return 1f;
            return Mathf.Clamp01(Vector2.Angle(live, target) / (tolerance * 2.2f));
        }
        private static float JointWeight(ThoPoseTemplate pose, int index) =>
            pose.jointWeights != null && index < pose.jointWeights.Length ?
                Mathf.Max(0f, pose.jointWeights[index]) : 1f;
        private static float Confidence(float[] values, params int[] indices)
        {
            if (values == null) return 1f;
            float minimum = 1f;
            foreach (int index in indices) minimum = Mathf.Min(minimum, values[index]);
            return minimum;
        }
        private static bool Reliable(ThoPoseLandmarkerRunner.SmoothedLandmark[] source, int j, float minimum) =>
            j >= 0 && j < 33 && source[j].IsValid && source[j].Confidence >= minimum &&
            Finite(source[j].Position.x) && Finite(source[j].Position.y);
        private static Vector2 Mid(Vector2[] p, int a, int b) => (p[a] + p[b]) * 0.5f;
        private static Vector2 To2(Vector3 p) => new Vector2(p.x, p.y);
        private static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
    }
}
