using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Serialization;

namespace DMS5.Tho
{
    public sealed class ThoPoseGameManager : MonoBehaviour
    {
        public enum GameState { WaitingForPlayers, Countdown, PlayingRound, RoundResult, GameOver, RecordingMode, AwaitingChoice }
        [Header("Scene references")]
        [SerializeField] private ThoPoseLandmarkerRunner runner;
        [SerializeField] private ThoPoseCatalog catalog;
        [SerializeField] private ThoStickFigureGraphic leftReference;
        [SerializeField] private ThoStickFigureGraphic rightReference;
        [SerializeField] private Image leftCustomReference;
        [SerializeField] private Image rightCustomReference;
        [SerializeField] private TMP_Text playerOneText;
        [SerializeField] private TMP_Text playerTwoText;
        [SerializeField] private TMP_Text roundText;
        [SerializeField] private TMP_Text timerText;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text poseNameText;
        [SerializeField] private TMP_Text leftFeedback;
        [SerializeField] private TMP_Text rightFeedback;
        [SerializeField] private Image leftAccuracyFill;
        [SerializeField] private Image rightAccuracyFill;
        [SerializeField] private TMP_Text leftScoreNumber;
        [SerializeField] private TMP_Text rightScoreNumber;
        [SerializeField] private TMP_Text leftAccuracyNumber;
        [SerializeField] private TMP_Text rightAccuracyNumber;
        [SerializeField] private GameObject resultPanel;
        [SerializeField] private TMP_Text resultText;
        [SerializeField] private Button restartButton;
        [SerializeField] private ThoPhotoCapture photoCapture;
        [Header("Game screens")]
        [SerializeField] private GameObject startChoicePanel;
        [SerializeField] private Button startWithPhotosButton;
        [SerializeField] private Button playWithoutPhotosButton;
        [SerializeField] private CanvasGroup gameplayHud;
        [SerializeField] private GameObject stoneOne;
        [SerializeField] private GameObject stoneTwo;
        [SerializeField] private GameObject cameraPreviewFrame;
        [SerializeField] private GameObject cameraSettingsButton;
        [SerializeField] private GameObject trackingSettingsButton;

        [Header("Game rules")]
        [SerializeField, Min(1)] private int numberOfRounds = 5;
        [SerializeField, Min(1f)] private float maximumRoundSeconds = 5f;
        [SerializeField, Range(0f,100f)] private float requiredAccuracy = 50f;
        [SerializeField, Range(0.1f,1f)] private float finalSampleWindowSeconds = 0.5f;
        [SerializeField, Range(20f,90f)] private float angleToleranceDegrees = 50f;
        [SerializeField, Min(0f)] private float countdownSeconds = 3f;
        [SerializeField, Min(0f)] private float resultSeconds = 1.4f;
        [SerializeField, Min(1)] private int roundWinnerPoints = 100;
        [SerializeField, Min(1)] private int maximumIndividualScore = 500;
        [SerializeField, Range(0f,1f)] private float requiredLandmarkConfidence = 0.55f;
        [Header("Testing")]
        [Tooltip("Allow one tracked player to complete every round. Turn off for the final two-player game.")]
        [FormerlySerializedAs("onePlayerDebugMode")]
        [SerializeField] private bool soloTestMode;
        [SerializeField] private bool acceptMirroredPose = true;
        [SerializeField, Min(0.01f)] private float accuracyDisplaySmoothingSeconds = 0.16f;

        [Header("Development")]
        [SerializeField] private bool logRoundResults;
        [SerializeField] private bool logPoseDiagnostics;
        public GameState State { get; private set; }
        public int PlayerOneScore => players[0].score;
        public int PlayerTwoScore => players[1].score;
        public int RoundNumber => roundNumber;
        public bool SoloTestMode => soloTestMode;
        private sealed class Player
        {
            public int score;
            public float displayAccuracy,finalAccuracy;
            public bool valid;
            public readonly List<AccuracySample> samples = new List<AccuracySample>();
            public void ResetRound() { displayAccuracy=finalAccuracy=0f; valid=false; samples.Clear(); }
        }
        private struct AccuracySample { public float time,accuracy; }
        private readonly Player[] players = { new Player(),new Player() };
        private readonly List<int> bag = new List<int>();
        private int roundNumber, targetIndex=-1;
        private float roundRemaining,stateRemaining;
        private float nextPoseLog;
        private int soloTrackedPlayer=1;
        private System.Random random;

