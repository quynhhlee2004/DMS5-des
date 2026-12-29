using System;
using System.Collections;
using System.Collections.Generic;
using Mediapipe.Tasks.Components.Containers;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using Mediapipe.Unity;
using Mediapipe.Unity.Sample;
using Mediapipe.Unity.Sample.PoseLandmarkDetection;
using UnityEngine;

namespace DMS5.Tho
{
    /// <summary>Filters the two pose streams in camera-normalized coordinates, before annotation and pose checks.</summary>
    public sealed class ThoPoseLandmarkerRunner : PoseLandmarkerRunner
    {
        private Coroutine captureLogCoroutine;

        private const string PreferredCameraKey = "DMS5.Tho.PreferredWebcam";
        private WebCamSource observedWebcam;
        private string observedWebcamName;

        [Header("One Euro Filter")]
        [SerializeField, Min(0.01f)] private float minCutoff = 1.2f;
        [SerializeField, Min(0f)] private float speedCoefficient = 5f;
        [SerializeField, Min(0.01f)] private float derivativeCutoff = 1f;
        [Header("Tracking")]
        [SerializeField, Range(0f, 1f)] private float minimumLandmarkConfidence = 0.5f;
        [SerializeField, Min(0f)] private float lowConfidenceHoldSeconds = 0.2f;
        [SerializeField, Min(0.05f)] private float identityRetentionSeconds = 0.75f;
        [SerializeField, Range(0.05f, 1f)] private float maximumMatchDistance = 0.3f;
        [SerializeField, Range(0f, 0.3f)] private float maximumPredictionSeconds = 0.15f;

        public readonly struct SmoothedLandmark
        {
            public readonly Vector3 Position;
            public readonly float Confidence;
            public readonly bool IsValid;
            public readonly bool IsRenderable;

            public SmoothedLandmark(Vector3 position, float confidence, bool isValid, bool isRenderable)
            {
                Position = position;
                Confidence = confidence;
                IsValid = isValid;
                IsRenderable = isRenderable;
            }
        }

        private struct OneEuroAxis
        {
            public bool initialized;
            public float raw, value, derivative;

            public float Update(float sample, float dt, float cutoff, float beta, float dCutoff)
            {
                if (!initialized)
                {
                    initialized = true;
                    raw = value = sample;
                    derivative = 0f;
                    return value;
                }
                float dAlpha = Alpha(dCutoff, dt);
                derivative += dAlpha * ((sample - raw) / dt - derivative);
                float alpha = Alpha(cutoff + beta * Mathf.Abs(derivative), dt);
                value += alpha * (sample - value);
                raw = sample;
                return value;
            }

            private static float Alpha(float cutoff, float dt)
                => 1f / (1f + 1f / (2f * Mathf.PI * cutoff * dt));
        }

        private sealed class LandmarkState
        {
            public OneEuroAxis x, y, z;
            public long lastValidTimestamp = -1;
            public Vector3 lastValidPosition;
        }

        private sealed class Track
        {
            public readonly LandmarkState[] filters = new LandmarkState[33];
            public readonly SmoothedLandmark[] output = new SmoothedLandmark[33];
            public Vector2 hip, velocity;
            public long lastSeenTimestamp = -1;

            public Track()
            {
                for (int i = 0; i < filters.Length; i++) filters[i] = new LandmarkState();
            }

            public void Reset()
            {
                lastSeenTimestamp = -1;
                velocity = Vector2.zero;
                for (int i = 0; i < filters.Length; i++)
                {
                    filters[i] = new LandmarkState();
                    output[i] = default;
                }
            }
        }

        private struct Candidate
        {
            public int sourceIndex;
            public Vector2 hip;
            public NormalizedLandmarks pose;
        }

        private readonly object sync = new object();
        private readonly Track[] tracks = { new Track(), new Track() };
        private readonly int[] outputPlayerIds = new int[2];
        private readonly bool[] outputScoringValid = new bool[2];
        private long lastResultTimestamp = -1;
        private long lastResultWallTicks;
        public float LastResultAgeSeconds => lastResultWallTicks == 0 ? float.PositiveInfinity :
            (float)((System.Diagnostics.Stopwatch.GetTimestamp() - lastResultWallTicks) /
                (double)System.Diagnostics.Stopwatch.Frequency);
        private int outputCount;

        /// <summary>Returns a snapshot for accuracy checks; player is 1 or 2, coordinates match MediaPipe input.</summary>
        public bool TryGetSmoothedLandmarks(int player, out SmoothedLandmark[] landmarks)
        {
            landmarks = null;
            if (player < 1 || player > 2) return false;
            lock (sync)
            {
                var track = tracks[player - 1];
                // Keep the identity during loss, but never hand a stale pose to scoring code.
                if (track.lastSeenTimestamp != lastResultTimestamp ||
                    (System.Diagnostics.Stopwatch.GetTimestamp() - lastResultWallTicks) >
                    System.Diagnostics.Stopwatch.Frequency * 0.35) return false;
                landmarks = (SmoothedLandmark[])track.output.Clone();
                return true;
            }
        }

