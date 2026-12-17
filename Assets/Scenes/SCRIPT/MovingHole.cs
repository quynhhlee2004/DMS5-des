using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class MovingHole : MonoBehaviour
{
    [Header("Activation")]
    [SerializeField] private float activationDistance = 10f;

    [Header("Movement")]
    [SerializeField] private float moveDistance = 5f;
    [SerializeField] private float moveDuration = 0.3f;

    private CraneController craneController;
    private HoleTrigger holeTrigger;
    private Coroutine movementRoutine;

    private bool hasMoved;
    private bool isMoving;
    private bool movementBlockedForever;

    public bool HasMoved => hasMoved;
    public bool IsMoving => isMoving;

    private void Awake()
    {
        holeTrigger = GetComponent<HoleTrigger>();
    }

    private void Start()
    {
        craneController = FindAnyObjectByType<CraneController>();

        if (craneController == null)
        {
            Debug.LogError("MovingHole không tìm thấy CraneController!");
            enabled = false;
        }
    }

    private void Update()
    {
        if (craneController == null ||
            hasMoved ||
            isMoving ||
            movementBlockedForever ||
            Keyboard.current == null)
        {
            return;
        }

        if (!Keyboard.current.spaceKey.wasReleasedThisFrame)
        {
            return;
        }

        float distanceToFoot = Mathf.Abs(
            transform.position.x -
            craneController.FrontFootWorldPosition.x
        );

        if (distanceToFoot > activationDistance)
        {
            return;
        }

        // Ưu tiên kiểm tra va chạm trước khi cho hố chạy.
        if (holeTrigger != null &&
            holeTrigger.TryFallBeforeHoleMoves())
        {
            StopMovingForever();
            return;
        }

        movementRoutine = StartCoroutine(MoveHoleToTheRight());
    }

    public void StopMovingForever()
    {
        movementBlockedForever = true;

        if (movementRoutine != null)
        {
            StopCoroutine(movementRoutine);
            movementRoutine = null;
        }

        isMoving = false;
    }

    private IEnumerator MoveHoleToTheRight()
    {
        isMoving = true;

        Vector3 startPosition = transform.position;
        Vector3 targetPosition =
            startPosition + Vector3.right * moveDistance;

        float timer = 0f;

        while (timer < moveDuration &&
               !movementBlockedForever)
        {
            timer += Time.deltaTime;

            float progress = Mathf.Clamp01(
                timer / Mathf.Max(0.01f, moveDuration)
            );

            float smoothProgress =
                progress * progress * (3f - 2f * progress);

            transform.position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothProgress
            );

            yield return null;
        }

        if (!movementBlockedForever)
        {
            transform.position = targetPosition;
            hasMoved = true;
        }

        isMoving = false;
        movementRoutine = null;
    }
}
