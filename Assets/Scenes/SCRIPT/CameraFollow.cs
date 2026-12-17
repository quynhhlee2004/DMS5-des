using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private float followSpeed = 5f;

    private float horizontalOffset;
    private float fixedY;
    private float fixedZ;

    private void Start()
    {
        if (target == null)
        {
            Debug.LogError(
                "CameraFollow chưa được gán Target!"
            );

            enabled = false;
            return;
        }

        horizontalOffset =
            transform.position.x -
            target.position.x;

        fixedY =
            transform.position.y;

        fixedZ =
            transform.position.z;
    }

    private void LateUpdate()
    {
        Vector3 targetPosition =
            new Vector3(
                target.position.x +
                horizontalOffset,
                fixedY,
                fixedZ
            );

        transform.position =
            Vector3.Lerp(
                transform.position,
                targetPosition,
                followSpeed *
                Time.deltaTime
            );
    }

    /*
     * CloudElevator dùng hàm này để
     * đưa camera lên cùng thang máy.
     */
    public void MoveVerticalBy(float distance)
    {
        fixedY += distance;
    }
}