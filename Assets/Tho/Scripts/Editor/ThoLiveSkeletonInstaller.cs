#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DMS5.Tho.Editor
{
    public static class ThoLiveSkeletonInstaller
    {
        private const string ScenePath = "Assets/Tho/Scenes/Tho_PoseGame.unity";

        [MenuItem("Tools/Thọ/Install live skeleton overlay")]
        public static void Install()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RectTransform preview = Find(scene, "Shared Webcam Preview")?.GetComponent<RectTransform>();
            RectTransform bounds = Find(scene, "Preview Bounds")?.GetComponent<RectTransform>();
            var controls = Find(scene, "Tho Camera Controls")?.GetComponent<ThoCameraControls>();
            var runner = Find(scene, "Solution")?.GetComponent<ThoPoseLandmarkerRunner>();
            if (preview == null || bounds == null || controls == null || runner == null)
                throw new Exception("Existing Thọ camera or tracking components are missing");
            var overlay = Find(scene, "Live Skeleton Bounds")?.GetComponent<RectTransform>();
            if (overlay == null)
            {
                overlay = NewRect("Live Skeleton Bounds", bounds);
                overlay.anchorMin = overlay.anchorMax = overlay.pivot = new Vector2(0.5f,0.5f);
                overlay.sizeDelta = preview.sizeDelta;
                var first = Skeleton(overlay,"Live Skeleton P1",runner,1,new Color(0.18f,0.95f,0.95f,0.95f));
                var second = Skeleton(overlay,"Live Skeleton P2",runner,2,new Color(1f,0.35f,0.55f,0.95f));
                var settings = new SerializedObject(controls);
                settings.FindProperty("skeletonBounds").objectReferenceValue = overlay;
                settings.FindProperty("playerOneSkeleton").objectReferenceValue = first;
                settings.FindProperty("playerTwoSkeleton").objectReferenceValue = second;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ] Two smoothed, independently colored skeletons installed over the existing preview.");
        }

        [MenuItem("Tools/Thọ/Validate live skeleton overlay")]
        public static void Validate()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var controls = Find(scene,"Tho Camera Controls")?.GetComponent<ThoCameraControls>();
            var settings = new SerializedObject(controls);
            foreach (string field in new[] {"skeletonBounds","playerOneSkeleton","playerTwoSkeleton"})
                if (settings.FindProperty(field)?.objectReferenceValue == null)
                    throw new Exception("Missing skeleton reference: "+field);
            var bounds = Find(scene,"Preview Bounds")?.GetComponent<RectTransform>();
            if (Mathf.Abs(bounds.sizeDelta.x-900f)>1f || Mathf.Abs(bounds.sizeDelta.y-650f)>1f)
                throw new Exception("Preview bounds are not 900 x 650");
            foreach (string name in new[] {"Live Skeleton P1","Live Skeleton P2"})
                if (Find(scene,name)?.GetComponent<ThoLiveSkeletonGraphic>() == null)
                    throw new Exception("Skeleton graphic missing: "+name);
            Debug.Log("[Thọ] Wide preview and both live skeleton references validated.");
        }

        private static ThoLiveSkeletonGraphic Skeleton(RectTransform parent,string name,ThoPoseLandmarkerRunner runner,int player,Color color)
        {
            var rect = NewRect(name,parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var graphic = rect.gameObject.AddComponent<ThoLiveSkeletonGraphic>();
            graphic.color = color;
            graphic.raycastTarget = false;
            var settings = new SerializedObject(graphic);
            settings.FindProperty("runner").objectReferenceValue = runner;
            settings.FindProperty("player").intValue = player;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return graphic;
        }

        private static RectTransform NewRect(string name,Transform parent)
        {
            var go = new GameObject(name,typeof(RectTransform));
            go.layer=5;
            var rect=go.GetComponent<RectTransform>();
            rect.SetParent(parent,false);
            return rect;
        }

        private static GameObject Find(Scene scene,string name) => scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(transform => transform.name == name)?.gameObject;
    }
}
#endif
