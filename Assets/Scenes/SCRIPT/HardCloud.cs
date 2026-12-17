using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class HardCloud : MonoBehaviour
{
    [Header("Contact Area")]
    [Tooltip("Thu nhỏ vùng chạm ở hai bên mây")]
    [Range(0f, 0.45f)]
    [SerializeField] private float horizontalInset = 0.15f;

    [Tooltip("Thu nhỏ vùng chạm phía trên và dưới mây")]
    [Range(0f, 0.45f)]
    [SerializeField] private float verticalInset = 0.2f;

    [Header("Lightning")]
    [SerializeField] private float lightningDuration = 0.8f;
    [SerializeField] private float lightningWidth = 0.15f;
    [SerializeField] private int lightningSegments = 10;
    [SerializeField] private float lightningZigzag = 0.35f;

    [Tooltip("Độ lệch điểm bắt đầu sét tại đáy mây")]
    [SerializeField] private float cloudStartOffset = 0.05f;

    [Header("Crane Flash")]
    [SerializeField] private float flashInterval = 0.08f;

    [Header("Restart")]
    [SerializeField] private bool restartAfterStrike = true;
    [SerializeField] private float restartDelay = 0.5f;

    private BoxCollider2D cloudCollider;
    private Rigidbody2D cloudRigidbody;
    private SpriteRenderer cloudRenderer;

    private bool hasStruck;

    private void Reset()
    {
        ConfigureCloud();
    }

    private void OnValidate()
    {
        ConfigureCloud();
    }

    private void Awake()
    {
        ConfigureCloud();
    }

    private void ConfigureCloud()
    {
        cloudCollider =
            GetComponent<BoxCollider2D>();

        cloudRigidbody =
            GetComponent<Rigidbody2D>();

        cloudRenderer =
            GetComponent<SpriteRenderer>();

        if (cloudCollider != null)
        {
            cloudCollider.isTrigger = true;
        }

        if (cloudRigidbody != null)
        {
            /*
             * Kinematic không bị rơi,
             * nhưng vẫn phát hiện Trigger.
             */
            cloudRigidbody.bodyType =
                RigidbodyType2D.Kinematic;

            cloudRigidbody.gravityScale = 0f;

            cloudRigidbody.linearVelocity =
                Vector2.zero;

            cloudRigidbody.angularVelocity = 0f;

            cloudRigidbody.freezeRotation = true;

            cloudRigidbody.simulated = true;
        }
    }

    private void OnTriggerEnter2D(
        Collider2D other)
    {
        TryStrikeCrane(other);
    }

    /*
     * Nếu collider ngoài của mây chạm trước,
     * tiếp tục kiểm tra đến khi Hạc thật sự
     * chạm phần hình mây nhìn thấy.
     */
    private void OnTriggerStay2D(
        Collider2D other)
    {
        TryStrikeCrane(other);
    }

    private void TryStrikeCrane(
        Collider2D other)
    {
        if (hasStruck ||
            other == null ||
            cloudRenderer == null)
        {
            return;
        }

        CraneController crane =
            other.GetComponentInParent
            <CraneController>();

        if (crane == null)
        {
            return;
        }

        /*
         * Không dùng toàn bộ BoxCollider của mây.
         * Chỉ dùng vùng hình mây đã thu nhỏ.
         */
        if (!IsActuallyTouchingCloud(other))
        {
            return;
        }

        hasStruck = true;

        StartCoroutine(
            StrikeCrane(crane)
        );
    }

    private bool IsActuallyTouchingCloud(
        Collider2D craneCollider)
    {
        Bounds cloudHitBounds =
            GetCloudHitBounds();

        Bounds craneBounds =
            craneCollider.bounds;

        return cloudHitBounds.Intersects(
            craneBounds
        );
    }

    /*
     * Tạo vùng chạm nhỏ hơn hình mây.
     * Việc này loại bỏ phần trong suốt
     * và collider quá lớn quanh sprite.
     */
    private Bounds GetCloudHitBounds()
    {
        Bounds cloudBounds =
            cloudRenderer.bounds;

        float newWidth =
            cloudBounds.size.x *
            (1f - horizontalInset * 2f);

        float newHeight =
            cloudBounds.size.y *
            (1f - verticalInset * 2f);

        newWidth =
            Mathf.Max(
                0.05f,
                newWidth
            );

        newHeight =
            Mathf.Max(
                0.05f,
                newHeight
            );

        Bounds hitBounds =
            new Bounds(
                cloudBounds.center,
                new Vector3(
                    newWidth,
                    newHeight,
                    cloudBounds.size.z
                )
            );

        return hitBounds;
    }

    private IEnumerator StrikeCrane(
        CraneController crane)
    {
        /*
         * Dừng Hạc ngay khi chạm mây.
         */
        crane.enabled = false;

        Rigidbody2D craneRigidbody =
            crane.GetComponent<Rigidbody2D>();

        if (craneRigidbody != null)
        {
            craneRigidbody.linearVelocity =
                Vector2.zero;

            craneRigidbody.angularVelocity = 0f;

            craneRigidbody.bodyType =
                RigidbodyType2D.Kinematic;

            craneRigidbody.gravityScale = 0f;

            craneRigidbody.simulated = false;
        }

        /*
         * Tắt collider để không bị đánh
         * nhiều lần trong cùng một lượt.
         */
        Collider2D[] craneColliders =
            crane.GetComponentsInChildren
            <Collider2D>(true);

        foreach (Collider2D craneCollider
                 in craneColliders)
        {
            craneCollider.enabled = false;
        }

        SpriteRenderer[] craneRenderers =
            crane.GetComponentsInChildren
            <SpriteRenderer>(true);

        Vector3 craneCenter =
            crane.transform.position;

        foreach (SpriteRenderer renderer
                 in craneRenderers)
        {
            if (renderer.name
                .ToLower()
                .Contains("body"))
            {
                craneCenter =
                    renderer.bounds.center;

                break;
            }
        }

        /*
         * Sét xuất phát từ chính đám mây.
         */
        GameObject lightning =
            CreateLightning(craneCenter);

        yield return StartCoroutine(
            FlashCrane(
                craneRenderers,
                lightningDuration
            )
        );

        if (lightning != null)
        {
            Destroy(lightning);
        }

        if (restartAfterStrike)
        {
            yield return new WaitForSeconds(
                restartDelay
            );

            SceneManager.LoadScene(
                SceneManager
                    .GetActiveScene()
                    .name
            );
        }
    }

    private GameObject CreateLightning(
        Vector3 targetPosition)
    {
        GameObject lightningObject =
            new GameObject(
                "LightningStrike"
            );

        LineRenderer lineRenderer =
            lightningObject
                .AddComponent<LineRenderer>();

        Shader lightningShader =
            Shader.Find(
                "Sprites/Default"
            );

        if (lightningShader != null)
        {
            lineRenderer.material =
                new Material(
                    lightningShader
                );
        }

        lineRenderer.startColor =
            new Color(
                1f,
                0.95f,
                0.1f,
                1f
            );

        lineRenderer.endColor =
            Color.white;

        lineRenderer.startWidth =
            lightningWidth;

        lineRenderer.endWidth =
            lightningWidth * 0.5f;

        lineRenderer.useWorldSpace = true;

        lineRenderer.numCapVertices = 4;
        lineRenderer.numCornerVertices = 4;

        lineRenderer.sortingLayerID =
            cloudRenderer.sortingLayerID;

        lineRenderer.sortingOrder =
            cloudRenderer.sortingOrder + 20;

        int safeSegmentCount =
            Mathf.Max(
                3,
                lightningSegments
            );

        lineRenderer.positionCount =
            safeSegmentCount + 1;

        Bounds cloudBounds =
            cloudRenderer.bounds;

        /*
         * Điểm X bắt đầu nằm ngay phía trên Hạc,
         * nhưng không vượt ra ngoài đám mây.
         */
        float lightningStartX =
            Mathf.Clamp(
                targetPosition.x,
                cloudBounds.min.x,
                cloudBounds.max.x
            );

        /*
         * Đáy mây là điểm xuất phát tia sét.
         */
        Vector3 startPosition =
            new Vector3(
                lightningStartX,
                cloudBounds.min.y +
                cloudStartOffset,
                targetPosition.z
            );

        for (int index = 0;
             index <= safeSegmentCount;
             index++)
        {
            float progress =
                index /
                (float)safeSegmentCount;

            Vector3 point =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    progress
                );

            /*
             * Làm sét ngoằn ngoèo,
             * trừ điểm đầu và điểm cuối.
             */
            if (index > 0 &&
                index < safeSegmentCount)
            {
                point.x +=
                    Random.Range(
                        -lightningZigzag,
                        lightningZigzag
                    );
            }

            point.z =
                targetPosition.z;

            lineRenderer.SetPosition(
                index,
                point
            );
        }

        return lightningObject;
    }

    private IEnumerator FlashCrane(
        SpriteRenderer[] renderers,
        float duration)
    {
        if (renderers == null ||
            renderers.Length == 0)
        {
            yield return new WaitForSeconds(
                duration
            );

            yield break;
        }

        Color[] originalColors =
            new Color[renderers.Length];

        for (int index = 0;
             index < renderers.Length;
             index++)
        {
            originalColors[index] =
                renderers[index].color;
        }

        Color lightningColor =
            new Color(
                1f,
                0.85f,
                0.1f,
                1f
            );

        float safeFlashInterval =
            Mathf.Max(
                0.02f,
                flashInterval
            );

        float timer = 0f;
        bool showLightningColor = true;

        while (timer < duration)
        {
            for (int index = 0;
                 index < renderers.Length;
                 index++)
            {
                if (renderers[index] == null)
                {
                    continue;
                }

                renderers[index].color =
                    showLightningColor
                        ? lightningColor
                        : Color.white;
            }

            showLightningColor =
                !showLightningColor;

            yield return new WaitForSeconds(
                safeFlashInterval
            );

            timer +=
                safeFlashInterval;
        }

        for (int index = 0;
             index < renderers.Length;
             index++)
        {
            if (renderers[index] != null)
            {
                renderers[index].color =
                    originalColors[index];
            }
        }
    }
}