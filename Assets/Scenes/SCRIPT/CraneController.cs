using UnityEngine;
using UnityEngine.InputSystem;

public class CraneController : MonoBehaviour
{
    private enum CraneState
    {
        Idle,
        PlantFrontFoot,
        PullBodyForward,
        DragBackFoot,
        LowerBody
    }

    [Header("Crane Parts")]
    [SerializeField] private Transform body;
    [SerializeField] private Transform frontLeg;
    [SerializeField] private Transform backLeg;

    [Header("Height")]
    [SerializeField] private float maximumHeight = 3f;
    [SerializeField] private float raiseSpeed = 1.5f;
    [SerializeField] private float lowerSpeed = 1.5f;
    [SerializeField] private float legSpriteLength = 2.56f;

    [Header("Step Distance")]
    [SerializeField] private float minimumStepDistance = 2f;
    [SerializeField] private float heightDistanceMultiplier = 1f;

    [Header("Step Timing")]
    [SerializeField] private float plantFootDuration = 0.5f;
    [SerializeField] private float pullBodyDuration = 0.8f;
    [SerializeField] private float dragBackFootDuration = 0.5f;
    [SerializeField] private float frontFootLiftHeight = 0.5f;

    [Header("Cloud Step")]
    [Tooltip("Cho phép Hạc tự nhận mặt trên của mây thang máy")]
    [SerializeField] private bool canStepOnElevatorCloud = true;

    private CraneState state = CraneState.Idle;

    private Vector3 originalBodyLocalPosition;
    private Vector3 originalFrontLegLocalPosition;
    private Vector3 originalBackLegLocalPosition;

    private Vector3 originalFrontLegScale;
    private Vector3 originalBackLegScale;

    private Quaternion originalFrontLegLocalRotation;
    private Quaternion originalBackLegLocalRotation;

    private Vector3 frontFootPosition;
    private Vector3 backFootPosition;

    private Vector3 phaseStartFrontFoot;
    private Vector3 phaseTargetFrontFoot;

    private Vector3 phaseStartBackFoot;
    private Vector3 phaseTargetBackFoot;

    private Vector3 bodyStartPosition;
    private Vector3 bodyTargetPosition;

    private float originalFootSpacing;
    private float currentHeight;
    private float phaseTimer;

    private bool wasHoldingSpace;
    private bool inputLocked;

    private void Start()
    {
        if (body == null ||
            frontLeg == null ||
            backLeg == null)
        {
            Debug.LogError(
                "Chưa gán Body, Front Leg hoặc Back Leg!"
            );

            enabled = false;
            return;
        }

        originalBodyLocalPosition =
            body.localPosition;

        originalFrontLegLocalPosition =
            frontLeg.localPosition;

        originalBackLegLocalPosition =
            backLeg.localPosition;

        originalFrontLegScale =
            frontLeg.localScale;

        originalBackLegScale =
            backLeg.localScale;

        originalFrontLegLocalRotation =
            frontLeg.localRotation;

        originalBackLegLocalRotation =
            backLeg.localRotation;

        frontFootPosition =
            GetFootPosition(frontLeg);

        backFootPosition =
            GetFootPosition(backLeg);

        originalFootSpacing =
            frontFootPosition.x -
            backFootPosition.x;

        ApplyCranePose();
    }

    private void Update()
    {
        if (inputLocked)
        {
            return;
        }

        switch (state)
        {
            case CraneState.Idle:
                HandleHeightInput();
                break;

            case CraneState.PlantFrontFoot:
                AnimateFrontFoot();
                break;

            case CraneState.PullBodyForward:
                AnimateBodyForward();
                break;

            case CraneState.DragBackFoot:
                AnimateBackFootDrag();
                break;

            case CraneState.LowerBody:
                AnimateBodyLowering();
                break;
        }
    }