        /// <summary>Annotation order follows assigned players; render flags include a short position hold.</summary>
        public bool TryGetAnnotationVisibility(int poseIndex, out bool[] visible)
        {
            visible = null;
            lock (sync)
            {
                if (poseIndex < 0 || poseIndex >= outputCount) return false;
                var track = tracks[outputPlayerIds[poseIndex] - 1];
                if (track.lastSeenTimestamp != lastResultTimestamp) return false;
                visible = new bool[track.output.Length];
                for (int i = 0; i < visible.Length; i++)
                    visible[i] = track.output[i].IsRenderable;
                return true;
            }
        }

        public override void Play()
        {
            if (ImageSourceProvider.ImageSource is WebCamSource selectedWebcam)
            {
                // The settings dialog selects a source while the runner is paused, then calls
                // Play immediately on close. Remember that choice before restoring anything.
                if (selectedWebcam == observedWebcam &&
                    !string.IsNullOrEmpty(selectedWebcam.sourceName) &&
                    !string.Equals(selectedWebcam.sourceName, observedWebcamName, StringComparison.Ordinal))
                    RememberCamera(selectedWebcam.sourceName);
                else if (selectedWebcam != observedWebcam)
                    RestoreCamera(selectedWebcam);
                observedWebcam = selectedWebcam;
                observedWebcamName = selectedWebcam.sourceName;
            }
            base.Play();
            if (ImageSourceProvider.ImageSource is WebCamSource webCamSource)
                captureLogCoroutine = StartCoroutine(LogWebCamCapture(webCamSource));
        }

        private void Update()
        {
            if (!(ImageSourceProvider.ImageSource is WebCamSource current))
            {
                observedWebcam = null;
                observedWebcamName = null;
                return;
            }
            if (current != observedWebcam)
            {
                observedWebcam = current;
                observedWebcamName = current.sourceName;
                return;
            }
            string selected = current.sourceName;
            if (string.IsNullOrEmpty(selected) ||
                string.Equals(selected, observedWebcamName, StringComparison.Ordinal)) return;
            if (isPaused || !string.IsNullOrEmpty(observedWebcamName) ||
                !PlayerPrefs.HasKey(PreferredCameraKey))
                RememberCamera(selected);
            observedWebcamName = selected;
        }

        private static void RememberCamera(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            PlayerPrefs.SetString(PreferredCameraKey, name);
            PlayerPrefs.Save();
            Debug.Log($"[Thọ webcam] Saved local camera preference: {name}.");
        }

        private static void RestoreCamera(WebCamSource source)
        {
            string saved = PlayerPrefs.GetString(PreferredCameraKey, "");
            if (string.IsNullOrEmpty(saved)) return;
            string[] names = source.sourceCandidateNames;
            int index = names == null ? -1 : Array.FindIndex(names, name =>
                string.Equals(name, saved, StringComparison.Ordinal));
            if (index < 0)
            {
                Debug.LogWarning($"[Thọ webcam] Saved camera is unavailable; use Image Source Settings to select an available device.");
                return;
            }
            source.SelectSource(index);
            Debug.Log($"[Thọ webcam] Restored local camera preference: {saved}.");
        }

        [ContextMenu("Clear saved Thọ camera preference")]
        private void ClearSavedCameraPreference()
        {
            PlayerPrefs.DeleteKey(PreferredCameraKey);
            PlayerPrefs.Save();
        }

        private IEnumerator LogWebCamCapture(WebCamSource source)
        {
            while (ImageSourceProvider.ImageSource == source &&
                   (!source.isPlaying || source.textureWidth <= 16 || source.textureHeight <= 16))
                yield return null;

            if (ImageSourceProvider.ImageSource != source || !source.isPlaying)
                yield break;

            if (source.GetCurrentTexture() is WebCamTexture texture)
            {
                Debug.Log($"[Thọ webcam] {source.sourceName}: requested " +
                    $"{source.resolution.width}x{source.resolution.height} at " +
                    $"{source.resolution.frameRate:0.##} fps; negotiated WebCamTexture " +
                    $"{texture.width}x{texture.height}.");
            }
            captureLogCoroutine = null;
        }

        public override void Stop()
        {
            if (captureLogCoroutine != null)
            {
                StopCoroutine(captureLogCoroutine);
                captureLogCoroutine = null;
            }
            base.Stop();
            lock (sync)
            {
                foreach (var track in tracks) track.Reset();
                lastResultTimestamp = -1;
                lastResultWallTicks = 0;
                outputCount = 0;
            }
        }

