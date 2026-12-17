using UnityEngine;

public class BackgroundFollow : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;

    private float horizontalOffset;
    private float fixedY;
    private float fixedZ;

    private void Start()
    {
        if (cameraTransform == null)
        {
            Debug.LogError(
                "BackgroundFollow chưa được gán Camera!"
            );

            enabled = false;
            return;
        }

        horizontalOffset =
            transform.position.x -
            cameraTransform.position.x;

        fixedY = transform.position.y;
        fixedZ = transform.position.z;
    }

    private void LateUpdate()
    {
        transform.position = new Vector3(
            cameraTransform.position.x +
            horizontalOffset,
            fixedY,
            fixedZ
        );
    }
}