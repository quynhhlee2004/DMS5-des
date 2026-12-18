
using UnityEngine;
using UnityEngine.InputSystem;

public class BasketMovement : MonoBehaviour
{
    public int playerNumber = 1;

    public float moveSpeed = 7f;
    public float minX = -7f;
    public float maxX = 7f;

    private Rigidbody2D rb;
    private float moveInput;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    void Update()
    {
        moveInput = 0f;

        if (Keyboard.current == null)
            return;

        // Player 1 - Arrow keys
        if (playerNumber == 1)
        {
            if (Keyboard.current.leftArrowKey.isPressed)
                moveInput -= 1f;

            if (Keyboard.current.rightArrowKey.isPressed)
                moveInput += 1f;
        }

        // Player 2 - A and D
        else if (playerNumber == 2)
        {
            if (Keyboard.current.aKey.isPressed)
                moveInput -= 1f;

            if (Keyboard.current.dKey.isPressed)
                moveInput += 1f;
        }
    }

    void FixedUpdate()
    {
        float newX = rb.position.x
            + moveInput * moveSpeed * Time.fixedDeltaTime;

        newX = Mathf.Clamp(newX, minX, maxX);

        rb.MovePosition(new Vector2(newX, rb.position.y));
    }
}
