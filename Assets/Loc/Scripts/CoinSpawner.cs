
using UnityEngine;

public class CoinSpawner : MonoBehaviour
{
    [Header("Item Prefabs")]
    public GameObject coinPrefab;
    public GameObject bombPrefab;

    [Header("Spawn Area")]
    public float minX = -8f;
    public float maxX = 8f;

    [Header("Spawn Settings")]
    public float spawnRate = 0.3f;
    public float fallSpeed = 3f;

    [Range(0f, 1f)]
    public float bombChance = 0.2f;

    private float timer;

    void Update()
    {
        if (Time.timeScale == 0f)
            return;

        timer += Time.deltaTime;

        if (timer >= spawnRate)
        {
            SpawnItem();
            timer = 0f;
        }
    }

    void SpawnItem()
    {
        float randomX = Random.Range(minX, maxX);

        float spawnY = transform.position.y;

        if (Camera.main != null)
        {
            spawnY = Camera.main.ViewportToWorldPoint(
                new Vector3(0.5f, 1f, 0f)
            ).y + 0.5f;
        }

        Vector3 spawnPosition = new Vector3(
            randomX,
            spawnY,
            0f
        );

        GameObject selectedPrefab;

        if (Random.value < bombChance)
        {
            selectedPrefab = bombPrefab;
        }
        else
        {
            selectedPrefab = coinPrefab;
        }

        if (selectedPrefab == null)
            return;

        GameObject item = Instantiate(
            selectedPrefab,
            spawnPosition,
            Quaternion.identity
        );

        Rigidbody2D rb = item.GetComponent<Rigidbody2D>();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.down * fallSpeed;
        }

        Destroy(item, 10f);
    }
}
