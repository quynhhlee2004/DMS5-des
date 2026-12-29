#if UNITY_EDITOR
using System;
using System.Linq;
using DMS5.Tho;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DMS5.Tho.Editor
{
    public static class ThoMvpSceneInstaller
    {
        private const string ScenePath = "Assets/Tho/Scenes/Tho_PoseGame.unity";
        private const string CatalogPath = "Assets/Tho/Settings/ThoStarterPoses.asset";
        private static readonly Color Ink = new Color(0.15f,0.12f,0.34f,1f);
        private static readonly Color Cream = new Color(1f,0.96f,0.82f,0.95f);

        [InitializeOnLoadMethod]
        private static void InstallOnFirstImport()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
                if (SceneManager.GetActiveScene().path == ScenePath && Find(SceneManager.GetActiveScene(), "Tho_Gameplay") == null)
                    Install();
            };
        }

        public static void InstallBatch()
        {
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            Install();
        }

        [MenuItem("Tools/Thọ/Tune pose matching")]
        public static void TunePoseMatching()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var catalog=AssetDatabase.LoadAssetAtPath<ThoPoseCatalog>(CatalogPath);
            if(manager==null || catalog==null)throw new Exception("Existing Thọ gameplay or catalog missing");
            foreach(var pose in catalog.poses)
                pose.requiredIndices=pose.requiredIndices.Where(index=>index!=0).ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            var so=new SerializedObject(manager);
            so.FindProperty("requiredAccuracy").floatValue=50f;
            so.FindProperty("maximumRoundSeconds").floatValue=5f;
            so.FindProperty("angleToleranceDegrees").floatValue=50f;
            so.FindProperty("logPoseDiagnostics").boolValue=false;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ] Five 5-second rounds with 50% threshold; facial landmark is optional.");
        }

        [MenuItem("Tools/Thọ/Validate saved MVP")]
        public static void ValidateSavedMvp()
        {
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            var manager=Find(scene,"Tho Game Manager")?.GetComponent<ThoPoseGameManager>();
            var catalog=AssetDatabase.LoadAssetAtPath<ThoPoseCatalog>(CatalogPath);
            if(manager==null || catalog==null || catalog.poses.Count!=5 ||
                Find(scene,"Target pose P1")==null || Find(scene,"Target pose P2")==null ||
                Find(scene,"Restart Button")==null)throw new Exception("Saved MVP scene is incomplete");
            var serialized=new SerializedObject(manager);
            foreach(var field in new[]{"runner","catalog","leftReference","rightReference","playerOneText","playerTwoText","resultPanel","restartButton"})
                if(serialized.FindProperty(field)?.objectReferenceValue==null)throw new Exception("Missing scene reference: "+field);
            foreach(var pose in catalog.poses)
            {
                if(ThoPoseComparison.Accuracy(pose.landmarks,pose)<99.9f)throw new Exception("Self-match failed: "+pose.poseName);
                var good=new ThoPoseLandmarkerRunner.SmoothedLandmark[33];
                for(int i=0;i<33;i++)good[i]=new ThoPoseLandmarkerRunner.SmoothedLandmark(
                    new Vector3(pose.landmarks[i].x,pose.landmarks[i].y,0),1f,true,true);
                if(!ThoPoseComparison.TryNormalize(good,pose.requiredIndices,0.55f,out _))throw new Exception("Valid landmarks rejected");
                good[15]=new ThoPoseLandmarkerRunner.SmoothedLandmark(Vector3.zero,0f,false,false);
                if(ThoPoseComparison.TryNormalize(good,pose.requiredIndices,0.55f,out _))throw new Exception("Invalid wrist accepted");
            }
            float mismatch=ThoPoseComparison.Accuracy(catalog.poses[1].landmarks,catalog.poses[0]);
            if(mismatch>=80f)throw new Exception("Star/Penguin distinction too weak: "+mismatch);
            var star=catalog.poses[0];
            var changedProportions=(Vector2[])star.landmarks.Clone();
            foreach(int[] bone in new[]{new[]{11,13,15},new[]{12,14,16},new[]{23,25,27},new[]{24,26,28}})
            {
                int root=bone[0],middle=bone[1],end=bone[2];
                Vector2 firstSegment=changedProportions[middle]-changedProportions[root];
                Vector2 second=changedProportions[end]-changedProportions[middle];
                changedProportions[middle]=changedProportions[root]+firstSegment*1.35f;
                changedProportions[end]=changedProportions[middle]+second*0.8f;
            }
            if(ThoPoseComparison.Accuracy(changedProportions,star)<99f)
                throw new Exception("Body proportions changed an identical Star pose score");
            var mirrored=(Vector2[])star.landmarks.Clone();
            for(int i=0;i<mirrored.Length;i++)mirrored[i].x=-mirrored[i].x;
            if(ThoPoseComparison.Accuracy(mirrored,star)<99f)
                throw new Exception("Mirrored Star pose did not match its displayed template");
            var type=typeof(ThoPoseGameManager);
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            manager.RestartGame();
            var photo=serialized.FindProperty("photoCapture").objectReferenceValue as ThoPhotoCapture;
            if(manager.State!=ThoPoseGameManager.GameState.AwaitingChoice ||
                photo==null || photo.PhotoEnabled ||
                Find(scene,"Tho Start Choice Panel")?.activeSelf!=true)
                throw new Exception("Start choice did not appear with photos off");
            manager.BeginSession(true);
            if(!photo.PhotoEnabled || manager.State!=ThoPoseGameManager.GameState.WaitingForPlayers)
                throw new Exception("Photo-enabled Start Game failed");
            manager.RestartGame();
            manager.BeginSession(false);
            if(photo.PhotoEnabled || manager.State!=ThoPoseGameManager.GameState.WaitingForPlayers)
                throw new Exception("Play Without Photos failed");
            var players=(Array)type.GetField("players",flags).GetValue(manager);
            var first=players.GetValue(0);
            var secondPlayer=players.GetValue(1);
            var playerType=first.GetType();
            var runner=serialized.FindProperty("runner").objectReferenceValue as ThoPoseLandmarkerRunner;
            var timestamp=typeof(ThoPoseLandmarkerRunner).GetField("lastResultWallTicks",flags);
            var sampleList=playerType.GetField("samples");
            var sampleType=sampleList.FieldType.GetGenericArguments()[0];
            void Prepare(object player,float accuracy,bool valid=true)
            {
                playerType.GetField("valid").SetValue(player,valid);
                var list=(System.Collections.IList)sampleList.GetValue(player);
                list.Clear();
                for(int i=0;i<3;i++)
                {
                    object sample=Activator.CreateInstance(sampleType);
                    sampleType.GetField("time").SetValue(sample,Time.time-0.2f+i*0.05f);
                    sampleType.GetField("accuracy").SetValue(sample,accuracy);
                    list.Add(sample);
                }
            }
            var endRound=type.GetMethod("EndRound",flags);
            var startRound=type.GetMethod("StartRound",flags);
            var canFinish=type.GetMethod("RoundCanFinish",flags);
            manager.RestartGame();
            manager.BeginSession(false);
            startRound.Invoke(manager,null);
            Prepare(first,90f);Prepare(secondPlayer,90f);
            timestamp.SetValue(runner,System.Diagnostics.Stopwatch.GetTimestamp());
            if((bool)canFinish.Invoke(manager,null))throw new Exception("Round finished before five seconds");
            endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=0 || manager.RoundNumber!=1)
                throw new Exception("Round ended before timer reached zero");
            type.GetField("roundRemaining",flags).SetValue(manager,0f);
            if(!(bool)canFinish.Invoke(manager,null))throw new Exception("Five-second timer did not finish round");
            endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=100 || manager.PlayerTwoScore!=100 || manager.RoundNumber!=2)
                throw new Exception("Both-pass scoring or next pose failed");
            endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=100 || manager.PlayerTwoScore!=100)
                throw new Exception("Duplicate round score");
            Prepare(first,90f);Prepare(secondPlayer,20f);
            timestamp.SetValue(runner,System.Diagnostics.Stopwatch.GetTimestamp());
            type.GetField("roundRemaining",flags).SetValue(manager,0f);endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=200 || manager.PlayerTwoScore!=100)
                throw new Exception("One-pass scoring failed");
            Prepare(first,100f);Prepare(secondPlayer,100f);
            timestamp.SetValue(runner,0L);
            type.GetField("roundRemaining",flags).SetValue(manager,0f);endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=200 || manager.PlayerTwoScore!=100)
                throw new Exception("Stale tracking awarded points");
            Prepare(first,20f);Prepare(secondPlayer,90f);
            timestamp.SetValue(runner,System.Diagnostics.Stopwatch.GetTimestamp());
            type.GetField("roundRemaining",flags).SetValue(manager,0f);endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=200 || manager.PlayerTwoScore!=200)
                throw new Exception("Second-player scoring failed");
            Prepare(first,90f);Prepare(secondPlayer,90f);
            timestamp.SetValue(runner,System.Diagnostics.Stopwatch.GetTimestamp());
            type.GetField("roundRemaining",flags).SetValue(manager,0f);endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=300 || manager.PlayerTwoScore!=300 ||
                manager.State!=ThoPoseGameManager.GameState.GameOver)
                throw new Exception("Five-round draw failed");
            if(Find(scene,"Camera Settings")?.activeSelf!=false ||
                Find(scene,"Pose Settings")?.activeSelf!=false)
                throw new Exception("Camera controls remained over final gallery");
            var soloField=type.GetField("soloTestMode",flags);
            if((bool)soloField.GetValue(manager))throw new Exception("Two-player mode is not the saved default");
            manager.RestartGame();
            if(Find(scene,"Camera Settings")?.activeSelf!=true ||
                Find(scene,"Pose Settings")?.activeSelf!=true)
                throw new Exception("Camera controls were not restored for next session");
            if(manager.PlayerOneScore!=0 || manager.RoundNumber!=0 ||
                manager.State!=ThoPoseGameManager.GameState.AwaitingChoice ||
                Find(scene,"Tho Start Choice Panel")?.activeSelf!=true)
                throw new Exception("Restart failed");
            soloField.SetValue(manager,true);
            manager.BeginSession(false);
            startRound.Invoke(manager,null);
            Prepare(first,90f);Prepare(secondPlayer,0f,false);
            timestamp.SetValue(runner,System.Diagnostics.Stopwatch.GetTimestamp());
            type.GetField("roundRemaining",flags).SetValue(manager,0f);endRound.Invoke(manager,null);
            if(manager.PlayerOneScore!=100 || manager.PlayerTwoScore!=0)
                throw new Exception("Solo scoring failed");
            soloField.SetValue(manager,false);
            manager.RestartGame();
            Debug.Log($"[Thọ] Five poses and geometry validated. Star/Penguin score {mismatch:0.0}%. Both start choices, five timed rounds, both/one/zero pass, stale rejection, no early or duplicate scoring, solo and restart passed.");
        }

        [MenuItem("Tools/Thọ/Install playable MVP in current scene")]
        public static void Install()
        {
            Scene scene = SceneManager.GetActiveScene();
            if(scene.path != ScenePath)
            { Debug.LogError($"Open {ScenePath} first. No scene was changed.");return; }
            if(scene.isDirty)
            { Debug.LogError("Save your current scene changes before installing the MVP. No scene was changed.");return; }
            var stone1 = Find(scene,"Stone P1"); var stone2 = Find(scene,"Stone P2");
            var runner = UnityEngine.Object.FindFirstObjectByType<ThoPoseLandmarkerRunner>();
            if(stone1==null || stone2==null || runner==null)
            { Debug.LogError("Missing Stone P1, Stone P2 or ThoPoseLandmarkerRunner. No scene was changed.");return; }
            if(Find(scene,"Tho_Gameplay")!=null)
            { Debug.LogWarning("Tho_Gameplay already exists. Installer made no changes.");return; }
            var catalog=AssetDatabase.LoadAssetAtPath<ThoPoseCatalog>(CatalogPath);
            if(catalog==null)
            {
                catalog=ScriptableObject.CreateInstance<ThoPoseCatalog>();
                catalog.poses.Add(Make("Star","starter-star",new[]{-0.56f,-0.73f,-0.85f,-1.05f,0.56f,-0.73f,0.85f,-1.05f,-0.35f,0.53f,-0.59f,1.03f,0.35f,0.53f,0.59f,1.03f}));
                catalog.poses.Add(Make("Penguin","starter-penguin",new[]{-0.28f,-0.18f,-0.13f,0.20f,0.28f,-0.18f,0.13f,0.20f,-0.16f,0.52f,-0.14f,1.05f,0.16f,0.52f,0.14f,1.05f}));
                catalog.poses.Add(Make("Dab","starter-dab",new[]{-0.44f,-0.73f,0.15f,-0.96f,0.57f,-0.87f,0.86f,-1.23f,-0.19f,0.55f,-0.21f,1.08f,0.20f,0.55f,0.22f,1.08f}));
                catalog.poses.Add(Make("Robot","starter-robot",new[]{-0.55f,-0.48f,-0.55f,-0.08f,0.55f,-0.48f,0.55f,-0.88f,-0.28f,0.54f,-0.39f,1.07f,0.28f,0.54f,0.39f,1.07f}));
                catalog.poses.Add(Make("Crab","starter-crab",new[]{-0.60f,-0.25f,-0.73f,-0.68f,0.60f,-0.25f,0.73f,-0.68f,-0.48f,0.43f,-0.66f,0.95f,0.48f,0.43f,0.66f,0.95f}));
                AssetDatabase.CreateAsset(catalog,CatalogPath);
                AssetDatabase.SaveAssets();
            }
            var canvas=stone1.GetComponentInParent<Canvas>();
            if(canvas==null){Debug.LogError("Stone P1 is not under a Canvas.");return;}
            var root=NewRect("Tho_Gameplay",canvas.transform,new Vector2(0,0),new Vector2(0,0));
            root.anchorMin=Vector2.zero;root.anchorMax=Vector2.one;root.sizeDelta=Vector2.zero;
            root.SetAsLastSibling();
            var left=Reference(stone1.transform,"Target pose P1");
            var right=Reference(stone2.transform,"Target pose P2");
            var leftImage=CustomImage(left.transform,"Custom reference P1");
            var rightImage=CustomImage(right.transform,"Custom reference P2");
            var managerObject=new GameObject("Tho Game Manager",typeof(ThoPoseGameManager));
            managerObject.transform.SetParent(root,false);
            var manager=managerObject.GetComponent<ThoPoseGameManager>();
            var p1=Text(root,"P1 Score and Accuracy",new Vector2(-320,265),new Vector2(360,58),"P1  0 pts  ·  0%",35);
            var p2=Text(root,"P2 Score and Accuracy",new Vector2(320,265),new Vector2(360,58),"P2  0 pts  ·  0%",35);
            var round=Text(root,"Round",new Vector2(-95,475),new Vector2(180,50),"ROUND 0/5",30);
            var timer=Text(root,"Timer",new Vector2(95,475),new Vector2(150,50),"60s",36);
            var pose=Text(root,"Target Pose Name",new Vector2(0,405),new Vector2(400,55),"POSE MATCH",38);
            var status=Text(root,"Detection and Round Status",new Vector2(0,345),new Vector2(680,50),"Both players: step into camera",27);
            var leftFeedback=Text(root,"P1 Hold Feedback",new Vector2(-315,-445),new Vector2(350,48),"Step into view",27);
            var rightFeedback=Text(root,"P2 Hold Feedback",new Vector2(315,-445),new Vector2(350,48),"Step into view",27);
            var result=NewRect("Final Result Panel",root,new Vector2(0,0),new Vector2(550,250));
            var image=result.gameObject.AddComponent<Image>();image.color=Cream;image.raycastTarget=true;
            var resultText=Text(result,"Final Result",new Vector2(0,45),new Vector2(500,100),"Game over",38);
            var restartRect=NewRect("Restart Button",result,new Vector2(0,-70),new Vector2(230,60));
            var restartImage=restartRect.gameObject.AddComponent<Image>();restartImage.color=new Color(0.68f,0.88f,1f,1f);
            var button=restartRect.gameObject.AddComponent<Button>();button.targetGraphic=restartImage;
            Text(restartRect,"Restart Label",Vector2.zero,new Vector2(220,56),"RESTART",30);
            UnityEventTools.AddPersistentListener(button.onClick,manager.RestartGame);
            result.gameObject.SetActive(false);
            var so=new SerializedObject(manager);
            Set(so,"runner",runner);Set(so,"catalog",catalog);
            Set(so,"leftReference",left.GetComponent<ThoStickFigureGraphic>());
            Set(so,"rightReference",right.GetComponent<ThoStickFigureGraphic>());
            Set(so,"leftCustomReference",leftImage);Set(so,"rightCustomReference",rightImage);
            Set(so,"playerOneText",p1);Set(so,"playerTwoText",p2);Set(so,"roundText",round);
            Set(so,"timerText",timer);Set(so,"poseNameText",pose);Set(so,"statusText",status);
            Set(so,"leftFeedback",leftFeedback);Set(so,"rightFeedback",rightFeedback);
            Set(so,"resultPanel",result.gameObject);Set(so,"resultText",resultText);Set(so,"restartButton",button);
            so.ApplyModifiedPropertiesWithoutUndo();
            // Old sample yoga feedback is unrelated to the data-driven target pose.
            foreach(var old in new[]{"P1_CorrectText","P2_CorrectText "})
            {var go=Find(scene,old);if(go!=null)go.SetActive(false);}
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[Thọ] Playable MVP installed and saved in existing Tho_PoseGame scene.");
        }
        private static void Set(SerializedObject so,string name,UnityEngine.Object value)
        {var p=so.FindProperty(name);if(p==null)throw new Exception("Missing field "+name);p.objectReferenceValue=value;}
        private static GameObject Find(Scene scene,string name)
        {foreach(var root in scene.GetRootGameObjects())foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name==name)return t.gameObject;return null;}
        private static RectTransform NewRect(string name,Transform parent,Vector2 pos,Vector2 size)
        {var go=new GameObject(name,typeof(RectTransform));go.layer=5;var rt=go.GetComponent<RectTransform>();rt.SetParent(parent,false);rt.anchorMin=rt.anchorMax=new Vector2(0.5f,0.5f);rt.pivot=new Vector2(0.5f,0.5f);rt.anchoredPosition=pos;rt.sizeDelta=size;rt.localScale=Vector3.one;return rt;}
        private static RectTransform Reference(Transform stone,string name)
        {var rt=NewRect(name,stone,Vector2.zero,new Vector2(250,360));var g=rt.gameObject.AddComponent<ThoStickFigureGraphic>();g.color=Ink;g.raycastTarget=false;return rt;}
        private static Image CustomImage(Transform parent,string name)
        {var rt=NewRect(name,parent,Vector2.zero,new Vector2(250,360));var i=rt.gameObject.AddComponent<Image>();i.preserveAspect=true;i.raycastTarget=false;i.gameObject.SetActive(false);return i;}
        private static TMP_Text Text(Transform parent,string name,Vector2 pos,Vector2 size,string content,float fontSize)
        {var rt=NewRect(name,parent,pos,size);var t=rt.gameObject.AddComponent<TextMeshProUGUI>();t.font=TMP_Settings.defaultFontAsset;t.text=content;t.fontSize=fontSize;t.color=Ink;t.alignment=TextAlignmentOptions.Center;t.raycastTarget=false;return t;}
        private static ThoPoseTemplate Make(string name,string id,float[] a)
        {
            var p=new ThoPoseTemplate { id=id, poseName=name, accuracyTolerance=0.55f };
            var raw=new Vector2[33];
            raw[0]=new Vector2(0,-1.02f);
            raw[11]=new Vector2(-0.22f,-0.52f);raw[12]=new Vector2(0.22f,-0.52f);
            raw[23]=new Vector2(-0.17f,0);raw[24]=new Vector2(0.17f,0);
            raw[13]=new Vector2(a[0],a[1]);raw[15]=new Vector2(a[2],a[3]);
            raw[14]=new Vector2(a[4],a[5]);raw[16]=new Vector2(a[6],a[7]);
            raw[25]=new Vector2(a[8],a[9]);raw[27]=new Vector2(a[10],a[11]);
            raw[26]=new Vector2(a[12],a[13]);raw[28]=new Vector2(a[14],a[15]);
            p.landmarks=ThoPoseComparison.NormalizeTemplate(raw);
            foreach(int i in new[]{15,16,27,28})p.jointWeights[i]=1.4f;
            return p;
        }
    }
}
#endif
