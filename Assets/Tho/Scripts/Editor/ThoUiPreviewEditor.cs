#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DMS5.Tho.Editor
{
    [CustomEditor(typeof(ThoPoseGameManager))]
    internal sealed class ThoPoseGameManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var manager = (ThoPoseGameManager)target;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                EditorGUI.BeginChangeCheck();
                var choice = (ThoUiPreview.Mode)EditorGUILayout.EnumPopup(
                    new GUIContent("UI Preview Mode", "Edit Mode only. Does not start the camera or gameplay."),
                    ThoUiPreview.Current(manager));
                if (EditorGUI.EndChangeCheck()) ThoUiPreview.Apply(manager, choice);
            }
            EditorGUILayout.HelpBox(
                "Preview changes only visibility and temporary placeholder content. " +
                "Edit existing UI RectTransforms in Scene View. Saving the scene or entering Play Mode restores the saved UI state.",
                MessageType.Info);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }
    }

    [InitializeOnLoad]
    internal static class ThoUiPreview
    {
        internal enum Mode { SavedLayout, StartScreen, Gameplay, FinalGallery }

        private interface ITracked { void Restore(); }
        private sealed class Tracked<T> : ITracked
        {
            internal UnityEngine.Object target;
            internal T original, expected;
            internal Func<T> read;
            internal Action<T> write;

            public void Restore()
            {
                if (target == null || !EqualityComparer<T>.Default.Equals(read(), expected)) return;
                if (EqualityComparer<T>.Default.Equals(original, expected)) return;
                Undo.RecordObject(target, "Restore Thọ UI preview");
                write(original);
                EditorUtility.SetDirty(target);
            }
        }

        private sealed class Session
        {
            private readonly struct RectState
            {
                internal readonly Vector2 anchorMin, anchorMax, pivot, size;
                internal readonly Vector3 position, scale;
                internal readonly Quaternion rotation;
                internal RectState(RectTransform rect)
                {
                    anchorMin = rect.anchorMin; anchorMax = rect.anchorMax; pivot = rect.pivot;
                    size = rect.sizeDelta; position = rect.anchoredPosition3D;
                    scale = rect.localScale; rotation = rect.localRotation;
                }
                internal bool Matches(RectTransform rect) =>
                    rect.anchorMin == anchorMin && rect.anchorMax == anchorMax && rect.pivot == pivot &&
                    rect.sizeDelta == size && rect.anchoredPosition3D == position &&
                    rect.localScale == scale && rect.localRotation == rotation;
                internal void Apply(RectTransform rect)
                {
                    rect.anchorMin = anchorMin; rect.anchorMax = anchorMax; rect.pivot = pivot;
                    rect.sizeDelta = size; rect.anchoredPosition3D = position;
                    rect.localScale = scale; rect.localRotation = rotation;
                }
            }

            internal readonly ThoPoseGameManager manager;
            internal readonly Scene scene;
            internal Mode mode;
            internal readonly Dictionary<UnityEngine.Object, Dictionary<string, ITracked>> changes =
                new Dictionary<UnityEngine.Object, Dictionary<string, ITracked>>();
            internal readonly List<ITracked> order = new List<ITracked>();
            internal readonly List<UnityEngine.Object> temporary = new List<UnityEngine.Object>();
            internal ThoStickFigureGraphic leftFigure, rightFigure;
            private readonly Dictionary<RectTransform, RectState> originalRects =
                new Dictionary<RectTransform, RectState>();
            private readonly HashSet<RectTransform> userEditedRects = new HashSet<RectTransform>();
            private Texture2D cameraImage, photoImage, gifImage, qrImage;
            private readonly List<Texture2D> thumbnailImages = new List<Texture2D>();

            internal Session(ThoPoseGameManager value)
            {
                manager = value; scene = value.gameObject.scene;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
                        originalRects.Add(rect, new RectState(rect));
            }

            internal void NoteManualRectEdit(UnityEngine.Object target)
            {
                if (target is RectTransform rect && originalRects.ContainsKey(rect))
                    userEditedRects.Add(rect);
            }

            private void Set<T>(UnityEngine.Object target, string property, Func<T> read,
                Action<T> write, T value)
            {
                if (target == null) return;
                if (!changes.TryGetValue(target, out var properties))
                    changes[target] = properties = new Dictionary<string, ITracked>();
                if (!properties.TryGetValue(property, out ITracked entry))
                {
                    var created = new Tracked<T> { target = target, original = read(),
                        expected = read(), read = read, write = write };
                    properties.Add(property, created);
                    order.Add(created);
                    entry = created;
                }
                var tracked = (Tracked<T>)entry;
                T current = read();
                // If the user edited a previewed property, keep that edit as the value to restore.
                if (!EqualityComparer<T>.Default.Equals(current, tracked.expected))
                    tracked.original = current;
                tracked.expected = value;
                if (EqualityComparer<T>.Default.Equals(current, value)) return;
                Undo.RecordObject(target, "Thọ UI preview");
                write(value);
                EditorUtility.SetDirty(target);
            }

            private void Active(GameObject go, bool value) => Set(go, "active",
                () => go.activeSelf, go.SetActive, value);
            private void Text(TMP_Text text, string value) => Set(text, "text",
                () => text.text, v => text.text = v, value);
            private void TextColor(TMP_Text text, Color value) => Set(text, "color",
                () => text.color, v => text.color = v, value);
            private void Fill(Image image, float value, Color tint)
            {
                Set(image, "fill", () => image.fillAmount, v => image.fillAmount = v, value);
                Set(image, "color", () => image.color, v => image.color = v, tint);
            }
            private void Texture(RawImage image, Texture value) => Set(image, "texture",
                () => image.texture, v => image.texture = v, value);
            private void Group(CanvasGroup group, bool visible)
            {
                Set(group, "alpha", () => group.alpha, v => group.alpha = v, visible ? 1f : 0f);
                Set(group, "interactable", () => group.interactable,
                    v => group.interactable = v, visible);
                Set(group, "blocksRaycasts", () => group.blocksRaycasts,
                    v => group.blocksRaycasts = v, visible);
            }

            private static T Ref<T>(SerializedObject owner, string field) where T : UnityEngine.Object =>
                owner?.FindProperty(field)?.objectReferenceValue as T;

            internal void Show(Mode selected)
            {
                mode = selected;
                var game = new SerializedObject(manager);
                bool playing = selected == Mode.Gameplay;
                bool final = selected == Mode.FinalGallery;
                Active(Ref<GameObject>(game, "startChoicePanel"), selected == Mode.StartScreen);
                Group(Ref<CanvasGroup>(game, "gameplayHud"), playing);
                Active(Ref<GameObject>(game, "stoneOne"), playing);
                Active(Ref<GameObject>(game, "stoneTwo"), playing);
                Active(Ref<GameObject>(game, "cameraPreviewFrame"), playing);
                Active(Ref<GameObject>(game, "cameraSettingsButton"), selected != Mode.FinalGallery);
                Active(Ref<GameObject>(game, "trackingSettingsButton"), selected != Mode.FinalGallery);
                Active(Ref<GameObject>(game, "resultPanel"), false);

                var photo = Ref<ThoPhotoCapture>(game, "photoCapture");
                var gallery = photo == null ? null : new SerializedObject(photo);
                Active(Ref<GameObject>(gallery, "galleryPanel"), final);
                if (playing) ShowGameplay(game);
                if (final) ShowGallery(gallery);
                SceneView.RepaintAll();
            }

            private void ShowGameplay(SerializedObject game)
            {
                var catalog = Ref<ThoPoseCatalog>(game, "catalog");
                var pose = catalog != null && catalog.poses != null && catalog.poses.Count > 0
                    ? catalog.poses[0] : null;
                leftFigure = Ref<ThoStickFigureGraphic>(game, "leftReference");
                rightFigure = Ref<ThoStickFigureGraphic>(game, "rightReference");
                leftFigure?.Show(pose);
                rightFigure?.Show(pose);
                Text(Ref<TMP_Text>(game, "leftScoreNumber"), "200");
                Text(Ref<TMP_Text>(game, "rightScoreNumber"), "100");
                Text(Ref<TMP_Text>(game, "leftAccuracyNumber"), "68%");
                Text(Ref<TMP_Text>(game, "rightAccuracyNumber"), manager.SoloTestMode ? "SOLO" : "52%");
                Text(Ref<TMP_Text>(game, "playerOneText"), "P1  200 pts  ·  68%");
                Text(Ref<TMP_Text>(game, "playerTwoText"), manager.SoloTestMode ?
                    "P2  Solo test off" : "P2  100 pts  ·  52%");
                Text(Ref<TMP_Text>(game, "roundText"), "ROUND 2/5");
                Text(Ref<TMP_Text>(game, "timerText"), "3s");
                TextColor(Ref<TMP_Text>(game, "timerText"), new Color(0.15f, 0.12f, 0.34f));
                Text(Ref<TMP_Text>(game, "poseNameText"), pose?.poseName ?? "POSE PREVIEW");
                Text(Ref<TMP_Text>(game, "statusText"), "EDITOR PREVIEW · Camera is off");
                Text(Ref<TMP_Text>(game, "leftFeedback"), "CORRECT!");
                Text(Ref<TMP_Text>(game, "rightFeedback"), manager.SoloTestMode ? "SOLO TEST" : "CORRECT!");
                Fill(Ref<Image>(game, "leftAccuracyFill"), 0.68f, new Color(0.18f, 0.58f, 0.42f));
                Fill(Ref<Image>(game, "rightAccuracyFill"), manager.SoloTestMode ? 0f : 0.52f,
                    new Color(0.18f, 0.58f, 0.42f));

                ThoCameraControls controls = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    controls = root.GetComponentInChildren<ThoCameraControls>(true);
                    if (controls != null) break;
                }
                var camera = controls == null ? null : new SerializedObject(controls);
                var image = Ref<RawImage>(camera, "previewImage");
                if (cameraImage == null) cameraImage = Placeholder(320, 180, 0, false);
                Texture(image, cameraImage);
                if (image != null) Active(image.gameObject, true);
            }

            private void ShowGallery(SerializedObject gallery)
            {
                if (gallery == null) return;
                Text(Ref<TMP_Text>(gallery, "galleryTitleText"),
                    manager.SoloTestMode ? "SOLO GAME COMPLETE!" : "PLAYER 1 WINS!");
                Text(Ref<TMP_Text>(gallery, "galleryScoreText"),
                    manager.SoloTestMode ? "SCORE 400" : "P1 400  ·  P2 300");
                Text(Ref<TMP_Text>(gallery, "galleryStatusText"), "Round 1  ·  1/5");
                Text(Ref<TMP_Text>(gallery, "gifStatusText"), "Five-photo GIF preview");
                Text(Ref<TMP_Text>(gallery, "qrStatusText"), "QR PREVIEW · No live download link");
                if (photoImage == null) photoImage = Placeholder(320, 180, 1, false);
                if (gifImage == null) gifImage = Placeholder(320, 180, 2, false);
                if (qrImage == null) qrImage = Placeholder(128, 128, 0, true);
                ShowImage(Ref<RawImage>(gallery, "selectedPhotoImage"), photoImage);
                ShowImage(Ref<RawImage>(gallery, "gifPreviewImage"), gifImage);
                ShowImage(Ref<RawImage>(gallery, "qrImage"), qrImage);
                Active(Ref<GameObject>(gallery, "gifPreviewLabel"), true);
                Active(Ref<GameObject>(gallery, "qrPrompt"), true);
                MakeThumbnails(Ref<RectTransform>(gallery, "galleryThumbnails"));
            }

            private void ShowImage(RawImage image, Texture2D value)
            {
                Texture(image, value);
                if (image != null) Active(image.gameObject, true);
            }

            private void MakeThumbnails(RectTransform parent)
            {
                if (parent == null || thumbnailImages.Count != 0) return;
                for (int i = 0; i < 5; i++)
                {
                    var texture = Placeholder(160, 90, i + 1, false);
                    thumbnailImages.Add(texture);
                    var item = new GameObject("Thọ editor photo preview " + (i + 1),
                        typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                    item.hideFlags = HideFlags.DontSave;
                    item.transform.SetParent(parent, false);
                    item.GetComponent<RawImage>().texture = texture;
                    item.GetComponent<RawImage>().raycastTarget = false;
                    temporary.Add(item);
                }
            }

            private Texture2D Placeholder(int width, int height, int variant, bool qr)
            {
                var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
                result.name = qr ? "Thọ editor QR placeholder" : "Thọ editor photo placeholder";
                result.hideFlags = HideFlags.DontSave;
                var pixels = new Color32[width * height];
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
                {
                    if (qr)
                    {
                        int gx = x * 25 / width, gy = y * 25 / height;
                        bool ink = ((gx * 73 + gy * 47 + gx * gy * 13) % 11) < 5;
                        pixels[y * width + x] = ink ? new Color32(46, 37, 79, 255) :
                            new Color32(255, 249, 231, 255);
                    }
                    else
                    {
                        byte shade = (byte)(y * 60 / height);
                        pixels[y * width + x] = new Color32((byte)(180 + variant * 8 + shade / 3),
                            (byte)(202 + shade / 2), (byte)(182 + shade), 255);
                    }
                }
                result.SetPixels32(pixels);
                result.Apply(false, true);
                temporary.Add(result);
                return result;
            }

            internal void Restore()
            {
                for (int i = order.Count - 1; i >= 0; i--) order[i].Restore();
                leftFigure?.Show(null);
                rightFigure?.Show(null);
                for (int i = temporary.Count - 1; i >= 0; i--)
                    if (temporary[i] != null) UnityEngine.Object.DestroyImmediate(temporary[i]);
                temporary.Clear();
                foreach (var pair in originalRects)
                {
                    var rect = pair.Key;
                    if (rect == null || pair.Value.Matches(rect)) continue;
                    bool manual = false;
                    foreach (var edited in userEditedRects)
                        if (edited != null && (rect == edited || rect.IsChildOf(edited)))
                        { manual = true; break; }
                    if (manual) continue;
                    Undo.RecordObject(rect, "Restore Thọ preview layout");
                    pair.Value.Apply(rect);
                    EditorUtility.SetDirty(rect);
                }
                SceneView.RepaintAll();
            }
        }

        private static readonly Dictionary<ThoPoseGameManager, Session> sessions =
            new Dictionary<ThoPoseGameManager, Session>();

        static ThoUiPreview()
        {
            EditorSceneManager.sceneSaving += RestoreScene;
            EditorApplication.playModeStateChanged += change =>
            {
                if (change == PlayModeStateChange.ExitingEditMode) RestoreAll();
            };
            AssemblyReloadEvents.beforeAssemblyReload += RestoreAll;
            EditorApplication.quitting += RestoreAll;
            Undo.postprocessModifications += NoteManualRectEdits;
        }

        private static UndoPropertyModification[] NoteManualRectEdits(UndoPropertyModification[] changes)
        {
            foreach (var change in changes)
                foreach (var session in sessions.Values)
                    session.NoteManualRectEdit(change.currentValue.target);
            return changes;
        }

        internal static Mode Current(ThoPoseGameManager manager) =>
            manager != null && sessions.TryGetValue(manager, out var session)
                ? session.mode : Mode.SavedLayout;

        internal static void Apply(ThoPoseGameManager manager, Mode mode)
        {
            if (manager == null || Application.isPlaying) return;
            if (mode == Mode.SavedLayout)
            {
                if (sessions.TryGetValue(manager, out var old)) old.Restore();
                sessions.Remove(manager);
                return;
            }
            if (!sessions.TryGetValue(manager, out var current))
                sessions[manager] = current = new Session(manager);
            current.Show(mode);
        }

        private static void RestoreScene(Scene scene, string path)
        {
            var remove = new List<ThoPoseGameManager>();
            foreach (var pair in sessions)
                if (pair.Value.scene == scene)
                { pair.Value.Restore(); remove.Add(pair.Key); }
            foreach (var manager in remove) sessions.Remove(manager);
        }

        private static void RestoreAll()
        {
            foreach (var session in sessions.Values) session.Restore();
            sessions.Clear();
        }
    }
}
#endif