        protected override int GetPlayerId(int poseIndex, float hipX)
            => poseIndex < outputCount ? outputPlayerIds[poseIndex] : base.GetPlayerId(poseIndex, hipX);

        protected override bool IsPoseFeedbackValid(int poseIndex)
            => poseIndex < outputCount && outputScoringValid[poseIndex];

        protected override PoseLandmarkerResult ProcessPoseResult(PoseLandmarkerResult result, long timestamp)
        {
            lock (sync)
            {
                if (lastResultTimestamp >= 0 && timestamp <= lastResultTimestamp)
                {
                    // A restarted source must never reuse filters from its old time base.
                    foreach (var track in tracks) track.Reset();
                }
                lastResultTimestamp = timestamp;
                lastResultWallTicks = System.Diagnostics.Stopwatch.GetTimestamp();
                outputCount = 0;
                if (result.poseLandmarks == null) return result;

                var candidates = new List<Candidate>(2);
                for (int i = 0; i < result.poseLandmarks.Count; i++)
                {
                    var pose = result.poseLandmarks[i];
                    if (pose.landmarks == null || pose.landmarks.Count < 33) continue;
                    if (!TryHip(pose.landmarks, out var hip)) continue;
                    candidates.Add(new Candidate { sourceIndex = i, hip = hip, pose = pose });
                }
                int[] assigned = Assign(candidates, timestamp);
                var filtered = new List<NormalizedLandmarks>(2);
                var worlds = result.poseWorldLandmarks == null ? null : new List<Landmarks>(2);
                for (int player = 0; player < 2; player++)
                {
                    int candidateIndex = assigned[player];
                    if (candidateIndex < 0) continue;
                    var candidate = candidates[candidateIndex];
                    var track = tracks[player];
                    if (track.lastSeenTimestamp >= 0 && timestamp - track.lastSeenTimestamp >
                        identityRetentionSeconds * 1000f) track.Reset();
                    float dt = track.lastSeenTimestamp < 0 ? 1f / 30f :
                        Mathf.Max(0.001f, (timestamp - track.lastSeenTimestamp) / 1000f);
                    Vector2 previousHip = track.hip;
                    track.hip = candidate.hip;
                    if (track.lastSeenTimestamp >= 0)
                        track.velocity = Vector2.Lerp(track.velocity, (track.hip - previousHip) / dt, 0.5f);
                    track.lastSeenTimestamp = timestamp;

                    var source = candidate.pose.landmarks;
                    var destination = new List<NormalizedLandmark>(source.Count);
                    for (int i = 0; i < source.Count; i++)
                    {
                        var raw = source[i];
                        if (i >= track.filters.Length)
                        {
                            destination.Add(raw);
                            continue;
                        }
                        var state = track.filters[i];
                        float confidence = Mathf.Min(raw.visibility ?? 1f, raw.presence ?? 1f);
                        bool valid = confidence >= minimumLandmarkConfidence &&
                            IsFinite(raw.x) && IsFinite(raw.y) && IsFinite(raw.z);
                        Vector3 position;
                        bool renderable = valid;
                        if (valid)
                        {
                            if (state.lastValidTimestamp >= 0 && timestamp - state.lastValidTimestamp >
                                lowConfidenceHoldSeconds * 1000f)
                                state.x = state.y = state.z = default;
                            position = new Vector3(
                                state.x.Update(raw.x, dt, minCutoff, speedCoefficient, derivativeCutoff),
                                state.y.Update(raw.y, dt, minCutoff, speedCoefficient, derivativeCutoff),
                                state.z.Update(raw.z, dt, minCutoff, speedCoefficient, derivativeCutoff));
                            state.lastValidTimestamp = timestamp;
                            state.lastValidPosition = position;
                        }
                        else
                        {
                            bool hadValidPosition = state.lastValidTimestamp >= 0;
                            bool hold = hadValidPosition &&
                                timestamp - state.lastValidTimestamp <= lowConfidenceHoldSeconds * 1000f;
                            // Keep coordinates real even when the renderer hides this index.
                            // A never-seen joint falls back to this player's tracked hip.
                            position = hadValidPosition ? state.lastValidPosition
                                : new Vector3(candidate.hip.x, candidate.hip.y, 0f);
                            if (!hold) state.x = state.y = state.z = default;
                            renderable = hold;
                        }
                        track.output[i] = new SmoothedLandmark(position, confidence, valid, renderable);
                        var proto = new Mediapipe.NormalizedLandmark
                        {
                            X = position.x, Y = position.y, Z = position.z,
                            // Held points are visual only; they must never pass pose scoring.
                            Visibility = valid ? confidence : 0f,
                            Presence = valid ? confidence : 0f
                        };
                        destination.Add(NormalizedLandmark.CreateFrom(proto));
                    }
                    var normalized = NormalizedLandmarks.Alloc(destination.Count);
                    normalized.landmarks.AddRange(destination);
                    filtered.Add(normalized);
                    if (worlds != null && candidate.sourceIndex < result.poseWorldLandmarks.Count)
                        worlds.Add(result.poseWorldLandmarks[candidate.sourceIndex]);
                    outputPlayerIds[outputCount] = player + 1;
                    outputScoringValid[outputCount] = HasValidScoringLandmarks(track.output);
                    outputCount++;
                }
                result.poseLandmarks.Clear();
                result.poseLandmarks.AddRange(filtered);
                if (worlds != null)
                {
                    result.poseWorldLandmarks.Clear();
                    result.poseWorldLandmarks.AddRange(worlds);
                }
                return result;
            }
        }

