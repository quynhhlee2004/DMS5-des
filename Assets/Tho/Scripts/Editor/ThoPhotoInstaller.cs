#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DMS5.Tho.Editor
{
    public static class ThoPhotoInstaller
    {
        private const string ScenePath="Assets/Tho/Scenes/Tho_PoseGame.unity";
        private static readonly Color Cream=new Color(1f,0.96f,0.83f,0.98f);
        private static readonly Color Indigo=new Color(0.15f,0.12f,0.34f,1f);
        private static readonly Color Rose=new Color(0.95f,0.65f,0.74f,1f);

        [MenuItem("Tools/Thọ/Install photo gallery in existing scene")]
        public static void Install()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var canvas=Find(scene,"Tho Camera Controls")?.transform;
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var controls=canvas?.GetComponent<ThoCameraControls>();
            if(canvas==null || manager==null || controls==null)throw new Exception("Existing Thọ scene missing camera or game manager");
            if(Find(scene,"Tho Photo Capture")!=null){Validate();Debug.Log("[Thọ] Photo module already installed.");return;}
            if(Find(scene,"P1 Festival Score")!=null)
                throw new Exception("Festival UI exists without its photo module; inspect this partial scene before installing.");
            var moduleRect=Rect("Tho Photo Capture",canvas,Vector2.zero,Vector2.zero);
            Stretch(moduleRect);
            var module=moduleRect.gameObject.AddComponent<ThoPhotoCapture>();
            var camSettings=new SerializedObject(controls);
            var mediaScreen=camSettings.FindProperty("mediaPipeScreenImage").objectReferenceValue as RawImage;
            if(mediaScreen==null)throw new Exception("Existing MediaPipe screen image missing");
            var gallery=Panel(moduleRect,"Final Photo Gallery",new Vector2(0,-22),new Vector2(1040,870),Cream);
            var galleryTitle=Text(gallery,"Gallery Title",new Vector2(0,398),new Vector2(960,52),"Souvenir photos",34);
            var status=Text(gallery,"Gallery Status",new Vector2(0,335),new Vector2(900,40),"",23);
            var selected=Raw(gallery,"Selected Gallery Photo",new Vector2(0,60),new Vector2(680,470),out var selectedAspect);
            var thumbnails=Rect("Gallery Thumbnails",gallery,new Vector2(0,-262),new Vector2(970,130));
            var grid=thumbnails.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize=new Vector2(180,120);grid.spacing=new Vector2(12,0);
            grid.childAlignment=TextAnchor.MiddleCenter;
            var previous=Button(gallery,"Previous Photo",new Vector2(-440,-370),new Vector2(130,48),"PREV");
            var next=Button(gallery,"Next Photo",new Vector2(-290,-370),new Vector2(130,48),"NEXT");
            var save=Button(gallery,"Save Photo",new Vector2(290,-370),new Vector2(130,48),"SAVE");
            var delete=Button(gallery,"Delete Photo",new Vector2(440,-370),new Vector2(130,48),"DELETE");
            var restart=Button(gallery,"Restart From Gallery",new Vector2(0,-370),new Vector2(150,48),"RESTART");
            gallery.gameObject.SetActive(false);

            var so=new SerializedObject(module);
            Set(so,"mediaPipeScreenImage",mediaScreen);
            Set(so,"galleryPanel",gallery.gameObject);Set(so,"galleryTitleText",galleryTitle);Set(so,"galleryThumbnails",thumbnails);
            Set(so,"selectedPhotoImage",selected);Set(so,"selectedPhotoAspect",selectedAspect);
            Set(so,"galleryStatusText",status);Set(so,"previousButton",previous);Set(so,"nextButton",next);
            Set(so,"saveButton",save);Set(so,"deleteButton",delete);
            Set(so,"galleryRestartButton",restart);Set(so,"gameManager",manager);
            so.ApplyModifiedPropertiesWithoutUndo();
            var game=new SerializedObject(manager);
            Set(game,"photoCapture",module);
            game.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            ThoFestivalUiInstaller.Install();
            Validate();
            Debug.Log("[Thọ] Current round-end photo gallery installed in existing scene.");
        }

        [MenuItem("Tools/Thọ/Validate photo sequence and gallery")]
        public static void Validate()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var module=Find(scene,"Tho Photo Capture")?.GetComponent<ThoPhotoCapture>();
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            if(module==null || manager==null)throw new Exception("Photo module missing");
            var so=new SerializedObject(module);
            foreach(string name in new[]{"mediaPipeScreenImage","galleryPanel","galleryScoreText",
                "galleryThumbnails","selectedPhotoImage","saveButton","deleteButton",
                "galleryRestartButton","gameManager","qrImage","gifPreviewImage"})
                if(so.FindProperty(name)?.objectReferenceValue==null)throw new Exception("Photo reference missing: "+name);
            if(new SerializedObject(manager).FindProperty("photoCapture").objectReferenceValue!=module)
                throw new Exception("Game manager does not own photo sequence");
            if(module.PhotoEnabled || module.CanCapture(false) ||
                Find(scene,"P1 Photo Consent")!=null || Find(scene,"P2 Photo Consent")!=null ||
                Find(scene,"P1 Network Share Consent")!=null || Find(scene,"P2 Network Share Consent")!=null)
                throw new Exception("Photo start choice or obsolete consent controls are incorrect");
            Debug.Log("[Thọ] Photo start choice defaults off; old consent controls removed; final gallery references validated.");
        }

        public static void ValidateAll()
        {
            ThoCameraControlsInstaller.Validate();
            ThoLiveSkeletonInstaller.Validate();
            Validate();
            ThoMvpSceneInstaller.ValidateSavedMvp();
            ThoFestivalUiInstaller.Validate();
            Debug.Log("[Thọ] Combined scene validation passed.");
        }

        [MenuItem("Tools/Thọ/Add gallery restart control")]
        public static void AddGalleryRestart()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var gallery=Find(scene,"Final Photo Gallery")?.transform;
            var module=Find(scene,"Tho Photo Capture")?.GetComponent<ThoPhotoCapture>();
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            if(gallery==null || module==null || manager==null)throw new Exception("Existing Thọ gallery is missing");
            var restart=Find(scene,"Restart From Gallery")?.GetComponent<Button>() ??
                Button(gallery,"Restart From Gallery",new Vector2(0,-370),new Vector2(150,48),"RESTART");
            var so=new SerializedObject(module);
            Set(so,"galleryRestartButton",restart);
            Set(so,"gameManager",manager);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ] Gallery restart control connected in existing scene.");
        }

        private static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0.5f,0.5f);
            rect.anchoredPosition=position;rect.sizeDelta=size;rect.localScale=Vector3.one;
            return rect;
        }
        private static void Stretch(RectTransform rect)
        {rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;}
        private static RectTransform Panel(Transform parent,string name,Vector2 position,Vector2 size,Color color)
        {var rect=Rect(name,parent,position,size);var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;return rect;}
        private static TextMeshProUGUI Text(Transform parent,string name,Vector2 position,Vector2 size,string text,int fontSize)
        {var rect=Rect(name,parent,position,size);var tmp=rect.gameObject.AddComponent<TextMeshProUGUI>();tmp.font=TMP_Settings.defaultFontAsset;
         tmp.text=text;tmp.fontSize=fontSize;tmp.color=Indigo;tmp.alignment=TextAlignmentOptions.Center;tmp.raycastTarget=false;return tmp;}
        private static Button Button(Transform parent,string name,Vector2 position,Vector2 size,string label)
        {var rect=Panel(parent,name,position,size,Rose);var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=rect.GetComponent<Image>();
         rect.GetComponent<Image>().raycastTarget=true;Text(rect,label+" Label",Vector2.zero,size,label,20);return button;}
        private static RawImage Raw(Transform parent,string name,Vector2 position,Vector2 size,out AspectRatioFitter fitter)
        {var bounds=Rect(name+" Bounds",parent,position,size);var rect=Rect(name,bounds,Vector2.zero,size);
         var image=rect.gameObject.AddComponent<RawImage>();image.raycastTarget=false;
         fitter=rect.gameObject.AddComponent<AspectRatioFitter>();fitter.aspectMode=AspectRatioFitter.AspectMode.FitInParent;fitter.aspectRatio=16f/9f;return image;}
        private static void Set(SerializedObject so,string name,UnityEngine.Object value)
        {var property=so.FindProperty(name);if(property==null)throw new Exception("Missing field "+name);property.objectReferenceValue=value;}
        private static GameObject Find(Scene scene,string name)=>scene.GetRootGameObjects()
            .SelectMany(root=>root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(t=>t.name==name)?.gameObject;
    }
}
#endif
