
using UnityEngine;
using UnityEngine.Events;
using System.Collections;
using Unity.XR.CoreUtils;



#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class HorizontalsHeroAnimation : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera arCamera;
    [SerializeField] private Transform paintingStrips;
    [SerializeField] private GameObject whiteOverlay;
    [SerializeField] private GameObject spawnGlow;
    [SerializeField] private GameObject tapPrompt;

    [Header("Position Settings")]
    [SerializeField] private float spawnBehindCamera = 1.5f;
    [SerializeField] private float sideDistance = 1.5f;
    [SerializeField] private float verticalSpread = 0.8f;

    [Header("Animation Settings")]
    [SerializeField] private float totalDuration = 10f;
    [SerializeField] private float flightDuration = 3f;
    [SerializeField] private float initialDelay = 0.5f;
    [SerializeField] private float stretchAmount = 1.5f;
    [SerializeField] private float rotationAmount = 180f;

    [Header("Fade Settings")]
    [SerializeField] private float fadeDuration = 1.5f;
    private Renderer[] fadeRenderers;
    private MaterialPropertyBlock fadeBlock;
    private Coroutine fadeCoroutine;

    [Header("Events")]
    public UnityEvent onAnimationStarted;
    public UnityEvent onAnimationFinished;

    private class Strip
    {
        public Transform transform;

        public Vector3 finalPosition;
        public Quaternion finalRotation;
        public Vector3 finalScale;

        public Vector3 control1;
        public Vector3 control2;
        public Vector3 spin;

        public float delay;
        public bool arrived;
    }

    private Strip[] strips;
    private Collider overlayCollider;

    private Vector3 spawnPosition;

    private float elapsed;
    private float activeFlightDuration;
    private float activeTotalDuration;

    private bool isPlaying;
    private bool hasCompleted;
    private bool inputReady;

    private ARBackgroundDimmer envDimmer;

    private void Awake()
    {
        if (paintingStrips == null)
        {
            Debug.LogError("Assign Painting Strips.");
            enabled = false;
            return;
        }

        strips = new Strip[paintingStrips.childCount];

        for (int i = 0; i < strips.Length; i++)
        {
            Transform child = paintingStrips.GetChild(i);

            strips[i] = new Strip
            {
                transform = child,
                finalPosition = child.localPosition,
                finalRotation = child.localRotation,
                finalScale = child.localScale
            };
        }

        if (whiteOverlay != null)
            overlayCollider =
                whiteOverlay.GetComponent<Collider>();

        fadeRenderers = GetComponentsInChildren<Renderer>(true);
        fadeBlock = new MaterialPropertyBlock();

        ResetAnimation();
    }

    private void Update()
    {
        if (arCamera == null)
            arCamera = Camera.main;

        if (!isPlaying && !hasCompleted)
            DetectTap();
    }

    private void DetectTap()
    {
        if (arCamera == null || overlayCollider == null)
            return;

#if ENABLE_INPUT_SYSTEM

        if (!inputReady)
        {
            bool touchHeld = Touchscreen.current != null
                && Touchscreen.current.primaryTouch.press.isPressed;
            bool mouseHeld = Mouse.current != null && Mouse.current.leftButton.isPressed;
            inputReady = !touchHeld && !mouseHeld;
            return;
        }

        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press
                .wasPressedThisFrame)
        {
            TryTap(
                Touchscreen.current.primaryTouch.position
                    .ReadValue()
            );

            return;
        }

        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            TryTap(Mouse.current.position.ReadValue());
        }

#elif ENABLE_LEGACY_INPUT_MANAGER

        if (!inputReady)
        {
            inputReady = Input.touchCount == 0 && !Input.GetMouseButton(0);
            return;
        }

        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);

            if (touch.phase == TouchPhase.Began)
                TryTap(touch.position);
        }
        else if (Input.GetMouseButtonDown(0))
        {
            TryTap(Input.mousePosition);
        }