        private static bool HasValidScoringLandmarks(SmoothedLandmark[] landmarks)
        {
            // Existing T/Y/Lunge/Tree checks use head, arms, hips, knees and ankles.
            if (!landmarks[0].IsValid) return false;
            for (int i = 11; i <= 16; i++)
                if (!landmarks[i].IsValid) return false;
            for (int i = 23; i <= 28; i++)
                if (!landmarks[i].IsValid) return false;
            return true;
        }

        private bool TryHip(IReadOnlyList<NormalizedLandmark> landmarks, out Vector2 hip)
        {
            hip = default;
            var left = landmarks[23];
            var right = landmarks[24];
            float confidence = Mathf.Min(left.visibility ?? 1f, left.presence ?? 1f,
                right.visibility ?? 1f, right.presence ?? 1f);
            if (confidence < minimumLandmarkConfidence || !IsFinite(left.x) || !IsFinite(left.y) ||
                !IsFinite(right.x) || !IsFinite(right.y)) return false;
            hip = new Vector2((left.x + right.x) * 0.5f, (left.y + right.y) * 0.5f);
            return true;
        }

        private int[] Assign(List<Candidate> candidates, long timestamp)
        {
            var assignment = new[] { -1, -1 };
            if (candidates.Count == 0) return assignment;
            bool firstActive = Active(tracks[0], timestamp);
            bool secondActive = Active(tracks[1], timestamp);
            if (candidates.Count == 1)
            {
                int player;
                if (firstActive && secondActive)
                {
                    float a = Distance(tracks[0], candidates[0].hip, timestamp);
                    float b = Distance(tracks[1], candidates[0].hip, timestamp);
                    player = a <= b ? 0 : 1;
                    if (Mathf.Min(a, b) > maximumMatchDistance) return assignment;
                }
                else if (firstActive || secondActive)
                {
                    int active = firstActive ? 0 : 1;
                    player = Distance(tracks[active], candidates[0].hip, timestamp) <= maximumMatchDistance
                        ? active : 1 - active;
                }
                else player = candidates[0].hip.x < 0.5f ? 0 : 1;
                assignment[player] = 0;
                return assignment;
            }

            if (firstActive && secondActive)
            {
                float straight = Distance(tracks[0], candidates[0].hip, timestamp) +
                    Distance(tracks[1], candidates[1].hip, timestamp);
                float crossed = Distance(tracks[0], candidates[1].hip, timestamp) +
                    Distance(tracks[1], candidates[0].hip, timestamp);
                assignment[0] = crossed < straight ? 1 : 0;
                assignment[1] = 1 - assignment[0];
                for (int player = 0; player < 2; player++)
                    if (Distance(tracks[player], candidates[assignment[player]].hip, timestamp) >
                        maximumMatchDistance) assignment[player] = -1;
            }
            else if (firstActive || secondActive)
            {
                int active = firstActive ? 0 : 1;
                assignment[active] = Distance(tracks[active], candidates[0].hip, timestamp) <=
                    Distance(tracks[active], candidates[1].hip, timestamp) ? 0 : 1;
                assignment[1 - active] = 1 - assignment[active];
                if (Distance(tracks[active], candidates[assignment[active]].hip, timestamp) >
                    maximumMatchDistance) assignment[active] = -1;
            }
            else
            {
                assignment[0] = candidates[0].hip.x <= candidates[1].hip.x ? 0 : 1;
                assignment[1] = 1 - assignment[0];
            }
            return assignment;
        }

        private bool Active(Track track, long timestamp)
            => track.lastSeenTimestamp >= 0 &&
               timestamp - track.lastSeenTimestamp <= identityRetentionSeconds * 1000f;

        private float Distance(Track track, Vector2 hip, long timestamp)
        {
            float ahead = Mathf.Min(maximumPredictionSeconds,
                (timestamp - track.lastSeenTimestamp) / 1000f);
            return Vector2.Distance(track.hip + track.velocity * ahead, hip);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
