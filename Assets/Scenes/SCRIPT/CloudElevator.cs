using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public class CloudElevator : MonoBehaviour
{
    private static readonly List<CloudElevator>
        activeElevators =
            new List<CloudElevator>();

    [Header("References")]
    [SerializeField] private CraneController crane;
    [SerializeField] private CameraFollow cameraFollow;
    [SerializeField] private Transform bottomPoint;
    [SerializeField] private Transform topPoint;

    [Header("Cloud Landing")]
    [Tooltip("Khoảng cách bàn chân nằm phía trên mặt mây")]
    [SerializeField] private float standingOffset = 0.05f;

    [Tooltip("Nới rộng vùng nhận chân theo chiều ngang")]
    [SerializeField] private float horizontalTolerance = 0.5f;

    [Tooltip("Khoảng cách chân với mép trái và phải của mây")]
    [SerializeField] private float edgePadding = 0.15f;

    [Tooltip("Độ cao tối đa Hạc có thể bước lên")]
    [SerializeField] private float maximumBoardingHeight = 3f;

    [Tooltip("Sai số kiểm tra chân đã đáp trên mặt mây")]
    [SerializeField] private float landingVerticalTolerance = 0.3f;

    [Header("Elevator Movement")]
    [SerializeField] private float travelDuration = 2f;

    [SerializeField] private AnimationCurve movementCurve =
        AnimationCurve.EaseInOut(
            0f,
            0f,
            1f,
            1f
        );

    [Header("Return")]
    [SerializeField] private bool returnAfterCraneLeaves = true;
    [SerializeField] private float craneLeaveDistance = 2f;
    [SerializeField] private float returnDelay = 1f;

    private BoxCollider2D cloudCollider;

    private bool waitingForCraneStep;
    private bool elevatorMoving;
    private bool elevatorAtTop;

    private float craneXAfterDelivery;

    private void Awake()
    {
        cloudCollider =
            GetComponent<BoxCollider2D>();

        cloudCollider.isTrigger = true;

        if (crane == null)
        {
            crane =
                FindFirstObjectByType<
                    CraneController
                >();
        }

        if (cameraFollow == null)
        {
            cameraFollow =
                FindFirstObjectByType<
                    CameraFollow
                >();
        }
    }

    private void OnEnable()
    {
        if (!activeElevators.Contains(this))
        {
            activeElevators.Add(this);
        }
    }

    private void OnDisable()
    {
        activeElevators.Remove(this);
    }

    private void Start()
    {
        if (bottomPoint == null ||
            topPoint == null)
        {
            Debug.LogError(
                "CloudElevator chưa được gán Bottom Point hoặc Top Point!"
            );

            enabled = false;
            return;
        }

        transform.position =
            bottomPoint.position;
    }

    private void Update()
    {
        if (crane == null ||
            elevatorMoving)
        {
            return;
        }

        /*
         * Chân trước đã đáp trực tiếp
         * lên mặt trên của mây.
         */
        if (!elevatorAtTop &&
            !waitingForCraneStep &&
            crane.FrontFootHasLanded &&
            IsFrontFootOnCloud())
        {
            waitingForCraneStep = true;
        }

        /*
         * Chờ Hạc kéo thân, rút chân sau
         * và hạ thân xong rồi mới đi lên.
         */
        if (!elevatorAtTop &&
            waitingForCraneStep &&
            crane.IsStanding)
        {
            StartCoroutine(
                MoveElevatorUp()
            );
        }

        if (elevatorAtTop &&
            returnAfterCraneLeaves &&
            crane.IsStanding)
        {
            float distance =
                Mathf.Abs(
                    crane.transform.position.x -
                    craneXAfterDelivery
                );

            if (distance >= craneLeaveDistance)
            {
                StartCoroutine(
                    ReturnElevatorDown()
                );
            }
        }
    }

    /*
     * CraneController gọi hàm này trước khi
     * chân bắt đầu bước xuống.
     */
    public static bool TryGetLandingPoint(
        Vector3 desiredFootPosition,
        float currentFootY,
        out Vector3 landingPoint)
    {
        landingPoint =
            desiredFootPosition;

        CloudElevator bestElevator = null;
        Vector3 bestPosition =
            desiredFootPosition;

        float bestScore =
            float.MaxValue;

        foreach (CloudElevator elevator
                 in activeElevators)
        {
            if (elevator == null ||
                !elevator.isActiveAndEnabled ||
                elevator.elevatorMoving ||
                elevator.elevatorAtTop)
            {
                continue;
            }

            if (elevator.cloudCollider == null)
            {
                elevator.cloudCollider =
                    elevator.GetComponent<
                        BoxCollider2D
                    >();
            }

            Bounds bounds =
                elevator.cloudCollider.bounds;

            float cloudTopY =
                bounds.max.y +
                elevator.standingOffset;

            float heightDifference =
                cloudTopY -
                currentFootY;

            bool reachableHeight =
                heightDifference >= -0.5f &&
                heightDifference <=
                    elevator.maximumBoardingHeight;

            bool insideHorizontal =
                desiredFootPosition.x >=
                    bounds.min.x -
                    elevator.horizontalTolerance &&
                desiredFootPosition.x <=
                    bounds.max.x +
                    elevator.horizontalTolerance;

            if (!reachableHeight ||
                !insideHorizontal)
            {
                continue;
            }

            float minimumX =
                bounds.min.x +
                elevator.edgePadding;

            float maximumX =
                bounds.max.x -
                elevator.edgePadding;

            float landingX;

            if (minimumX <= maximumX)
            {
                landingX =
                    Mathf.Clamp(
                        desiredFootPosition.x,
                        minimumX,
                        maximumX
                    );
            }
            else
            {
                landingX =
                    bounds.center.x;
            }

            Vector3 possiblePosition =
                new Vector3(
                    landingX,
                    cloudTopY,
                    desiredFootPosition.z
                );

            float score =
                Mathf.Abs(
                    desiredFootPosition.x -
                    landingX
                ) +
                Mathf.Abs(
                    heightDifference
                ) *
                0.01f;

            if (score < bestScore)
            {
                bestScore = score;

                bestElevator =
                    elevator;

                bestPosition =
                    possiblePosition;
            }
        }

        if (bestElevator == null)
        {
            return false;
        }

        landingPoint =
            bestPosition;

        return true;
    }

    private bool IsFrontFootOnCloud()
    {
        Vector3 footPosition =
            crane.FrontFootWorldPosition;

        Bounds bounds =
            cloudCollider.bounds;

        float cloudTopY =
            bounds.max.y +
            standingOffset;

        bool insideHorizontal =
            footPosition.x >=
                bounds.min.x -
                horizontalTolerance &&
            footPosition.x <=
                bounds.max.x +
                horizontalTolerance;

        bool correctHeight =
            Mathf.Abs(
                footPosition.y -
                cloudTopY
            ) <= landingVerticalTolerance;

        return
            insideHorizontal &&
            correctHeight;
    }

    private IEnumerator MoveElevatorUp()
    {
        elevatorMoving = true;

        crane.SetInputLocked(true);

        Vector3 startPosition =
            transform.position;

        Vector3 targetPosition =
            topPoint.position;

        float timer = 0f;

        while (timer < travelDuration)
        {
            timer += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    timer /
                    Mathf.Max(
                        0.01f,
                        travelDuration
                    )
                );

            float smoothProgress =
                movementCurve.Evaluate(
                    progress
                );

            Vector3 previousPosition =
                transform.position;

            Vector3 newPosition =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    smoothProgress
                );

            transform.position =
                newPosition;

            Vector3 movement =
                newPosition -
                previousPosition;

            crane.MoveWithPlatform(
                movement
            );

            if (cameraFollow != null)
            {
                cameraFollow.MoveVerticalBy(
                    movement.y
                );
            }

            yield return null;
        }

        Vector3 finalMovement =
            targetPosition -
            transform.position;

        transform.position =
            targetPosition;

        crane.MoveWithPlatform(
            finalMovement
        );

        if (cameraFollow != null)
        {
            cameraFollow.MoveVerticalBy(
                finalMovement.y
            );
        }

        elevatorAtTop = true;
        elevatorMoving = false;
        waitingForCraneStep = false;

        craneXAfterDelivery =
            crane.transform.position.x;

        crane.SetInputLocked(false);
    }

    private IEnumerator ReturnElevatorDown()
    {
        elevatorMoving = true;

        yield return new WaitForSeconds(
            returnDelay
        );

        Vector3 startPosition =
            transform.position;

        Vector3 targetPosition =
            bottomPoint.position;

        float timer = 0f;

        while (timer < travelDuration)
        {
            timer += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    timer /
                    Mathf.Max(
                        0.01f,
                        travelDuration
                    )
                );

            float smoothProgress =
                movementCurve.Evaluate(
                    progress
                );

            transform.position =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    smoothProgress
                );

            yield return null;
        }

        transform.position =
            targetPosition;

        elevatorAtTop = false;
        elevatorMoving = false;
        waitingForCraneStep = false;
    }
}