#endif
    }

    private void TryTap(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);

        if (overlayCollider.Raycast(
            ray, out RaycastHit hit, 100f))
        {
            PlayAnimation();
        }
    }

    [ContextMenu("Play Animation")]
    public void PlayAnimation()
    {
        if (!Application.isPlaying || isPlaying)
            return;

        if (strips == null || strips.Length == 0)
            return;

        if (arCamera == null)
            arCamera = Camera.main;

        if (arCamera == null)
        {
            Debug.LogError("No AR Camera found.");
            return;
        }

        ResetAnimation();

        // Record the initial camera pose.
        Vector3 cameraPosition =
            arCamera.transform.position;

        Vector3 forward = Vector3.ProjectOnPlane(
            arCamera.transform.forward,
            Vector3.up
        );

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;

        forward.Normalize();

        Vector3 right = Vector3.Cross(
            Vector3.up, forward
        ).normalized;

        // Fixed world-space spawn position.
        spawnPosition =
            cameraPosition - forward * spawnBehindCamera;

        // Do NOT move the painting root.
        // It must remain aligned with the tracked image.

        if (spawnGlow != null)
        {
            spawnGlow.transform.position = spawnPosition;
            spawnGlow.SetActive(true);
        }

        ShuffleStrips();

        activeTotalDuration =
            Mathf.Max(0.1f, totalDuration);

        activeFlightDuration = Mathf.Clamp(
            flightDuration, 0.1f, activeTotalDuration
        );

        float lastDelay =
            activeTotalDuration - activeFlightDuration;

        float firstDelay = Mathf.Clamp(
            initialDelay, 0f, lastDelay
        );

        for (int i = 0; i < strips.Length; i++)
        {
            Strip strip = strips[i];

            float side = i % 2 == 0 ? -1f : 1f;

            float lane = side * Random.Range(
                sideDistance * 0.8f,
                sideDistance * 1.5f
            );

            Vector3 target =
                paintingStrips.TransformPoint(
                    strip.finalPosition
                );

            strip.control1 =
                cameraPosition
                - forward * 0.5f
                + right * lane
                + Vector3.up * Random.Range(
                    -verticalSpread, verticalSpread
                );

            strip.control2 =
                Vector3.Lerp(cameraPosition, target, 0.65f)
                + right * lane
                + Vector3.up * Random.Range(
                    -verticalSpread, verticalSpread
                );

            strip.spin = new Vector3(
                Random.Range(-rotationAmount, rotationAmount),
                Random.Range(-rotationAmount, rotationAmount),
                Random.Range(-45f, 45f)
            );

            float progress = strips.Length > 1
                ? (float)i / (strips.Length - 1)
                : 1f;

            strip.delay = Mathf.Lerp(
                firstDelay, lastDelay, progress
            );

            strip.arrived = false;
            strip.transform.position = spawnPosition;
        }

        elapsed = 0f;
        isPlaying = true;

        onAnimationStarted?.Invoke();
    }

    private void LateUpdate()
    {
        if (!isPlaying)
            return;

        elapsed += Time.unscaledDeltaTime;

        // Keep the glow fixed even if image tracking
        // adjusts the painting's position.
        if (spawnGlow != null)
            spawnGlow.transform.position = spawnPosition;

        foreach (Strip strip in strips)
        {
            if (strip.arrived)
                continue;

            float localTime = elapsed - strip.delay;

            if (localTime < 0f)
                continue;

            float t = Mathf.Clamp01(
                localTime / activeFlightDuration
            );

            float movement =
                1f - (1f - t) * (1f - t);

            // Use the painting's CURRENT tracked position.
            Vector3 target =
                paintingStrips.TransformPoint(
                    strip.finalPosition
                );

            strip.transform.position = Bezier(
                spawnPosition,
                strip.control1,
                strip.control2,
                target,
                movement
            );

            float rotationWeight =
                1f - Mathf.SmoothStep(0f, 1f, t);

            strip.transform.localRotation =
                strip.finalRotation *
                Quaternion.Euler(
                    strip.spin * rotationWeight
                );

            float stretch =
                1f + Mathf.Sin(t * Mathf.PI)
                * stretchAmount;

            float grow = Mathf.SmoothStep(
                0.15f,
                1f,
                Mathf.Clamp01(t * 5f)
            );

            strip.transform.localScale = new Vector3(
                strip.finalScale.x * stretch * grow,
                strip.finalScale.y * grow,
                strip.finalScale.z * grow
            );

            if (!strip.transform.gameObject.activeSelf)
                strip.transform.gameObject.SetActive(true);

            if (t >= 1f)
            {
                RestoreStrip(strip);
                strip.arrived = true;
            }
        }

        if (elapsed >= activeTotalDuration)
            FinishAnimation();
    }

    private void FinishAnimation()
    {
        isPlaying = false;
        hasCompleted = true;
        envDimmer = GameObject.FindGameObjectWithTag("EnvDim").GetComponent<ARBackgroundDimmer>();

        foreach (Strip strip in strips)
        {
            RestoreStrip(strip);
            strip.transform.gameObject.SetActive(true);
        }

        // Start fading instead of immediately
        // hiding the virtual objects.
        fadeCoroutine = StartCoroutine(FadeOut());
    }

    [ContextMenu("Reset Animation")]
    public void ResetAnimation()
    {
        if (!Application.isPlaying)
            return;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        SetVisualAlpha(1f);

        isPlaying = false;
        hasCompleted = false;
        inputReady = false;
        elapsed = 0f;

        if (strips != null)
        {
            foreach (Strip strip in strips)
            {
                RestoreStrip(strip);
                strip.arrived = false;

                strip.transform.gameObject.SetActive(false);
            }
        }

        if (whiteOverlay != null)
            whiteOverlay.SetActive(true);

        if (tapPrompt != null)
            tapPrompt.SetActive(true);

        if (spawnGlow != null)
            spawnGlow.SetActive(false);
    }

    public void StopAnimation()
    {
        ResetAnimation();
    }

        private IEnumerator FadeOut()
    {
        float timer = 0f;

        while (timer < fadeDuration)
        {
            timer += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(timer / fadeDuration);

            float alpha = 1f - Mathf.SmoothStep(0f, 1f, t);

            SetVisualAlpha(alpha);

            yield return null;
        }

        SetVisualAlpha(0f);

        // Disable all virtual objects after fading.
        foreach (Strip strip in strips)
        {
            strip.transform.gameObject.SetActive(false);
        }

        if (whiteOverlay != null)
            whiteOverlay.SetActive(false);

        if (spawnGlow != null)
            spawnGlow.SetActive(false);

        fadeCoroutine = null;

        onAnimationFinished?.Invoke();

        //Fade out the environment
        envDimmer.Restore();
    }

    private void SetVisualAlpha(float alpha)
    {
        if (fadeRenderers == null)
            return;

        foreach (Renderer rend in fadeRenderers)
        {
            Material mat = rend.sharedMaterial;

            if (mat == null)
                continue;

            string property;

            if (mat.HasProperty("_BaseColor"))
                property = "_BaseColor";
            else if (mat.HasProperty("_Color"))
                property = "_Color";
            else
                continue;

            Color color = mat.GetColor(property);

            color.a *= alpha;

            rend.GetPropertyBlock(fadeBlock);

            fadeBlock.SetColor(property, color);

            rend.SetPropertyBlock(fadeBlock);
        }
    }

    private void RestoreStrip(Strip strip)
    {
        strip.transform.localPosition =
            strip.finalPosition;

        strip.transform.localRotation =
            strip.finalRotation;

        strip.transform.localScale =
            strip.finalScale;
    }

    private void ShuffleStrips()
    {
        for (int i = strips.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            Strip temp = strips[i];
            strips[i] = strips[j];
            strips[j] = temp;
        }
    }

    private Vector3 Bezier(
        Vector3 a,
        Vector3 b,
        Vector3 c,
        Vector3 d,
        float t)
    {
        float u = 1f - t;

        return u * u * u * a
             + 3f * u * u * t * b
             + 3f * u * t * t * c
             + t * t * t * d;
    }
}
