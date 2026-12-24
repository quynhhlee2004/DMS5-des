// Copyright (c) 2023 homuler
//
// Use of this source code is governed by an MIT-style
// license that can be found in the LICENSE file or at
// https://opensource.org/licenses/MIT.

using System.Collections;
using Mediapipe.Tasks.Vision.PoseLandmarker;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mediapipe.Unity.Sample.PoseLandmarkDetection
{
  public class PoseLandmarkerRunner : VisionTaskApiRunner<PoseLandmarker>
  {
    [SerializeField] private PoseLandmarkerResultAnnotationController _poseLandmarkerResultAnnotationController;

    private Experimental.TextureFramePool _textureFramePool;

    public readonly PoseLandmarkDetectionConfig config = new PoseLandmarkDetectionConfig();

    public override void Stop()
    {
      base.Stop();
      _textureFramePool?.Dispose();
      _textureFramePool = null;
    }

    protected override IEnumerator Run()
    {
      Debug.Log($"Delegate = {config.Delegate}");
      Debug.Log($"Image Read Mode = {config.ImageReadMode}");
      Debug.Log($"Model = {config.ModelName}");
      Debug.Log($"Running Mode = {config.RunningMode}");
      Debug.Log($"NumPoses = {config.NumPoses}");
      Debug.Log($"MinPoseDetectionConfidence = {config.MinPoseDetectionConfidence}");
      Debug.Log($"MinPosePresenceConfidence = {config.MinPosePresenceConfidence}");
      Debug.Log($"MinTrackingConfidence = {config.MinTrackingConfidence}");
      Debug.Log($"OutputSegmentationMasks = {config.OutputSegmentationMasks}");

      yield return AssetLoader.PrepareAssetAsync(config.ModelPath);

      var options = config.GetPoseLandmarkerOptions(config.RunningMode == Tasks.Vision.Core.RunningMode.LIVE_STREAM ? OnPoseLandmarkDetectionOutput : null);
      taskApi = PoseLandmarker.CreateFromOptions(options, GpuManager.GpuResources);
      var imageSource = ImageSourceProvider.ImageSource;

      yield return imageSource.Play();

      if (!imageSource.isPrepared)
      {
        Logger.LogError(TAG, "Failed to start ImageSource, exiting...");
        yield break;
      }

      // Use RGBA32 as the input format.
      // TODO: When using GpuBuffer, MediaPipe assumes that the input format is BGRA, so maybe the following code needs to be fixed.
      _textureFramePool = new Experimental.TextureFramePool(imageSource.textureWidth, imageSource.textureHeight, TextureFormat.RGBA32, 10);

      // NOTE: The screen will be resized later, keeping the aspect ratio.
      screen.Initialize(imageSource);

      SetupAnnotationController(_poseLandmarkerResultAnnotationController, imageSource);
      _poseLandmarkerResultAnnotationController.InitScreen(imageSource.textureWidth, imageSource.textureHeight);

      var transformationOptions = imageSource.GetTransformationOptions();
      var flipHorizontally = transformationOptions.flipHorizontally;
      var flipVertically = transformationOptions.flipVertically;

      // Always setting rotationDegrees to 0 to avoid the issue that the detection becomes unstable when the input image is rotated.
      // https://github.com/homuler/MediaPipeUnityPlugin/issues/1196
      var imageProcessingOptions = new Tasks.Vision.Core.ImageProcessingOptions(rotationDegrees: 0);

      AsyncGPUReadbackRequest req = default;
      var waitUntilReqDone = new WaitUntil(() => req.done);
      var waitForEndOfFrame = new WaitForEndOfFrame();
      var result = PoseLandmarkerResult.Alloc(options.numPoses, options.outputSegmentationMasks);

      // NOTE: we can share the GL context of the render thread with MediaPipe (for now, only on Android)
      var canUseGpuImage = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && GpuManager.GpuResources != null;
      using var glContext = canUseGpuImage ? GpuManager.GetGlContext() : null;

      while (true)
      {
        if (isPaused)
        {
          yield return new WaitWhile(() => isPaused);
        }

        if (!_textureFramePool.TryGetTextureFrame(out var textureFrame))
        {
          yield return new WaitForEndOfFrame();
          continue;
        }

        // Build the input Image
        Image image;
        switch (config.ImageReadMode)
        {
          case ImageReadMode.GPU:
            if (!canUseGpuImage)
            {
              throw new System.Exception("ImageReadMode.GPU is not supported");
            }
            textureFrame.ReadTextureOnGPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildGPUImage(glContext);
            // TODO: Currently we wait here for one frame to make sure the texture is fully copied to the TextureFrame before sending it to MediaPipe.
            // This usually works but is not guaranteed. Find a proper way to do this. See: https://github.com/homuler/MediaPipeUnityPlugin/pull/1311
            yield return waitForEndOfFrame;
            break;
          case ImageReadMode.CPU:
            yield return waitForEndOfFrame;
            textureFrame.ReadTextureOnCPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
          case ImageReadMode.CPUAsync:
          default:
            req = textureFrame.ReadTextureAsync(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
            yield return waitUntilReqDone;

            if (req.hasError)
            {
              Debug.LogWarning($"Failed to read texture from the image source");
              continue;
            }
            image = textureFrame.BuildCPUImage();
            textureFrame.Release();
            break;
        }

        switch (taskApi.runningMode)
        {
          case Tasks.Vision.Core.RunningMode.IMAGE:
            if (taskApi.TryDetect(image, imageProcessingOptions, ref result))
            {
              _poseLandmarkerResultAnnotationController.DrawNow(result);
            }
            else
            {
              _poseLandmarkerResultAnnotationController.DrawNow(default);
            }
            DisposeAllMasks(result);
            break;
          case Tasks.Vision.Core.RunningMode.VIDEO:
            if (taskApi.TryDetectForVideo(image, GetCurrentTimestampMillisec(), imageProcessingOptions, ref result))
            {
              _poseLandmarkerResultAnnotationController.DrawNow(result);
            }
            else
            {
              _poseLandmarkerResultAnnotationController.DrawNow(default);
            }
            DisposeAllMasks(result);
            break;
          case Tasks.Vision.Core.RunningMode.LIVE_STREAM:
            taskApi.DetectAsync(image, GetCurrentTimestampMillisec(), imageProcessingOptions);
            break;
        }
      }
    }

    
private long _lastPoseLog = -1000;


private void OnPoseLandmarkDetectionOutput(
    PoseLandmarkerResult result,
    Image image,
    long timestamp)
{
    result = ProcessPoseResult(result, timestamp);
    _poseLandmarkerResultAnnotationController.DrawLater(result);

    if (timestamp - _lastPoseLog >= 100)
    {
        _lastPoseLog = timestamp;

        if (result.poseLandmarks != null)
        {
            for (int poseIndex = 0; poseIndex < result.poseLandmarks.Count; poseIndex++)
            {
                var pose = result.poseLandmarks[poseIndex];
                var lm = pose.landmarks;

                if (lm == null || lm.Count < 33)
                    continue;

                float hipX = (lm[23].x + lm[24].x) / 2f;

                string player = GetPlayerId(poseIndex, hipX) == 1
                    ? "P1"
                    : "P2";

                // Check shoulder width
                float shoulderWidth =
                    System.Math.Abs(lm[11].x - lm[12].x);

                float tolerance = shoulderWidth * 0.45f;

                // Check landmark visibility
                bool visible = true;

                for (int i = 11; i <= 16; i++)
                {
                    if ((lm[i].visibility ?? 0f) < 0.5f)
                        visible = false;
                }

                // Check arm height
                bool leftArmHorizontal =
                    System.Math.Abs(lm[15].y - lm[11].y)
                    < tolerance &&
                    System.Math.Abs(lm[13].y - lm[11].y)
                    < tolerance;

                bool rightArmHorizontal =
                    System.Math.Abs(lm[16].y - lm[12].y)
                    < tolerance &&
                    System.Math.Abs(lm[14].y - lm[12].y)
                    < tolerance;

                // Check arms extend outward
                float direction =
                    lm[11].x > lm[12].x ? 1f : -1f;

                bool leftExtended =
                    (lm[15].x - lm[11].x) * direction
                    > shoulderWidth * 0.6f;

                bool rightExtended =
                    (lm[16].x - lm[12].x) * -direction
                    > shoulderWidth * 0.6f;

                bool isTPose =
                    visible &&
                    shoulderWidth > 0.02f &&
                    leftArmHorizontal &&
                    rightArmHorizontal &&
                    leftExtended &&
                    rightExtended;

                // Y-POSE DETECTION

float torsoHeight = System.Math.Abs(
    (lm[23].y + lm[24].y) / 2f -
    (lm[11].y + lm[12].y) / 2f
);

bool leftHandUp =
    lm[11].y - lm[15].y > torsoHeight * 0.35f;

bool rightHandUp =
    lm[12].y - lm[16].y > torsoHeight * 0.35f;

bool legsVisible =
    (lm[27].visibility ?? 0f) > 0.5f &&
    (lm[28].visibility ?? 0f) > 0.5f;

float legGap = System.Math.Abs(
    lm[27].x - lm[28].x
);

bool legsOpen = legGap > shoulderWidth * 0.8f;

bool isYPose =
    visible &&
    legsVisible &&
    shoulderWidth > 0.02f &&
    torsoHeight > 0.03f &&
    leftHandUp &&
    rightHandUp &&
    leftExtended &&
    rightExtended &&
    legsOpen;

// LUNGE POSE DETECTION

float leftKneeAngle = JointAngle(
    lm[23].x, lm[23].y,
    lm[25].x, lm[25].y,
    lm[27].x, lm[27].y
);

float rightKneeAngle = JointAngle(
    lm[24].x, lm[24].y,
    lm[26].x, lm[26].y,
    lm[28].x, lm[28].y
);

bool leftKneeBent =
    leftKneeAngle > 70f &&
    leftKneeAngle < 135f;

bool rightKneeBent =
    rightKneeAngle > 70f &&
    rightKneeAngle < 135f;

bool leftLegStraight = leftKneeAngle > 150f;
bool rightLegStraight = rightKneeAngle > 150f;

bool lungeLegs =
    (leftKneeBent && rightLegStraight) ||
    (rightKneeBent && leftLegStraight);

bool wideStance =
    legGap > shoulderWidth * 1.4f;

bool leftHandOnHip =
    System.Math.Abs(lm[15].y - lm[23].y)
    < torsoHeight * 0.4f &&
    System.Math.Abs(lm[15].x - lm[23].x)
    < shoulderWidth * 0.6f;

bool rightHandOnHip =
    System.Math.Abs(lm[16].y - lm[24].y)
    < torsoHeight * 0.4f &&
    System.Math.Abs(lm[16].x - lm[24].x)
    < shoulderWidth * 0.6f;

bool lungeArms =
    (leftArmHorizontal &&
     leftExtended &&
     rightHandOnHip) ||
    (rightArmHorizontal &&
     rightExtended &&
     leftHandOnHip);

bool lowerBodyVisible = legsVisible;

for (int j = 23; j <= 28; j++)
{
    if ((lm[j].visibility ?? 0f) < 0.5f)
        lowerBodyVisible = false;
}

bool isLungePose =
    visible &&
    lowerBodyVisible &&
    shoulderWidth > 0.02f &&
    torsoHeight > 0.03f &&
    wideStance &&
    lungeLegs &&
    lungeArms;


        // TREE POSE DETECTION

        // Check both hands together at chest
        float wristGap = UnityEngine.Vector2.Distance(
            new UnityEngine.Vector2(lm[15].x, lm[15].y),
            new UnityEngine.Vector2(lm[16].x, lm[16].y)
        );

        float shoulderCenterX =
            (lm[11].x + lm[12].x) / 2f;

        float shoulderCenterY =
            (lm[11].y + lm[12].y) / 2f;

        float handCenterX =
            (lm[15].x + lm[16].x) / 2f;

        float handCenterY =
            (lm[15].y + lm[16].y) / 2f;

        bool handsTogether =
            wristGap < shoulderWidth * 0.7f;

        bool handsAtChest =
            UnityEngine.Mathf.Abs(
                handCenterX - shoulderCenterX
            ) < shoulderWidth * 0.6f &&
            UnityEngine.Mathf.Abs(
                handCenterY -
                (shoulderCenterY + torsoHeight * 0.35f)
            ) < torsoHeight * 0.45f;

        // Check one knee bent, one leg straight
        bool leftTreeLeg =
            leftKneeAngle > 45f &&
            leftKneeAngle < 145f &&
            rightKneeAngle > 150f &&
            (lm[28].y - lm[27].y) >
                torsoHeight * 0.45f &&
            UnityEngine.Mathf.Abs(
                lm[25].x - lm[23].x
            ) > shoulderWidth * 0.3f;

        bool rightTreeLeg =
            rightKneeAngle > 45f &&
            rightKneeAngle < 145f &&
            leftKneeAngle > 150f &&
            (lm[27].y - lm[28].y) >
                torsoHeight * 0.45f &&
            UnityEngine.Mathf.Abs(
                lm[26].x - lm[24].x
            ) > shoulderWidth * 0.3f;

        bool isTreePose =
            visible &&
            legsVisible &&
            shoulderWidth > 0.02f &&
            torsoHeight > 0.03f &&
            handsTogether &&
            handsAtChest &&
            (leftTreeLeg || rightTreeLeg);

// POSE RESULT

string poseName = isTreePose
    ? "TREE POSE CORRECT"
    : isLungePose
        ? "LUNGE POSE CORRECT"
        : isYPose
            ? "Y-POSE CORRECT"
            : isTPose
                ? "T-POSE CORRECT"
                : "NO MATCH";

 // SHOW CORRECT ABOVE PLAYER'S HEAD

int playerId = GetPlayerId(poseIndex, hipX);

bool isCorrect =
    IsPoseFeedbackValid(poseIndex) && (
    isTPose ||
    isYPose ||
    isLungePose ||
    isTreePose);

PoseCorrectFollower.Report(
    playerId,
    lm[0].x,
    lm[0].y,
    isCorrect
);

                //UnityEngine.Debug.Log(
                 //   player + " | " + poseName
                //);
            }
        }
    }

    DisposeAllMasks(result);
}

// The sample keeps its original behavior unless a scene-specific runner overrides these hooks.
protected virtual PoseLandmarkerResult ProcessPoseResult(PoseLandmarkerResult result, long timestamp) => result;
protected virtual int GetPlayerId(int poseIndex, float hipX) => hipX < 0.5f ? 1 : 2;
protected virtual bool IsPoseFeedbackValid(int poseIndex) => true;

private float JointAngle(
    float ax, float ay,
    float bx, float by,
    float cx, float cy)
{
    var ba = new UnityEngine.Vector2(
        ax - bx, ay - by
    );

    var bc = new UnityEngine.Vector2(
        cx - bx, cy - by
    );

    return UnityEngine.Vector2.Angle(ba, bc);
}

    private void DisposeAllMasks(PoseLandmarkerResult result)
    {
      if (result.segmentationMasks != null)
      {
        foreach (var mask in result.segmentationMasks)
        {
          mask.Dispose();
        }
      }
    }
  }
}
