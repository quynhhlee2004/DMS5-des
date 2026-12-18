
using UnityEngine;
using Mediapipe.Unity;
using System.Collections.Generic;

[DefaultExecutionOrder(1000)]
public class HandTrackingColor : MonoBehaviour
{
    private MultiHandLandmarkListAnnotation annotation;

    private readonly Dictionary<HandLandmarkListAnnotation, Color>
        previousColors = new();

    void Awake()
    {
        annotation =
            GetComponent<MultiHandLandmarkListAnnotation>();
    }

    void LateUpdate()
    {
        if (annotation == null)
            return;

        for (int i = 0; i < annotation.count; i++)
        {
            var hand = annotation[i];

            if (hand == null || !hand.gameObject.activeInHierarchy)
                continue;

            var point = hand.GetComponentInChildren<PointAnnotation>();

            if (point == null)
                continue;

            var pointRenderer = point.GetComponent<Renderer>();

            if (pointRenderer == null)
                continue;

            Color handColor = pointRenderer.material.color;

            if (!previousColors.TryGetValue(hand, out Color oldColor)
                || oldColor != handColor)
            {
                hand.SetConnectionColor(handColor);
                previousColors[hand] = handColor;
            }
        }
    }
}
