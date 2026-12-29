#if UNITY_EDITOR
using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DMS5.Tho.Editor
{
    public static class ThoFestivalUiInstaller
    {
        private const string ScenePath="Assets/Tho/Scenes/Tho_PoseGame.unity";
        private static readonly Color Ink=new Color(0.16f,0.12f,0.31f);
        private static readonly Color Red=new Color(0.70f,0.12f,0.19f);
        private static readonly Color Jade=new Color(0.10f,0.50f,0.39f);
        private static readonly Color Gold=new Color(0.80f,0.55f,0.18f);

        [MenuItem("Tools/Thọ/Polish existing scene UI")]
        public static void Install()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var gameplay=Find(scene,"Tho_Gameplay")?.transform;
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var photo=Find(scene,"Tho Photo Capture")?.GetComponent<ThoPhotoCapture>();
            var gallery=Find(scene,"Final Photo Gallery")?.GetComponent<RectTransform>();
            if(gameplay==null || manager==null || photo==null || gallery==null)
                throw new Exception("Existing Thọ UI components missing");
            if(Find(scene,"P1 Festival Score")!=null)
            {
                UpgradeStartAndFinal();
                Debug.Log("[Thọ UI] Existing festival UI verified.");
                return;
            }

            var p1=ScorePanel(gameplay,"P1 Festival Score",new Vector2(-750,315),"PLAYER 1",Red,
                out var p1Score,out var p1Accuracy,out var p1Fill);
            var p2=ScorePanel(gameplay,"P2 Festival Score",new Vector2(750,315),"PLAYER 2",Jade,
                out var p2Score,out var p2Accuracy,out var p2Fill);
            Find(scene,"P1 Score and Accuracy")?.SetActive(false);
            Find(scene,"P2 Score and Accuracy")?.SetActive(false);
            var roundFrame=Frame(gameplay,"Round Header Frame",new Vector2(0,453),new Vector2(580,166));
            roundFrame.SetAsFirstSibling();
            PlaceText(scene,"Round",new Vector2(-120,475),new Vector2(260,65),36);
            PlaceText(scene,"Timer",new Vector2(155,465),new Vector2(190,100),82);
            PlaceText(scene,"Target Pose Name",new Vector2(0,388),new Vector2(520,55),38);
            PlaceText(scene,"Detection and Round Status",new Vector2(0,345),new Vector2(740,40),24);
            PlaceText(scene,"P1 Hold Feedback",new Vector2(-750,-428),new Vector2(350,55),32);
            PlaceText(scene,"P2 Hold Feedback",new Vector2(750,-428),new Vector2(350,55),32);

            var cameraFrame=Find(scene,"Camera Preview Frame")?.GetComponent<RectTransform>();
            if(cameraFrame!=null)DecorateExisting(cameraFrame,"Gold Camera Frame");
            DecorateExisting(gallery,"Gallery Festival Frame");
            gallery.sizeDelta=new Vector2(1440,940);
            gallery.anchoredPosition=new Vector2(0,-5);
            PlaceText(scene,"Gallery Title",new Vector2(0,420),new Vector2(1340,58),38);
            PlaceText(scene,"Gallery Status",new Vector2(0,355),new Vector2(1280,40),25);
            Place(scene,"Selected Gallery Photo Bounds",new Vector2(-345,93),new Vector2(550,330));
            Place(scene,"Gallery Thumbnails",new Vector2(330,-230),new Vector2(625,122));
            var grid=Find(scene,"Gallery Thumbnails")?.GetComponent<GridLayoutGroup>();
            if(grid!=null){grid.cellSize=new Vector2(112,100);grid.spacing=new Vector2(10,0);}
            MoveButton(scene,"Previous Photo",-555,-415);
            MoveButton(scene,"Next Photo",-395,-415);
            MoveButton(scene,"Restart From Gallery",0,-415);
            MoveButton(scene,"Save Photo",395,-415);
            MoveButton(scene,"Delete Photo",555,-415);

            var gifBounds=Rect(gallery,"GIF Preview Bounds",new Vector2(-345,-252),new Vector2(340,180));
            var gifImage=Raw(gifBounds,"Animated GIF Preview",out var gifAspect);
            var gifLabel=Text(gallery,"GIF Preview Label",new Vector2(-345,-355),new Vector2(350,40),
                "ANIMATED SOUVENIR",22,Ink);
            var gifStatus=Text(gallery,"GIF Status",new Vector2(-345,-380),new Vector2(350,36),
                "Waiting for photos",19,Ink);
            var saveGif=Button(gallery,"Save GIF",new Vector2(-185,-415),new Vector2(145,50),"SAVE GIF");
            var qrBounds=Rect(gallery,"QR Download Bounds",new Vector2(345,90),new Vector2(280,280));
            var qrImage=Raw(qrBounds,"Session QR",out _);
            var qrPrompt=Text(gallery,"QR Prompt",new Vector2(345,286),new Vector2(590,40),
                "SCAN TO DOWNLOAD YOUR MEMORIES",23,Ink);
            var qrStatus=Text(gallery,"QR Status",new Vector2(345,-85),new Vector2(580,52),
                "Preparing private QR…",20,Ink);
            var deleteSession=Button(gallery,"Delete Session Media",new Vector2(185,-415),
                new Vector2(160,50),"DELETE ALL");

            var game=new SerializedObject(manager);
            Set(game,"leftScoreNumber",p1Score);Set(game,"rightScoreNumber",p2Score);
            Set(game,"leftAccuracyNumber",p1Accuracy);Set(game,"rightAccuracyNumber",p2Accuracy);
            Set(game,"leftAccuracyFill",p1Fill);Set(game,"rightAccuracyFill",p2Fill);
            game.ApplyModifiedPropertiesWithoutUndo();
            var photoSo=new SerializedObject(photo);
            Set(photoSo,"gifPreviewImage",gifImage);Set(photoSo,"gifPreviewAspect",gifAspect);
            Set(photoSo,"gifStatusText",gifStatus);Set(photoSo,"saveGifButton",saveGif);
            Set(photoSo,"gifPreviewLabel",gifLabel.gameObject);Set(photoSo,"qrPrompt",qrPrompt.gameObject);
            Set(photoSo,"qrImage",qrImage);Set(photoSo,"qrStatusText",qrStatus);
            Set(photoSo,"deleteSessionButton",deleteSession);
            photoSo.ApplyModifiedPropertiesWithoutUndo();
            foreach(string name in new[]{"Target pose P1","Target pose P2"})
            {
                var figure=Find(scene,name)?.GetComponent<ThoStickFigureGraphic>();
                if(figure==null)continue;
                var so=new SerializedObject(figure);
                so.FindProperty("lineThickness").floatValue=18f;
                so.FindProperty("headRadius").floatValue=33f;
                so.FindProperty("padding").floatValue=0.16f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            UpgradeStartAndFinal();
            Debug.Log("[Thọ UI] Existing scene polished with festival score panels, camera frame, thick references, GIF and QR controls.");
        }

        [MenuItem("Tools/Thọ/Validate festival UI")]
        public static void Validate()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var photo=Find(scene,"Tho Photo Capture")?.GetComponent<ThoPhotoCapture>();
            if(manager==null || photo==null || Find(scene,"P1 Festival Score")==null ||
                Find(scene,"P2 Festival Score")==null || Find(scene,"Gold Camera Frame")==null ||
                Find(scene,"Gallery Festival Frame")==null)
                throw new Exception("Festival UI missing from existing scene");
            var game=new SerializedObject(manager);
            foreach(string field in new[]{"leftScoreNumber","rightScoreNumber","leftAccuracyNumber",
                "rightAccuracyNumber","leftAccuracyFill","rightAccuracyFill",
                "startChoicePanel","startWithPhotosButton","playWithoutPhotosButton",
                "gameplayHud","stoneOne","stoneTwo","cameraPreviewFrame",
                "cameraSettingsButton","trackingSettingsButton"})
                if(game.FindProperty(field)?.objectReferenceValue==null)throw new Exception("Missing UI: "+field);
            var souvenirs=new SerializedObject(photo);
            foreach(string field in new[]{"gifPreviewImage","gifStatusText","saveGifButton",
                "galleryScoreText","gifPreviewLabel","qrImage","qrPrompt","qrStatusText",
                "deleteSessionButton"})
                if(souvenirs.FindProperty(field)?.objectReferenceValue==null)
                    throw new Exception("Missing souvenir UI: "+field);
            if(Find(scene,"P1 Photo Consent")!=null || Find(scene,"P2 Photo Consent")!=null ||
               Find(scene,"P1 Network Share Consent")!=null ||
               Find(scene,"P2 Network Share Consent")!=null)
                throw new Exception("Obsolete consent checkboxes remain");
            foreach(string name in new[]{"Target pose P1","Target pose P2"})
            {
                var figure=Find(scene,name)?.GetComponent<ThoStickFigureGraphic>();
                if(figure==null || new SerializedObject(figure).FindProperty("lineThickness").floatValue<16f)
                    throw new Exception("Reference figure remains too thin: "+name);
            }
            var camera=Find(scene,"Camera Preview Frame")?.GetComponent<RectTransform>();
            var left=Find(scene,"P1 Festival Score")?.GetComponent<RectTransform>();
            var right=Find(scene,"P2 Festival Score")?.GetComponent<RectTransform>();
            var header=Find(scene,"Round Header Frame")?.GetComponent<RectTransform>();
            var gallery=Find(scene,"Final Photo Gallery")?.GetComponent<RectTransform>();
            if(camera==null || left==null || right==null || header==null || gallery==null ||
               left.anchoredPosition.x+left.rect.width*0.5f>=camera.anchoredPosition.x-camera.rect.width*0.5f ||
               right.anchoredPosition.x-right.rect.width*0.5f<=camera.anchoredPosition.x+camera.rect.width*0.5f ||
               header.anchoredPosition.y-header.rect.height*0.5f<=camera.anchoredPosition.y+camera.rect.height*0.5f ||
               gallery.rect.width>1920f || gallery.rect.height>1080f)
                throw new Exception("1920×1080 layout regions overlap or exceed canvas");
            var hud=game.FindProperty("gameplayHud").objectReferenceValue as CanvasGroup;
            var overlay=Find(scene,"Tho Camera Controls")?.GetComponent<Canvas>();
            var eventSystem=Find(scene,"EventSystem")?.GetComponent<EventSystem>();
            if(hud==null || hud.alpha!=0f || hud.blocksRaycasts ||
                Find(scene,"Tho Start Choice Panel")?.activeSelf!=true ||
                gallery.gameObject.activeSelf || camera.gameObject.activeSelf ||
                overlay==null || overlay.GetComponent<GraphicRaycaster>()==null ||
                eventSystem==null || eventSystem.GetComponent<BaseInputModule>()==null)
                throw new Exception("Screen visibility or pointer input setup is incorrect");
            foreach(var graphic in overlay.GetComponentsInChildren<ThoFestivalFrameGraphic>(true))
                if(graphic.raycastTarget)throw new Exception("Decorative frame intercepts pointer input");
            Debug.Log("[Thọ UI] 1920×1080 bounds, separate start/final screens, raycasters, inactive decorative raycasts, and thick references validated.");
        }

        [MenuItem("Tools/Thọ/Upgrade start and final screens")]
        public static void UpgradeStartAndFinal()
        {
            Scene scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var photo=Find(scene,"Tho Photo Capture")?.GetComponent<ThoPhotoCapture>();
            var overlay=Find(scene,"Tho Camera Controls")?.GetComponent<Canvas>();
            var gameplay=Find(scene,"Tho_Gameplay")?.GetComponent<RectTransform>();
            var gallery=Find(scene,"Final Photo Gallery")?.GetComponent<RectTransform>();
            var stone1=Find(scene,"Stone P1");
            var stone2=Find(scene,"Stone P2");
            var cameraFrame=Find(scene,"Camera Preview Frame");
            if(manager==null || photo==null || overlay==null || gameplay==null ||
                gallery==null || stone1==null || stone2==null || cameraFrame==null)
                throw new Exception("Existing Thọ scene references missing");
            if(Find(scene,"Tho Start Choice Panel")!=null)
            {
                WireSettingsButtons(scene,manager);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[Thọ UI] Existing start and final screens updated.");
                return;
            }

            foreach(string oldName in new[]{"P1 Photo Consent","P2 Photo Consent",
                "P1 Network Share Consent","P2 Network Share Consent","Photo consent instructions",
                "Photo Countdown Panel","Captured Photo Preview Panel","Camera Flash"})
            {
                var old=Find(scene,oldName);
                if(old!=null)UnityEngine.Object.DestroyImmediate(old);
            }
            var hud=gameplay.GetComponent<CanvasGroup>();
            if(hud==null)hud=gameplay.gameObject.AddComponent<CanvasGroup>();
            hud.alpha=0f;hud.interactable=false;hud.blocksRaycasts=false;
            stone1.SetActive(false);stone2.SetActive(false);cameraFrame.SetActive(false);
            gallery.gameObject.SetActive(false);
            Find(scene,"Final Result Panel")?.SetActive(false);

            var start=Frame(overlay.transform,"Tho Start Choice Panel",Vector2.zero,new Vector2(850,570));
            start.SetAsLastSibling();
            Text(start,"Start Heading",new Vector2(0,205),new Vector2(750,76),
                "THỌ POSE MATCH",54,Ink);
            Text(start,"Start Description",new Vector2(0,85),new Vector2(750,110),
                "Five poses · five seconds each\nOne clean souvenir photo after every round",30,Ink);
            Text(start,"Agreement Notice",new Vector2(0,-30),new Vector2(750,95),
                "A GIF and private local QR will be available for 30 minutes.\nStart only after everyone in the camera agrees.",25,Ink);
            var startPhotos=Button(start,"Start Game With Photos",new Vector2(0,-145),
                new Vector2(430,70),"START GAME · PHOTOS");
            var noPhotos=Button(start,"Play Without Photos",new Vector2(0,-240),
                new Vector2(430,68),"PLAY WITHOUT PHOTOS");
            startPhotos.GetComponent<Image>().color=new Color(0.92f,0.70f,0.36f);
            noPhotos.GetComponent<Image>().color=new Color(0.73f,0.88f,0.78f);

            var game=new SerializedObject(manager);
            Set(game,"startChoicePanel",start.gameObject);
            Set(game,"startWithPhotosButton",startPhotos);
            Set(game,"playWithoutPhotosButton",noPhotos);
            Set(game,"gameplayHud",hud);
            Set(game,"stoneOne",stone1);
            Set(game,"stoneTwo",stone2);
            Set(game,"cameraPreviewFrame",cameraFrame);
            Set(game,"cameraSettingsButton",Find(scene,"Camera Settings"));
            Set(game,"trackingSettingsButton",Find(scene,"Pose Settings"));
            game.ApplyModifiedPropertiesWithoutUndo();

            Place(scene,"Gallery Title",new Vector2(0,409),new Vector2(1300,70));
            var title=Find(scene,"Gallery Title")?.GetComponent<TMP_Text>();
            if(title!=null){title.fontSize=49;title.fontStyle=FontStyles.Bold;}
            var finalScores=Text(gallery,"Final Score Line",new Vector2(0,345),
                new Vector2(1250,52),"",38,Ink);
            Place(scene,"Gallery Status",new Vector2(-350,284),new Vector2(545,38));
            Place(scene,"Selected Gallery Photo Bounds",new Vector2(-350,100),new Vector2(520,310));
            Place(scene,"GIF Preview Bounds",new Vector2(-350,-154),new Vector2(355,170));
            Place(scene,"GIF Preview Label",new Vector2(-350,-252),new Vector2(370,30));
            Place(scene,"GIF Status",new Vector2(-350,-274),new Vector2(370,26));
            Place(scene,"QR Download Bounds",new Vector2(350,83),new Vector2(320,320));
            Place(scene,"QR Prompt",new Vector2(350,281),new Vector2(580,40));
            Place(scene,"QR Status",new Vector2(350,-115),new Vector2(590,54));
            Place(scene,"Gallery Thumbnails",new Vector2(0,-330),new Vector2(1170,95));
            var grid=Find(scene,"Gallery Thumbnails")?.GetComponent<GridLayoutGroup>();
            if(grid!=null){grid.cellSize=new Vector2(210,85);grid.spacing=new Vector2(14,0);}
            foreach(string oldName in new[]{"Previous Photo","Next Photo","Save GIF",
                "Restart From Gallery","Delete Session Media","Save Photo","Delete Photo"})
            {
                var button=Find(scene,oldName)?.GetComponent<Button>();
                if(button!=null && button.targetGraphic!=null)button.targetGraphic.raycastTarget=true;
            }
            var playAgain=Find(scene,"Restart From Gallery")?.GetComponentInChildren<TMP_Text>(true);
            if(playAgain!=null)playAgain.text="PLAY AGAIN";

            var photoSo=new SerializedObject(photo);
            Set(photoSo,"galleryScoreText",finalScores);
            Set(photoSo,"gifPreviewLabel",Find(scene,"GIF Preview Label"));
            Set(photoSo,"qrPrompt",Find(scene,"QR Prompt"));
            photoSo.ApplyModifiedPropertiesWithoutUndo();

            overlay.sortingOrder=Mathf.Max(overlay.sortingOrder,25);
            var raycaster=overlay.GetComponent<GraphicRaycaster>();
            if(raycaster==null)raycaster=overlay.gameObject.AddComponent<GraphicRaycaster>();
            raycaster.enabled=true;
            var eventSystem=Find(scene,"EventSystem")?.GetComponent<EventSystem>();
            if(eventSystem==null || eventSystem.GetComponent<BaseInputModule>()==null)
                throw new Exception("Existing EventSystem or input module missing");
            eventSystem.enabled=true;
            foreach(var graphic in overlay.GetComponentsInChildren<Graphic>(true))
                if(graphic.GetComponent<Button>()==null &&
                   graphic.GetComponent<Toggle>()==null &&
                   graphic.transform.parent?.GetComponent<Toggle>()==null)
                    graphic.raycastTarget=false;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ UI] Shared start choice, clean final screen, full-width thumbnails and pointer-safe overlay saved.");
        }

        private static void WireSettingsButtons(Scene scene,ThoPoseGameManager manager)
        {
            var game=new SerializedObject(manager);
            Set(game,"cameraSettingsButton",Find(scene,"Camera Settings"));
            Set(game,"trackingSettingsButton",Find(scene,"Pose Settings"));
            game.ApplyModifiedPropertiesWithoutUndo();
        }

        private static RectTransform ScorePanel(Transform root,string name,Vector2 position,string label,Color accent,
            out TMP_Text score,out TMP_Text accuracy,out Image fill)
        {
            var panel=Frame(root,name,position,new Vector2(350,180));
            Text(panel,"Player Label",new Vector2(0,64),new Vector2(310,37),label,27,accent);
            score=Text(panel,"Score Number",new Vector2(0,15),new Vector2(300,70),"0",64,Ink);
            Text(panel,"Accuracy Label",new Vector2(-88,-32),new Vector2(125,30),"ACCURACY",19,Ink);
            accuracy=Text(panel,"Accuracy Number",new Vector2(84,-31),new Vector2(120,35),"0%",28,accent);
            var bar=Rect(panel,"Accuracy Bar",new Vector2(0,-72),new Vector2(290,16));
            var back=bar.gameObject.AddComponent<Image>();back.color=new Color(0.84f,0.80f,0.72f);
            back.raycastTarget=false;
            var fillRect=Rect(bar,"Accuracy Fill",Vector2.zero,new Vector2(290,16));
            fill=fillRect.gameObject.AddComponent<Image>();fill.color=Red;fill.type=Image.Type.Filled;
            fill.fillMethod=Image.FillMethod.Horizontal;fill.fillOrigin=0;fill.fillAmount=0f;
            fill.raycastTarget=false;
            return panel;
        }
        private static RectTransform Frame(Transform root,string name,Vector2 pos,Vector2 size)
        {var rect=Rect(root,name,pos,size);rect.gameObject.AddComponent<ThoFestivalFrameGraphic>();return rect;}
        private static void DecorateExisting(RectTransform rect,string name)
        {
            var old=rect.GetComponent<Image>();if(old!=null)old.enabled=false;
            var child=Frame(rect,name,Vector2.zero,rect.rect.size);
            child.anchorMin=Vector2.zero;child.anchorMax=Vector2.one;
            child.offsetMin=child.offsetMax=Vector2.zero;child.SetAsFirstSibling();
        }
        private static RectTransform Rect(Transform parent,string name,Vector2 pos,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform));go.layer=5;
            var rect=go.GetComponent<RectTransform>();rect.SetParent(parent,false);
            rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(0.5f,0.5f);
            rect.anchoredPosition=pos;rect.sizeDelta=size;return rect;
        }
        private static TMP_Text Text(Transform parent,string name,Vector2 pos,Vector2 size,
            string value,int font,Color color)
        {
            var rect=Rect(parent,name,pos,size);var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font=TMP_Settings.defaultFontAsset;text.fontStyle=FontStyles.Bold;
            text.text=value;text.fontSize=font;text.color=color;
            text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;return text;
        }
        private static RawImage Raw(Transform parent,string name,out AspectRatioFitter aspect)
        {
            var rect=Rect(parent,name,Vector2.zero,Vector2.zero);
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
            rect.offsetMin=rect.offsetMax=Vector2.zero;
            var image=rect.gameObject.AddComponent<RawImage>();image.raycastTarget=false;
            aspect=rect.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;
            return image;
        }
        private static Button Button(Transform parent,string name,Vector2 pos,Vector2 size,string label)
        {
            var rect=Rect(parent,name,pos,size);
            var image=rect.gameObject.AddComponent<Image>();image.color=new Color(0.92f,0.75f,0.43f);
            image.raycastTarget=true;
            var button=rect.gameObject.AddComponent<Button>();button.targetGraphic=image;
            Text(rect,name+" Label",Vector2.zero,size,label,20,Ink);
            return button;
        }
        private static void PlaceText(Scene scene,string name,Vector2 pos,Vector2 size,int font)
        {
            var go=Find(scene,name);if(go==null)return;
            Place(go.GetComponent<RectTransform>(),pos,size);
            var text=go.GetComponent<TMP_Text>();
            if(text!=null){text.fontSize=font;text.fontStyle=FontStyles.Bold;text.color=Ink;}
        }
        private static void Place(Scene scene,string name,Vector2 pos,Vector2 size)
        {var rect=Find(scene,name)?.GetComponent<RectTransform>();if(rect!=null)Place(rect,pos,size);}
        private static void Place(RectTransform rect,Vector2 pos,Vector2 size)
        {rect.anchoredPosition=pos;rect.sizeDelta=size;}
        private static void MoveButton(Scene scene,string name,float x,float y)
        {Place(scene,name,new Vector2(x,y),new Vector2(145,52));}
        private static void Set(SerializedObject so,string field,UnityEngine.Object value)
        {var p=so.FindProperty(field);if(p==null)throw new Exception("Missing field "+field);p.objectReferenceValue=value;}
        private static GameObject Find(Scene scene,string name)=>scene.GetRootGameObjects()
            .SelectMany(root=>root.GetComponentsInChildren<Transform>(true))
            .FirstOrDefault(transform=>transform.name==name)?.gameObject;
    }
}
#endif