        private void Awake()
        {
            random=new System.Random();
            startWithPhotosButton?.onClick.AddListener(() => BeginSession(true));
            playWithoutPhotosButton?.onClick.AddListener(() => BeginSession(false));
            RestartGame();
        }
        public void RestartGame()
        {
            if(random==null)random=new System.Random();
            foreach(var p in players){p.score=0;p.ResetRound();}
            roundNumber=0;targetIndex=catalog!=null && catalog.poses!=null && catalog.poses.Count>0 ? 0 : -1;
            roundRemaining=maximumRoundSeconds;bag.Clear();
            State=GameState.AwaitingChoice;
            photoCapture?.ResetSession();
            if(resultPanel!=null)resultPanel.SetActive(false);
            SetGameplayVisible(false);
            SetSettingsButtonsVisible(true);
            if(startChoicePanel!=null)startChoicePanel.SetActive(true);
            var firstPose=targetIndex>=0 ? catalog.poses[targetIndex] : null;
            if(leftReference!=null)leftReference.Show(firstPose);
            if(rightReference!=null)rightReference.Show(firstPose);
            ShowCustom(leftCustomReference,firstPose?.customReferenceSprite);
            ShowCustom(rightCustomReference,firstPose?.customReferenceSprite);
            UpdateUI();
        }
        public void BeginSession(bool withPhotos)
        {
            if(State!=GameState.AwaitingChoice)return;
            photoCapture?.ConfigureSession(withPhotos);
            if(startChoicePanel!=null)startChoicePanel.SetActive(false);
            SetGameplayVisible(true);
            SetSettingsButtonsVisible(true);
            State=GameState.WaitingForPlayers;
            UpdateUI();
        }
        private void SetGameplayVisible(bool visible)
        {
            if(gameplayHud!=null)
            {
                gameplayHud.alpha=visible?1f:0f;
                gameplayHud.interactable=visible;
                gameplayHud.blocksRaycasts=visible;
            }
            if(stoneOne!=null)stoneOne.SetActive(visible);
            if(stoneTwo!=null)stoneTwo.SetActive(visible);
            if(cameraPreviewFrame!=null)cameraPreviewFrame.SetActive(visible);
        }
        private void SetSettingsButtonsVisible(bool visible)
        {
            if(cameraSettingsButton!=null)cameraSettingsButton.SetActive(visible);
            if(trackingSettingsButton!=null)trackingSettingsButton.SetActive(visible);
        }
        private void Update()
        {
            if(runner==null || catalog==null || catalog.poses==null || catalog.poses.Count==0)
            { if(statusText!=null)statusText.text="Pose catalog or tracker missing";return; }
            if(State==GameState.GameOver || State==GameState.RecordingMode || State==GameState.AwaitingChoice)return;
            Vector2[] p1Norm=null, p2Norm=null;
            float[] p1Confidence=null, p2Confidence=null;
            bool tracked1=runner.TryGetSmoothedLandmarks(1,out var first);
            bool tracked2=runner.TryGetSmoothedLandmarks(2,out var second);
            bool p1=tracked1 && ThoPoseComparison.TryNormalize(first,CurrentRequired(),
                requiredLandmarkConfidence,out p1Norm,out p1Confidence);
            bool p2=tracked2 && ThoPoseComparison.TryNormalize(second,CurrentRequired(),
                requiredLandmarkConfidence,out p2Norm,out p2Confidence);
            if(logPoseDiagnostics && Time.time>=nextPoseLog)
            {
                nextPoseLog=Time.time+2f;
                if(tracked1)LogPoseDiagnostic(1,first,p1,p1Norm,p1Confidence);
                if(tracked2)LogPoseDiagnostic(2,second,p2,p2Norm,p2Confidence);
            }
            soloTrackedPlayer=1;
            if(soloTestMode && !p1 && p2){p1=true;p1Norm=p2Norm;p1Confidence=p2Confidence;p2=false;soloTrackedPlayer=2;}
            switch(State)
            {
                case GameState.WaitingForPlayers:
                    if(p1 && (p2 || soloTestMode))
                    {State=GameState.Countdown;stateRemaining=countdownSeconds;}
                    break;
                case GameState.Countdown:
                    if(!p1 || (!p2 && !soloTestMode)){State=GameState.WaitingForPlayers;break;}
                    stateRemaining-=Time.deltaTime;
                    if(stateRemaining<=0f)StartRound();
                    break;
                case GameState.PlayingRound:
                    roundRemaining=Mathf.Max(0f,roundRemaining-Time.deltaTime);
                    ScoreFrame(0,p1,p1Norm,p1Confidence);
                    if(!soloTestMode)ScoreFrame(1,p2,p2Norm,p2Confidence);
                    if(RoundCanFinish())EndRound();
                    break;
                case GameState.RoundResult:
                    stateRemaining-=Time.deltaTime;
                    if(stateRemaining<=0f){if(roundNumber>=numberOfRounds)EndGame();else StartRound();}
                    break;
            }
            UpdateUI();
        }
        private int[] CurrentRequired()
        {
            if(targetIndex>=0 && targetIndex<catalog.poses.Count)return catalog.poses[targetIndex].requiredIndices;
            return catalog.poses[0].requiredIndices;
        }
        private void StartRound()
        {
            if(roundNumber>=numberOfRounds){EndGame();return;}
            roundNumber++;
            foreach(var p in players)p.ResetRound();
            if(bag.Count==0)for(int i=0;i<catalog.poses.Count;i++)bag.Add(i);
            int choice=roundNumber==1 && targetIndex>=0 ? bag.IndexOf(targetIndex) : random.Next(bag.Count);
            if(choice<0)choice=random.Next(bag.Count);
            targetIndex=bag[choice];bag.RemoveAt(choice);
            var pose=catalog.poses[targetIndex];
            leftReference?.Show(pose);rightReference?.Show(pose);
            ShowCustom(leftCustomReference,pose.customReferenceSprite);
            ShowCustom(rightCustomReference,pose.customReferenceSprite);
            roundRemaining=maximumRoundSeconds;State=GameState.PlayingRound;
            UpdateUI();
        }
        private static void ShowCustom(Image image,Sprite sprite)
        { if(image==null)return;image.sprite=sprite;image.gameObject.SetActive(sprite!=null); }
        private bool RoundCanFinish()
        { return roundRemaining<=0f; }
        private void ScoreFrame(int index,bool valid,Vector2[] normalized,float[] confidence)
        {
            var p=players[index];p.valid=valid;
            float score=valid?ThoPoseComparison.Accuracy(normalized,catalog.poses[targetIndex],
                acceptMirroredPose,angleToleranceDegrees,confidence):0f;
            float alpha=1f-Mathf.Exp(-Time.deltaTime/accuracyDisplaySmoothingSeconds);
            p.displayAccuracy=Mathf.Lerp(p.displayAccuracy,score,alpha);
            if(valid && runner.LastResultAgeSeconds<=0.15f)
                p.samples.Add(new AccuracySample { time=Time.time,accuracy=score });
            float oldest=Time.time-finalSampleWindowSeconds;
            p.samples.RemoveAll(sample=>sample.time<oldest);
        }
        private float FinalAccuracy(Player player)
        {
            if(!player.valid || runner.LastResultAgeSeconds>0.15f || player.samples.Count<2)return 0f;
            float sum=0f;
            foreach(var sample in player.samples)sum+=sample.accuracy;
            return sum/player.samples.Count;
        }
        private void LogPoseDiagnostic(int player,ThoPoseLandmarkerRunner.SmoothedLandmark[] landmarks,
            bool valid,Vector2[] normalized,float[] confidence)
        {
            if(targetIndex<0 || targetIndex>=catalog.poses.Count)return;
            var pose=catalog.poses[targetIndex];
            float score=valid?ThoPoseComparison.Accuracy(normalized,pose,acceptMirroredPose,
                angleToleranceDegrees,confidence):0f;
            var line=new System.Text.StringBuilder($"[Thọ pose diagnostic] P{player} {pose.poseName} valid={valid} score={score:0.0} threshold={requiredAccuracy:0.0}");
            foreach(int j in pose.requiredIndices)
                line.Append($" {j}=({landmarks[j].Position.x:0.00},{landmarks[j].Position.y:0.00};{landmarks[j].Confidence:0.00};{(landmarks[j].IsValid?1:0)})");
            Debug.Log(line.ToString());
        }
        private void EndRound()
        {
            if(State!=GameState.PlayingRound || roundRemaining>0f)return;
            var a=players[0];var b=players[1];
            a.finalAccuracy=FinalAccuracy(a);
            b.finalAccuracy=soloTestMode?0f:FinalAccuracy(b);
            bool pass1=a.finalAccuracy>=requiredAccuracy;
            bool pass2=!soloTestMode && b.finalAccuracy>=requiredAccuracy;
            if(pass1)a.score=Mathf.Min(maximumIndividualScore,a.score+roundWinnerPoints);
            if(pass2)b.score=Mathf.Min(maximumIndividualScore,b.score+roundWinnerPoints);
            string message=$"Round {roundNumber}: P1 {(pass1?"+100":"0")}  ·  P2 {(pass2?"+100":"0")}";
            State=GameState.RoundResult;stateRemaining=resultSeconds;
            if(statusText!=null)statusText.text=message;
            if(logRoundResults)Debug.Log($"[Thọ] {message} P1 {a.finalAccuracy:0}% P2 {b.finalAccuracy:0}%");
            photoCapture?.CaptureRound(roundNumber,soloTestMode,soloTrackedPlayer);
            if(roundNumber>=numberOfRounds)EndGame();
            else StartRound();
        }
        private void EndGame()
        {
            State=GameState.GameOver;
            string winner=soloTestMode?"Solo game complete!":players[0].score==players[1].score?"Draw!":players[0].score>players[1].score?"Player 1 wins!":"Player 2 wins!";
            string summary=soloTestMode?$"{winner}  ·  SCORE {players[0].score}":
                $"{winner}  ·  P1 {players[0].score}  P2 {players[1].score}";
            if(resultText!=null)resultText.text=summary;
            if(resultPanel!=null)resultPanel.SetActive(false);
            SetGameplayVisible(false);
            SetSettingsButtonsVisible(false);
            photoCapture?.ShowGallery(summary,
                soloTestMode,soloTrackedPlayer);
            UpdateUI();
        }
        private void UpdateUI()
        {
            if(playerOneText!=null)playerOneText.text=$"P1  {players[0].score} pts  ·  {players[0].displayAccuracy:0}%";
            if(playerTwoText!=null)playerTwoText.text=soloTestMode?"P2  Solo test off":$"P2  {players[1].score} pts  ·  {players[1].displayAccuracy:0}%";
            if(leftScoreNumber!=null)leftScoreNumber.text=players[0].score.ToString();
            if(rightScoreNumber!=null)rightScoreNumber.text=players[1].score.ToString();
            if(leftAccuracyNumber!=null)leftAccuracyNumber.text=$"{players[0].displayAccuracy:0}%";
            if(rightAccuracyNumber!=null)rightAccuracyNumber.text=soloTestMode?"SOLO":$"{players[1].displayAccuracy:0}%";
            if(roundText!=null)roundText.text=$"ROUND {Mathf.Min(roundNumber,numberOfRounds)}/{numberOfRounds}";
            if(timerText!=null)
            {
                timerText.text=$"{Mathf.CeilToInt(roundRemaining):0}s";
                timerText.color=roundRemaining<=1f?new Color(0.75f,0.1f,0.1f):new Color(0.15f,0.12f,0.34f);
            }
            if(poseNameText!=null)poseNameText.text=targetIndex>=0?catalog.poses[targetIndex].poseName:"POSE MATCH";
            if(leftFeedback!=null)leftFeedback.text=players[0].valid?
                (players[0].displayAccuracy>=requiredAccuracy?"CORRECT!":"KEEP GOING"):"STEP INTO VIEW";
            if(rightFeedback!=null)rightFeedback.text=soloTestMode?"SOLO TEST":players[1].valid?
                (players[1].displayAccuracy>=requiredAccuracy?"CORRECT!":"KEEP GOING"):"STEP INTO VIEW";
            UpdateAccuracyFill(leftAccuracyFill,players[0]);
            UpdateAccuracyFill(rightAccuracyFill,players[1]);
            if(statusText==null)return;
            switch(State)
            {
                case GameState.WaitingForPlayers:statusText.text=soloTestMode?"Solo test: step into camera":"Both players: step into camera";break;
                case GameState.Countdown:statusText.text=$"Starting in {Mathf.CeilToInt(stateRemaining)}";break;
                case GameState.PlayingRound:statusText.text=$"Match {catalog.poses[targetIndex].poseName} — {Mathf.CeilToInt(roundRemaining)}s";break;
                case GameState.GameOver:statusText.text="Game over";break;
            }
        }
        private void UpdateAccuracyFill(Image fill,Player player)
        {
            if(fill==null)return;
            fill.fillAmount=Mathf.Clamp01(player.displayAccuracy/100f);
            fill.color=player.valid && player.displayAccuracy>=requiredAccuracy?
                new Color(0.18f,0.58f,0.42f):new Color(0.75f,0.2f,0.25f);
        }
    }
}
