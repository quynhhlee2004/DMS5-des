
using UnityEngine;
using UnityEngine.InputSystem;

public class ControllerBasketPlayers : MonoBehaviour
{
    [Header("Players")]
    public Rigidbody2D player1;
    public Rigidbody2D player2;

    [Header("Movement")]
    public float moveSpeed = 7f;
    public float minX = -7f;
    public float maxX = 7f;

    [Header("Hand Tracking")]
    public LocalHandInput handInput;
    public bool useHandTracking = true;
    public float handMoveSpeed = 12f;

    [Header("Basket Collision")]
    public float contactDistance = 3f;
    public float bounceResetGap = 0.8f;

    [Header("Elastic Bounce")]
    public float bounceImpulse = 40f;
    public float springStrength = 120f;
    public float damping = 7f;
    [Range(0f, 0.5f)]
    public float returnBounciness = 0.12f;

    private float input1;
    private float input2;

    private float baseX1;
    private float baseX2;
    private float direction;

    private bool canBounce = true;

    private float bounceOffset = 0f;
    private float bounceVelocity = 0f;

    void Start()
    {
        if (player1 == null || player2 == null)
        {
            Debug.LogError("Assign both baskets!");
            enabled = false;
            return;
        }

        baseX1 = player1.position.x;
        baseX2 = player2.position.x;

        direction = baseX1 <= baseX2 ? 1f : -1f;
    }

    void Update()
    {
        input1 = 0f;
        input2 = 0f;

        if (Keyboard.current == null) return;

        if (Keyboard.current.leftArrowKey.isPressed)
            input1 -= 1f;

        if (Keyboard.current.rightArrowKey.isPressed)
            input1 += 1f;

        if (Keyboard.current.aKey.isPressed)
            input2 -= 1f;

        if (Keyboard.current.dKey.isPressed)
            input2 += 1f;
    }

    float GetNextPosition(
        int playerNumber,
        float currentX,
        float keyboardInput,
        float dt)
    {
        if (keyboardInput != 0f)
        {
            return currentX +
                keyboardInput * moveSpeed * dt;
        }

        if (useHandTracking && handInput != null)
        {
            if (handInput.TryGetHand(
                playerNumber, out float handX))
            {
                float targetX = Mathf.Lerp(
                    minX, maxX, Mathf.Clamp01(handX)
                );

                return Mathf.MoveTowards(
                    currentX,
                    targetX,
                    handMoveSpeed * dt
                );
            }
        }

        return currentX;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;

        // Positions requested by keyboard or hands
        float next1 = Mathf.Clamp(
            GetNextPosition(1, baseX1, input1, dt),
            minX, maxX
        );

        float next2 = Mathf.Clamp(
            GetNextPosition(2, baseX2, input2, dt),
            minX, maxX
        );

        float oldGap = (baseX2 - baseX1) * direction;
        float gap = (next2 - next1) * direction;

        bool approaching = gap < oldGap - 0.001f;

        // Allow a new collision only after
        // the baskets have separated.
        bool springSettled =
            bounceOffset < 0.01f &&
            Mathf.Abs(bounceVelocity) < 0.3f;

        if (!canBounce && springSettled &&
            gap > contactDistance + bounceResetGap)
        {
            canBounce = true;
        }

        // One elastic impulse per contact
        if (canBounce &&
            gap <= contactDistance &&
            approaching)
        {
            bounceVelocity = bounceImpulse;
            canBounce = false;
        }

        // Keep basket bodies from overlapping
        if (gap < contactDistance)
        {
            float half = contactDistance * 0.5f;

            float middle = Mathf.Clamp(
                (next1 + next2) * 0.5f,
                minX + half,
                maxX - half
            );

            next1 = middle - direction * half;
            next2 = middle + direction * half;
        }

        baseX1 = next1;
        baseX2 = next2;

        // Spring + damping simulation
        float acceleration =
            -springStrength * bounceOffset
            -damping * bounceVelocity;

        bounceVelocity += acceleration * dt;
        bounceOffset += bounceVelocity * dt;

        // Small secondary rebound.
        // Never allow inward overlap.
        if (bounceOffset < 0f)
        {
            bounceOffset = 0f;

            if (Mathf.Abs(bounceVelocity) > 1f)
            {
                bounceVelocity =
                    Mathf.Abs(bounceVelocity)
                    * returnBounciness;
            }
            else
            {
                bounceVelocity = 0f;
            }
        }

        // Stop tiny vibrations
        if (bounceOffset < 0.005f &&
            Mathf.Abs(bounceVelocity) < 0.3f)
        {
            bounceOffset = 0f;
            bounceVelocity = 0f;
        }

        // Apply outward elastic displacement
        float finalX1 = Mathf.Clamp(
            baseX1 - direction * bounceOffset,
            minX, maxX
        );

        float finalX2 = Mathf.Clamp(
            baseX2 + direction * bounceOffset,
            minX, maxX
        );

        player1.MovePosition(
            new Vector2(finalX1, player1.position.y)
        );

        player2.MovePosition(
            new Vector2(finalX2, player2.position.y)
        );
    }
}