    private void HandleHeightInput()
    {
        bool isHoldingSpace =
            Keyboard.current != null &&
            Keyboard.current.spaceKey.isPressed;

        if (isHoldingSpace)
        {
            currentHeight =
                Mathf.MoveTowards(
                    currentHeight,
                    maximumHeight,
                    raiseSpeed * Time.deltaTime
                );

            ApplyCranePose();
        }
        else if (wasHoldingSpace)
        {
            if (currentHeight > 0.05f)
            {
                StartPlantingFrontFoot();
            }
        }

        wasHoldingSpace = isHoldingSpace;
    }

    private void StartPlantingFrontFoot()
    {
        float stepDistance =
            minimumStepDistance +
            currentHeight *
            heightDistanceMultiplier;

        phaseStartFrontFoot =
            frontFootPosition;

        Vector3 desiredFootPosition =
            frontFootPosition +
            Vector3.right *
            stepDistance;

        desiredFootPosition.y =
            frontFootPosition.y;

        phaseTargetFrontFoot =
            desiredFootPosition;

        /*
         * Nếu vị trí chân đáp nằm trên mây,
         * đổi Y của bàn chân thành mặt trên mây.
         */
        if (canStepOnElevatorCloud)
        {
            Vector3 cloudLandingPosition;

            bool foundCloud =
                CloudElevator.TryGetLandingPoint(
                    desiredFootPosition,
                    frontFootPosition.y,
                    out cloudLandingPosition
                );

            if (foundCloud)
            {
                phaseTargetFrontFoot =
                    cloudLandingPosition;
            }
        }

        /*
         * Thân Hạc di chuyển theo đúng khoảng
         * thay đổi của bàn chân, bao gồm cả X và Y.
         */
        Vector3 stepMovement =
            phaseTargetFrontFoot -
            phaseStartFrontFoot;

        bodyStartPosition =
            transform.position;

        bodyTargetPosition =
            transform.position +
            stepMovement;

        phaseTimer = 0f;
        wasHoldingSpace = false;

        state = CraneState.PlantFrontFoot;
    }

    private void AnimateFrontFoot()
    {
        phaseTimer += Time.deltaTime;

        float progress =
            GetProgress(
                phaseTimer,
                plantFootDuration
            );

        float smoothProgress =
            SmoothProgress(progress);

        frontFootPosition =
            Vector3.Lerp(
                phaseStartFrontFoot,
                phaseTargetFrontFoot,
                smoothProgress
            );

        frontFootPosition.y +=
            Mathf.Sin(progress * Mathf.PI) *
            frontFootLiftHeight;

        ApplyCranePose();

        if (progress >= 1f)
        {
            frontFootPosition =
                phaseTargetFrontFoot;

            phaseTimer = 0f;

            state =
                CraneState.PullBodyForward;
        }
    }

    private void AnimateBodyForward()
    {
        phaseTimer += Time.deltaTime;

        float progress =
            GetProgress(
                phaseTimer,
                pullBodyDuration
            );

        float smoothProgress =
            SmoothProgress(progress);

        transform.position =
            Vector3.Lerp(
                bodyStartPosition,
                bodyTargetPosition,
                smoothProgress
            );

        ApplyCranePose();

        if (progress >= 1f)
        {
            transform.position =
                bodyTargetPosition;

            phaseStartBackFoot =
                backFootPosition;

            phaseTargetBackFoot =
                frontFootPosition +
                Vector3.left *
                originalFootSpacing;

            /*
             * Chân sau phải được kéo lên
             * cùng độ cao với chân trước.
             */
            phaseTargetBackFoot.y =
                frontFootPosition.y;

            phaseTimer = 0f;

            state =
                CraneState.DragBackFoot;
        }
    }

    private void AnimateBackFootDrag()
    {
        phaseTimer += Time.deltaTime;

        float progress =
            GetProgress(
                phaseTimer,
                dragBackFootDuration
            );

        float smoothProgress =
            SmoothProgress(progress);

        backFootPosition =
            Vector3.Lerp(
                phaseStartBackFoot,
                phaseTargetBackFoot,
                smoothProgress
            );

        ApplyCranePose();

        if (progress >= 1f)
        {
            backFootPosition =
                phaseTargetBackFoot;

            phaseTimer = 0f;

            state =
                CraneState.LowerBody;
        }
    }

