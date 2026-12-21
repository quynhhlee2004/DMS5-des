
using UnityEngine;

public class BasketDamageEffect : MonoBehaviour
{
    [Header("References")]
    public Animator basketAnimator;
    public SpriteRenderer basketSprite;
    public ParticleSystem bombBurst;
    public ParticleSystem bombSmoke;
    public BoxCollider2D basketCollider;

    [Header("Damage Settings")]
    public float damageDuration = 5f;
    public Color burntColor = new Color(0.65f, 0.65f, 0.65f, 1f);

    private float damageTimer;
    private bool isDamaged;

    private Color originalColor;
    private Vector2 originalColliderSize;
    private Vector2 originalColliderOffset;

    private void Awake()
    {
        originalColor = basketSprite.color;
        originalColliderSize = basketCollider.size;
        originalColliderOffset = basketCollider.offset;

        basketAnimator.SetBool("IsDamaged", false);
    }

    public void TakeDamage()
    {
        isDamaged = true;
        damageTimer = damageDuration;

        basketAnimator.SetBool("IsDamaged", true);
        basketSprite.color = burntColor;

        bombBurst.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        bombBurst.Play();

        if (!bombSmoke.isEmitting)
        {
            bombSmoke.Play();
        }
    }

    private void Update()
    {
        if (!isDamaged) return;

        damageTimer -= Time.deltaTime;

        if (damageTimer <= 0f)
        {
            Recover();
        }
    }

    private void LateUpdate()
    {
        Transform visual = basketSprite.transform;
        Vector3 scale = visual.localScale;
        Vector3 position = visual.localPosition;

        basketCollider.size = new Vector2(
            originalColliderSize.x * Mathf.Abs(scale.x),
            originalColliderSize.y * Mathf.Abs(scale.y)
        );

        basketCollider.offset = new Vector2(
            originalColliderOffset.x * scale.x + position.x,
            originalColliderOffset.y * scale.y + position.y
        );
    }

    private void Recover()
    {
        isDamaged = false;
        damageTimer = 0f;

        basketAnimator.SetBool("IsDamaged", false);
        basketSprite.color = originalColor;

        bombSmoke.Stop(
            true,
            ParticleSystemStopBehavior.StopEmitting
        );
    }
}
