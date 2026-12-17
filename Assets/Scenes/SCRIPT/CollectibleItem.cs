
using UnityEngine;

public class CollectibleItem : MonoBehaviour
{
    [SerializeField] private int points = 10;

    private bool collected = false;

    private void OnTriggerEnter2D(Collider2D other)
    {
        Debug.Log("COIN TRIGGER: " + other.name);
        CheckCollect(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        Debug.Log("COIN COLLISION: " + collision.gameObject.name);
        CheckCollect(collision.collider);
    }

    private void CheckCollect(Collider2D other)
    {
        if (collected) return;

        CraneController crane =
            other.GetComponentInParent<CraneController>();

        if (crane == null && other.attachedRigidbody != null)
        {
            crane = other.attachedRigidbody
                .GetComponentInParent<CraneController>();
        }

        if (crane == null)
        {
            Debug.Log("Khong tim thay CraneController!");
            return;
        }

        collected = true;
        ScoreManager.AddScore(points);

        Debug.Log("DA NHAT DUOC " + gameObject.name);

        Destroy(gameObject);
    }
}