    private void AnimateBodyLowering()
    {
        currentHeight =
            Mathf.MoveTowards(
                currentHeight,
                0f,
                lowerSpeed *
                Time.deltaTime
            );

        ApplyCranePose();

        if (currentHeight <= 0.001f)
        {
            currentHeight = 0f;

            ApplyCranePose();

            state =
                CraneState.Idle;
        }
    }

    private void ApplyCranePose()
    {
        body.localPosition =
            originalBodyLocalPosition +
            Vector3.up *
            currentHeight;

        frontLeg.localPosition =
            originalFrontLegLocalPosition +
            Vector3.up *
            currentHeight;

        backLeg.localPosition =
            originalBackLegLocalPosition +
            Vector3.up *
            currentHeight;

        PointLegAtFoot(
            frontLeg,
            frontFootPosition,
            originalFrontLegScale
        );

        PointLegAtFoot(
            backLeg,
            backFootPosition,
            originalBackLegScale
        );
    }

    private void PointLegAtFoot(
        Transform leg,
        Vector3 footPosition,
        Vector3 originalScale)
    {
        Vector3 direction =
            footPosition -
            leg.position;

        float distance =
            direction.magnitude;

        float angle =
            Mathf.Atan2(
                direction.y,
                direction.x
            ) *
            Mathf.Rad2Deg +
            90f;

        leg.rotation =
            Quaternion.Euler(
                0f,
                0f,
                angle
            );

        Vector3 newScale =
            originalScale;

        newScale.y =
            distance /
            legSpriteLength;

        leg.localScale =
            newScale;
    }

    private Vector3 GetFootPosition(
        Transform leg)
    {
        float length =
            legSpriteLength *
            leg.localScale.y;

        return leg.position +
            leg.rotation *
            Vector3.down *
            length;
    }

    private float GetProgress(
        float timer,
        float duration)
    {
        return Mathf.Clamp01(
            timer /
            Mathf.Max(
                0.01f,
                duration
            )
        );
    }

    private float SmoothProgress(
        float progress)
    {
        return progress *
            progress *
            (3f - 2f * progress);
    }

    public void SetInputLocked(bool locked)
    {
        inputLocked = locked;

        if (locked)
        {
            wasHoldingSpace = false;
        }
    }

    public void MoveWithPlatform(
        Vector3 movement)
    {
        transform.position += movement;

        frontFootPosition += movement;
        backFootPosition += movement;

        phaseStartFrontFoot += movement;
        phaseTargetFrontFoot += movement;

        phaseStartBackFoot += movement;
        phaseTargetBackFoot += movement;

        bodyStartPosition += movement;
        bodyTargetPosition += movement;

        ApplyCranePose();
    }

    public void PrepareForFallPose()
    {
        currentHeight = 0f;
        phaseTimer = 0f;
        wasHoldingSpace = false;
        inputLocked = true;

        body.localPosition =
            originalBodyLocalPosition;

        frontLeg.localPosition =
            originalFrontLegLocalPosition;

        backLeg.localPosition =
            originalBackLegLocalPosition;

        frontLeg.localRotation =
            originalFrontLegLocalRotation;

        backLeg.localRotation =
            originalBackLegLocalRotation;

        frontLeg.localScale =
            originalFrontLegScale;

        backLeg.localScale =
            originalBackLegScale;
    }

    public Vector3 FrontFootWorldPosition =>
        frontFootPosition;

    public bool FrontFootHasLanded =>
        state ==
        CraneState.PullBodyForward;

    public bool IsStanding =>
        state ==
        CraneState.Idle;

    public bool IsPreparingStep =>
        state ==
        CraneState.Idle &&
        currentHeight > 0.05f;

    public bool IsStartingStep =>
        state ==
        CraneState.PlantFrontFoot;
}