
using UnityEngine;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public class LocalHandInput : MonoBehaviour
{
    [Header("Camera Settings")]
    public bool mirrorX = true;
    public bool swapHandedness = true;

    [Header("Smoothing")]
    public float smoothTime = 0.02f;

    [Header("Tracking Status")]
    public bool hasP1;
    public bool hasP2;

    [Range(0f, 1f)]
    public float player1X = 0.25f;

    [Range(0f, 1f)]
    public float player2X = 0.75f;

    private float velocity1;
    private float velocity2;

    void Update()
    {
        NativeHandBridge.TryReadHands(
            out float left,
            out float right,
            out bool hasLeft,
            out bool hasRight
        );

        float targetP1 = swapHandedness ? right : left;
        float targetP2 = swapHandedness ? left : right;

        hasP1 = swapHandedness ? hasRight : hasLeft;
        hasP2 = swapHandedness ? hasLeft : hasRight;

        if (mirrorX)
        {
            targetP1 = 1f - targetP1;
            targetP2 = 1f - targetP2;
        }

        if (hasP1)
        {
            player1X = Mathf.SmoothDamp(
                player1X,
                Mathf.Clamp01(targetP1),
                ref velocity1,
                smoothTime
            );
        }
        else
        {
            velocity1 = 0f;
        }

        if (hasP2)
        {
            player2X = Mathf.SmoothDamp(
                player2X,
                Mathf.Clamp01(targetP2),
                ref velocity2,
                smoothTime
            );
        }
        else
        {
            velocity2 = 0f;
        }
    }

    public bool TryGetHand(int player, out float x)
    {
        x = player == 1 ? player1X : player2X;

        return isActiveAndEnabled &&
            (player == 1 ? hasP1 : hasP2);
    }
}
