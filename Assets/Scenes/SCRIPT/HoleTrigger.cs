using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HoleTrigger : MonoBehaviour
{
    [Header("Fall Animation")]
    [SerializeField] private float fallDuration = 1f;
    [SerializeField] private float fallDepth = 2.5f;

    [Tooltip("Kích thước cuối cùng của Hạc")]
    [Range(0f, 1f)]
    [SerializeField] private float finalScale = 0.05f;

    [Tooltip("Hạc rơi được bao nhiêu phần trăm thì bắt đầu thu nhỏ")]
    [Range(0f, 0.9f)]
    [SerializeField] private float shrinkStart = 0.25f;

    [Tooltip("Hạc rơi được bao nhiêu phần trăm thì bắt đầu mờ")]
    [Range(0f, 0.9f)]
    [SerializeField] private float fadeStart = 0.55f;

    [Header("Respawn")]
    [SerializeField] private bool respawnAtStart = true;
    [SerializeField] private float respawnDelay = 0.4f;

    private Collider2D holeCollider;
    private SpriteRenderer holeRenderer;

    private CraneController craneController;
    private Collider2D frontFootSensor;
    private Collider2D backFootSensor;

    private MovingHole movingHole;

    private bool stepWasActive;
    private bool hasTriggered;

    private void Awake()
    {
        holeCollider =
            GetComponent<Collider2D>();

        holeRenderer =
            GetComponent<SpriteRenderer>();

        movingHole =
            GetComponent<MovingHole>();
    }

    private void Start()
    {
        craneController =
            FindAnyObjectByType<CraneController>();

        if (holeCollider == null)
        {
            Debug.LogError(
                gameObject.name +
                " chưa có Collider2D!"
            );

            enabled = false;
            return;
        }

        if (holeRenderer == null)
        {
            Debug.LogError(
                gameObject.name +
                " chưa có SpriteRenderer!"
            );

            enabled = false;
            return;
        }

        if (craneController == null)
        {
            Debug.LogError(
                "Không tìm thấy CraneController!"
            );

            enabled = false;
            return;
        }

        FindFootSensors();

        if (frontFootSensor == null ||
            backFootSensor == null)
        {
            Debug.LogError(
                "Không tìm thấy FrontFallSensor " +
                "hoặc BackFallSensor!"
            );

            enabled = false;
        }
    }

    private void FindFootSensors()
    {
        Collider2D[] craneColliders =
            craneController.GetComponentsInChildren
            <Collider2D>(true);

        foreach (Collider2D sensor
                 in craneColliders)
        {
            if (sensor.gameObject.name ==
                "FrontFallSensor")
            {
                frontFootSensor = sensor;
                PrepareSensor(sensor);
            }
            else if (sensor.gameObject.name ==
                     "BackFallSensor")
            {
                backFootSensor = sensor;
                PrepareSensor(sensor);
            }
        }
    }

    private void PrepareSensor(
        Collider2D sensor)
    {
        sensor.gameObject.SetActive(true);
        sensor.enabled = true;
        sensor.isTrigger = true;
    }

    private void Update()
    {
        if (hasTriggered ||
            craneController == null ||
            holeCollider == null)
        {
            return;
        }

        /*
         * Hạc đang thực hiện step.
         * Chưa kiểm tra hố trong lúc chân di chuyển.
         */
        if (!craneController.IsStanding)
        {
            stepWasActive = true;
            return;
        }

        /*
         * Hạc chưa thực hiện step mới.
         */
        if (!stepWasActive)
        {
            return;
        }

        /*
         * Hạc đã hoàn thành toàn bộ step.
         * Bắt đầu kiểm tra cả hai bàn chân.
         */
        Physics2D.SyncTransforms();

        bool frontFootTouchesHole =
            IsSensorOverlappingHole(
                frontFootSensor
            );

        bool backFootTouchesHole =
            IsSensorOverlappingHole(
                backFootSensor
            );

        stepWasActive = false;

        if (frontFootTouchesHole ||
            backFootTouchesHole)
        {
            string touchingFoot =
                frontFootTouchesHole
                    ? "chân trước"
                    : "chân sau";

            BeginFall(touchingFoot);
        }
        else
        {
            Debug.Log(
                "Hạc hoàn thành step an toàn."
            );
        }
    }

    /*
     * Chỉ trả về true khi sensor bàn chân
     * thật sự chồng lên collider của hố.
     */
    private bool IsSensorOverlappingHole(
        Collider2D sensor)
    {
        if (sensor == null ||
            holeCollider == null ||
            !sensor.enabled ||
            !holeCollider.enabled ||
            !sensor.gameObject.activeInHierarchy ||
            !holeCollider.gameObject.activeInHierarchy)
        {
            return false;
        }

        Physics2D.SyncTransforms();

        ColliderDistance2D distance =
            Physics2D.Distance(
                sensor,
                holeCollider
            );

        return distance.isOverlapped;
    }

    /*
     * MovingHole gọi trước khi di chuyển.
     */
    public bool TryFallBeforeHoleMoves()
    {
        if (hasTriggered)
        {
            return true;
        }

        if (craneController == null ||
            !craneController.IsStanding)
        {
            return false;
        }

        bool frontFootTouchesHole =
            IsSensorOverlappingHole(
                frontFootSensor
            );

        bool backFootTouchesHole =
            IsSensorOverlappingHole(
                backFootSensor
            );

        if (!frontFootTouchesHole &&
            !backFootTouchesHole)
        {
            return false;
        }

        string touchingFoot =
            frontFootTouchesHole
                ? "chân trước"
                : "chân sau";

        BeginFall(touchingFoot);

        return true;
    }

    private void BeginFall(
        string touchingFoot)
    {
        if (hasTriggered)
        {
            return;
        }

        hasTriggered = true;

        movingHole?.StopMovingForever();

        Debug.Log(
            touchingFoot +
            " chạm hố sau khi hoàn thành step: " +
            gameObject.name
        );

        StartCoroutine(
            FallIntoHole()
        );
    }

    private IEnumerator FallIntoHole()
    {
        /*
         * Đưa Hạc về tư thế đứng hoàn chỉnh
         * trước khi rơi.
         */
        craneController.PrepareForFallPose();
        craneController.SetInputLocked(true);
        craneController.enabled = false;

        Rigidbody2D craneRigidbody =
            craneController.GetComponent<Rigidbody2D>();

        if (craneRigidbody != null)
        {
            craneRigidbody.linearVelocity =
                Vector2.zero;

            craneRigidbody.angularVelocity = 0f;

            craneRigidbody.bodyType =
                RigidbodyType2D.Kinematic;

            craneRigidbody.simulated = false;
        }

        /*
         * Tắt collider để physics
         * không đẩy Hạc lên trời.
         */
        Collider2D[] craneColliders =
            craneController.GetComponentsInChildren
            <Collider2D>(true);

        foreach (Collider2D craneCollider
                 in craneColliders)
        {
            craneCollider.enabled = false;
        }

        SpriteRenderer[] craneRenderers =
            craneController.GetComponentsInChildren
            <SpriteRenderer>(true);

        if (craneRenderers.Length == 0)
        {
            Debug.LogError(
                "Không tìm thấy SpriteRenderer của Hạc!"
            );

            yield break;
        }

        SpriteRenderer bodyRenderer = null;

        foreach (SpriteRenderer renderer
                 in craneRenderers)
        {
            if (renderer.gameObject.name
                .ToLower()
                .Contains("body"))
            {
                bodyRenderer = renderer;
                break;
            }
        }

        if (bodyRenderer == null)
        {
            bodyRenderer =
                craneRenderers[0];
        }

        /*
         * Lưu màu ban đầu để Hạc
         * có thể mờ dần khi rơi.
         */
        Color[] originalColors =
            new Color[craneRenderers.Length];

        for (int index = 0;
             index < craneRenderers.Length;
             index++)
        {
            originalColors[index] =
                craneRenderers[index].color;
        }

        /*
         * Gom thân và hai chân vào
         * cùng một nhóm để rơi và thu nhỏ.
         */
        GameObject fallGroup =
            new GameObject(
                "CraneFallGroup"
            );

        Transform fallTransform =
            fallGroup.transform;

        fallTransform.position =
            bodyRenderer.bounds.center;

        fallTransform.localScale =
            Vector3.one;

        foreach (SpriteRenderer renderer
                 in craneRenderers)
        {
            renderer.transform.SetParent(
                fallTransform,
                true
            );

            /*
             * Đặt toàn bộ Hạc
             * phía sau miệng hố.
             */
            renderer.sortingLayerID =
                holeRenderer.sortingLayerID;

            renderer.sortingOrder =
                holeRenderer.sortingOrder - 1;
        }

        Vector3 startPosition =
            fallTransform.position;

        Vector3 targetPosition =
            startPosition +
            Vector3.down *
            Mathf.Max(
                0.5f,
                fallDepth
            );

        Vector3 startScale =
            Vector3.one;

        Vector3 targetScale =
            Vector3.one *
            Mathf.Clamp(
                finalScale,
                0f,
                1f
            );

        float duration =
            Mathf.Max(
                0.1f,
                fallDuration
            );

        float realShrinkStart =
            Mathf.Clamp(
                shrinkStart,
                0f,
                0.9f
            );

        float realFadeStart =
            Mathf.Clamp(
                fadeStart,
                0f,
                0.9f
            );

        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float progress =
                Mathf.Clamp01(
                    timer / duration
                );

            /*
             * Rơi tăng tốc dần.
             */
            float fallProgress =
                progress * progress;

            fallTransform.position =
                Vector3.Lerp(
                    startPosition,
                    targetPosition,
                    fallProgress
                );

            /*
             * Hạc rơi xuống một đoạn trước.
             * Sau Shrink Start mới bắt đầu nhỏ lại.
             */
            float rawScaleProgress =
                Mathf.InverseLerp(
                    realShrinkStart,
                    1f,
                    progress
                );

            float scaleProgress =
                rawScaleProgress *
                rawScaleProgress *
                (3f - 2f * rawScaleProgress);

            fallTransform.localScale =
                Vector3.Lerp(
                    startScale,
                    targetScale,
                    scaleProgress
                );

            /*
             * Hạc bắt đầu mờ sau Fade Start.
             */
            float fadeProgress =
                Mathf.InverseLerp(
                    realFadeStart,
                    1f,
                    progress
                );

            for (int index = 0;
                 index < craneRenderers.Length;
                 index++)
            {
                Color currentColor =
                    originalColors[index];

                currentColor.a =
                    originalColors[index].a *
                    (1f - fadeProgress);

                craneRenderers[index].color =
                    currentColor;
            }

            yield return null;
        }

        fallTransform.position =
            targetPosition;

        fallTransform.localScale =
            targetScale;

        /*
         * Đảm bảo Hạc biến mất hoàn toàn.
         */
        for (int index = 0;
             index < craneRenderers.Length;
             index++)
        {
            Color finalColor =
                craneRenderers[index].color;

            finalColor.a = 0f;

            craneRenderers[index].color =
                finalColor;
        }

        fallGroup.SetActive(false);

        craneController
            .gameObject
            .SetActive(false);

        if (respawnAtStart)
        {
            yield return new WaitForSeconds(
                respawnDelay
            );

            SceneManager.LoadScene(
                SceneManager
                    .GetActiveScene()
                    .name
            );
        }
    }
}