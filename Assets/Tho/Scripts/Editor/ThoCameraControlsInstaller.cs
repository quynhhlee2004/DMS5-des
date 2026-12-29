#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using DMS5.Tho;
using Mediapipe.Unity.Sample.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MediaScreen = Mediapipe.Unity.Screen;

namespace DMS5.Tho.Editor
{
    public static class ThoCameraControlsInstaller
    {
        private const string ScenePath = "Assets/Tho/Scenes/Tho_PoseGame.unity";
        private static readonly Color Ink = new Color(0.15f,0.12f,0.34f,1f);
        private static readonly Color Cream = new Color(1f,0.96f,0.82f,0.96f);

        public static void InstallBatch()
        {
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            Install();
        }

        [MenuItem("Tools/Thọ/Install camera overlay in current scene")]
        public static void Install()
        {
            Scene scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath){Debug.LogError("Open the existing Tho_PoseGame scene first.");return;}
            if(Find(scene,"Tho Camera Controls")!=null){Debug.Log("Thọ camera overlay already installed.");return;}
            var mediaScreen=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<MediaScreen>(true)).FirstOrDefault();
            if(mediaScreen==null)throw new Exception("Original MediaPipe Screen component not found");
            var raw=new SerializedObject(mediaScreen).FindProperty("_screen")?.objectReferenceValue as RawImage;
            if(raw==null)throw new Exception("Original MediaPipe RawImage reference not found");
            ModalButton cameraButton=null,poseButton=null;
            foreach(var button in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<ModalButton>(true)))
            {
                var contents=new SerializedObject(button).FindProperty("_contents")?.objectReferenceValue as GameObject;
                if(contents==null)continue;
                if(contents.name.Contains("ImageSource Config Window"))cameraButton=button;
                if(contents.name.Contains("Pose Landmark Detection Config Window"))poseButton=button;
            }
            if(cameraButton==null || poseButton==null)throw new Exception("Original MediaPipe settings buttons not found");
            var modal=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Modal>(true)).FirstOrDefault();
            var modalCanvas=modal?.GetComponent<Canvas>();
            if(modalCanvas==null)throw new Exception("Original MediaPipe modal canvas not found");

            var root=NewRect("Tho Camera Controls",null,Vector2.zero,Vector2.zero);
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.sizeDelta=Vector2.zero;
            var canvas=root.gameObject.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting=true;canvas.sortingOrder=25;
            var scaler=root.gameObject.AddComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight=0.5f;
            root.gameObject.AddComponent<GraphicRaycaster>();
            var component=root.gameObject.AddComponent<ThoCameraControls>();
            var frame=NewRect("Camera Preview Frame",root,Vector2.zero,new Vector2(338,250));
            frame.anchorMin=frame.anchorMax=new Vector2(0,1);frame.pivot=new Vector2(0,1);
            frame.anchoredPosition=new Vector2(22,-22);
            var panel=frame.gameObject.AddComponent<Image>();panel.color=Cream;panel.raycastTarget=false;
            var viewport=NewRect("Preview Bounds",frame,new Vector2(0,-14),new Vector2(314,177));
            viewport.anchorMin=viewport.anchorMax=new Vector2(0.5f,1);viewport.pivot=new Vector2(0.5f,1);
            var preview=NewRect("Shared Webcam Preview",viewport,Vector2.zero,new Vector2(300,170));
            preview.anchorMin=preview.anchorMax=preview.pivot=new Vector2(0.5f,0.5f);
            var previewRaw=preview.gameObject.AddComponent<RawImage>();previewRaw.raycastTarget=false;
            previewRaw.color=Color.white;
            var cameraUI=Button(frame,"Camera Settings",new Vector2(-83,-198),new Vector2(156,48),"CAMERA");
            var poseUI=Button(frame,"Pose Settings",new Vector2(83,-198),new Vector2(156,48),"TRACKING");
            var so=new SerializedObject(component);
            Set(so,"mediaPipeScreenImage",raw);Set(so,"previewImage",previewRaw);
            Set(so,"previewBounds",viewport);Set(so,"imageSourceSettings",cameraButton);
            Set(so,"poseLandmarkSettings",poseButton);so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(cameraUI.onClick,component.OpenCameraSettings);
            UnityEventTools.AddPersistentListener(poseUI.onClick,component.OpenPoseSettings);
            var mediaPipeCanvas=modalCanvas.transform.parent.GetComponentInParent<Canvas>();
            if(mediaPipeCanvas==null)throw new Exception("Original MediaPipe parent canvas not found");
            mediaPipeCanvas.renderMode=RenderMode.ScreenSpaceOverlay;
            PrefabUtility.RecordPrefabInstancePropertyModifications(mediaPipeCanvas);
            modalCanvas.overrideSorting=true;
            modalCanvas.sortingOrder=100;
            PrefabUtility.RecordPrefabInstancePropertyModifications(modalCanvas);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ] Camera preview and original MediaPipe settings controls saved in Tho_PoseGame.");
        }
        [MenuItem("Tools/Thọ/Validate camera overlay")]
        public static void Validate()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var overlay=Find(scene,"Tho Camera Controls");
            var controls=overlay?.GetComponent<ThoCameraControls>();
            if(controls==null)throw new Exception("Camera overlay missing");
            var so=new SerializedObject(controls);
            foreach(var field in new[]{"mediaPipeScreenImage","previewImage","previewBounds","imageSourceSettings","poseLandmarkSettings"})
                if(so.FindProperty(field)?.objectReferenceValue==null)throw new Exception("Missing camera overlay reference: "+field);
            var modal=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Modal>(true)).First();
            var modalCanvas=modal.GetComponent<Canvas>();
            var mediaPipeCanvas=modalCanvas.transform.parent.GetComponentInParent<Canvas>();
            if(mediaPipeCanvas==null || mediaPipeCanvas.renderMode!=RenderMode.ScreenSpaceOverlay ||
                !modalCanvas.overrideSorting || modalCanvas.sortingOrder<=overlay.GetComponent<Canvas>().sortingOrder ||
                modal.GetComponent<GraphicRaycaster>()==null)
                throw new Exception("Camera settings modal is below gameplay overlay");
            if(overlay.GetComponent<Canvas>().sortingOrder<=10)throw new Exception("Camera controls below Thọ art");
            if(Find(scene,"Stone P1")==null || Find(scene,"Stone P2")==null || Find(scene,"Tho_Gameplay")==null)
                throw new Exception("Existing gameplay or stones missing");
            Debug.Log("[Thọ] Camera overlay validated: original source texture, both original settings dialogs, modal sorting, stones and gameplay.");
        }
        [MenuItem("Tools/Thọ/Diagnose live camera button")]
        public static void DiagnoseLiveCameraButton()
        {
            if(!Application.isPlaying){Debug.LogWarning("Enter Play mode before diagnosing the camera button.");return;}
            var scene=SceneManager.GetActiveScene();
            var button=Find(scene,"Camera Settings")?.GetComponent<Button>();
            var controls=Find(scene,"Tho Camera Controls")?.GetComponent<ThoCameraControls>();
            if(button==null || controls==null || EventSystem.current==null)throw new Exception("Live camera button or EventSystem missing");
            var rect=button.GetComponent<RectTransform>();
            var point=RectTransformUtility.WorldToScreenPoint(null,rect.TransformPoint(rect.rect.center));
            var eventData=new PointerEventData(EventSystem.current){position=point};
            var hits=new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData,hits);
            Debug.Log($"[Thọ] CAMERA center {point}; top UI hits: {string.Join(" > ",hits.Take(8).Select(h=>h.gameObject.name))}");
            controls.OpenCameraSettings();
            var modal=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Modal>(true)).First();
            var canvas=modal.GetComponent<Canvas>();
            Debug.Log($"[Thọ] Modal active={modal.gameObject.activeSelf}, children={modal.transform.childCount}, parent mode={canvas.rootCanvas.renderMode}, order={canvas.sortingOrder}, raycaster={modal.GetComponent<GraphicRaycaster>()?.isActiveAndEnabled}");
        }
        private static GameObject Find(Scene scene,string name)
        {foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name==name)return t.gameObject;return null;}
        private static void Set(SerializedObject so,string name,UnityEngine.Object value)
        {var p=so.FindProperty(name);if(p==null)throw new Exception("Missing field "+name);p.objectReferenceValue=value;}
        private static RectTransform NewRect(string name,Transform parent,Vector2 pos,Vector2 size)
        {var go=new GameObject(name,typeof(RectTransform));go.layer=5;var rt=go.GetComponent<RectTransform>();
         if(parent!=null)rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=new Vector2(0.5f,0.5f);rt.pivot=new Vector2(0.5f,0.5f);
         rt.anchoredPosition=pos;rt.sizeDelta=size;rt.localScale=Vector3.one;return rt;}
        private static Button Button(Transform parent,string name,Vector2 pos,Vector2 size,string label)
        {var rt=NewRect(name,parent,pos,size);rt.anchorMin=rt.anchorMax=new Vector2(0.5f,1);rt.pivot=new Vector2(0.5f,1);
         var image=rt.gameObject.AddComponent<Image>();image.color=new Color(0.24f,0.22f,0.48f,1f);
         var button=rt.gameObject.AddComponent<Button>();button.targetGraphic=image;
         var text=NewRect(label+" Label",rt,Vector2.zero,size);text.anchorMin=Vector2.zero;text.anchorMax=Vector2.one;text.sizeDelta=Vector2.zero;
         var tmp=text.gameObject.AddComponent<TextMeshProUGUI>();tmp.font=TMP_Settings.defaultFontAsset;tmp.text=label;
         tmp.fontSize=22;tmp.color=Cream;tmp.alignment=TextAlignmentOptions.Center;tmp.raycastTarget=false;return button;}
    }
}
#endif
