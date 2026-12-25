using UnityEngine;
using UnityEngine.UI;
using UnityStandardAssets.Characters.FirstPerson;

[DisallowMultipleComponent, RequireComponent(typeof(Camera), typeof(AudioListener))]
public sealed class WakeUpIntro : MonoBehaviour
{
    [Header("Timing (seconds)")]
    [SerializeField, Min(0f)] private float darkness = 2f;
    [SerializeField, Min(0.1f)] private float partialOpen = 1.2f;
    [SerializeField, Min(0.1f)] private float close = 0.55f;
    [SerializeField, Min(0.1f)] private float reopen = 1.65f;
    [SerializeField, Min(0.1f)] private float blink = 0.32f;
    [SerializeField, Min(0.1f)] private float fullyOpen = 1.5f;
    [SerializeField] private bool allowSkip = true;
    [SerializeField] private KeyCode skipKey = KeyCode.Space;

    [Header("Optional intro audio")]
    [SerializeField] private AudioClip breathing;
    [SerializeField] private AudioClip ambient;
    [SerializeField] private AudioClip heartbeat;
    [SerializeField] private Shader blurShader;

    private FirstPersonController player;
    private Quaternion restingRotation;
    private Canvas overlay;
    private RectTransform upper, lower;
    private Texture2D lidTexture;
    private Material blur;
    private AudioLowPassFilter lowPass;
    private readonly AudioSource[] sounds = new AudioSource[3];
    private float elapsed, skipProgress, blurRadius;
    private bool skipping;

    // Start runs once for this camera instance, even if the rig is reactivated.
    private void Start()
    {
        player = GetComponentInParent<FirstPersonController>();
        if (player && !player.enabled) player = null;
        if (player) player.enabled = false;
        restingRotation = transform.localRotation;

        overlay = new GameObject("Wake Up", typeof(Canvas), typeof(GraphicRaycaster)).GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = short.MaxValue;
        lidTexture = CreateLidTexture();
        upper = CreateLid("Upper lid", false);
        lower = CreateLid("Lower lid", true);
        SetOpening(0f);

        if (blurShader && blurShader.isSupported) blur = new Material(blurShader);
        lowPass = gameObject.AddComponent<AudioLowPassFilter>();
        lowPass.cutoffFrequency = 500f;
        sounds[0] = PlayLoop(breathing);
        sounds[1] = PlayLoop(ambient);
        sounds[2] = PlayLoop(heartbeat);
    }

    private static Texture2D CreateLidTexture()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int x = 0; x < size; x++)
        {
            float side = 2f * x / (size - 1) - 1f;
            float edge = 0.13f * (1f - side * side);
            for (int y = 0; y < size; y++)
            {
                float alpha = Mathf.SmoothStep(0f, 1f, (y / (size - 1f) - edge) / 0.09f);
                texture.SetPixel(x, y, new Color(0f, 0f, 0f, alpha));
            }
        }
        texture.Apply(false, true);
        return texture;
    }

    private RectTransform CreateLid(string label, bool flip)
    {
        var image = new GameObject(label, typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(overlay.transform, false);
        image.texture = lidTexture;
        if (flip) image.uvRect = new Rect(0f, 1f, 1f, -1f);
        image.rectTransform.sizeDelta = Vector2.zero;
        image.rectTransform.anchoredPosition = Vector2.zero;
        return image.rectTransform;
    }

    private void SetOpening(float amount)
    {
        float gap = Mathf.Lerp(-0.24f, 0.51f, amount);
        upper.anchorMin = new Vector2(0f, 0.5f + gap);
        upper.anchorMax = new Vector2(1f, 1.5f + gap);
        lower.anchorMin = new Vector2(0f, -0.5f - gap);
        lower.anchorMax = new Vector2(1f, 0.5f - gap);
    }

    private AudioSource PlayLoop(AudioClip clip)
    {
        if (!clip) return null;
        var source = overlay.gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.volume = 0f;
        source.Play();
        return source;
    }

    private float Opening(float t)
    {
        if (t < partialOpen) return Mathf.SmoothStep(0f, 0.37f, t / partialOpen);
        t -= partialOpen;
        if (t < close) return Mathf.SmoothStep(0.37f, 0f, t / close);
        t -= close;
        if (t < reopen) return Mathf.SmoothStep(0f, 0.78f, t / reopen);
        t -= reopen;
        if (t < blink) return Mathf.SmoothStep(0.78f, 0f, 1f - Mathf.Abs(2f * t / blink - 1f));
        return Mathf.SmoothStep(0.78f, 1f, (t - blink) / fullyOpen);
    }

    private void LateUpdate()
    {
        if (!overlay) return;
        if (allowSkip && (Input.GetKeyDown(skipKey) ||
            (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)))
            skipping = true;

        if (skipping) skipProgress = Mathf.MoveTowards(skipProgress, 1f, Time.deltaTime / 0.25f);
        else elapsed += Time.deltaTime;

        float t = Mathf.Max(0f, elapsed - darkness);
        float duration = partialOpen + close + reopen + blink + fullyOpen;
        float skip = Mathf.SmoothStep(0f, 1f, skipProgress);
        float clarity = Mathf.Lerp(Mathf.SmoothStep(0f, 1f, t / duration), 1f, skip);
        SetOpening(Mathf.Lerp(Opening(t), 1f, skip));
        transform.localRotation = restingRotation * Quaternion.Euler(new Vector3(
            3f + Mathf.Sin(elapsed * 1.8f), 0.6f * Mathf.Sin(elapsed),
            1.2f * Mathf.Cos(elapsed * 1.4f)) * (1f - clarity));

        blurRadius = 0.006f * (1f - clarity);
        lowPass.cutoffFrequency = 500f * Mathf.Pow(44f, clarity);
        float volume = 0.35f * Mathf.SmoothStep(0f, 1f, elapsed) * (1f - clarity);
        foreach (var sound in sounds)
            if (sound) sound.volume = volume;

        if (t >= duration || skipProgress >= 1f) enabled = false;
    }

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (!blur || blurRadius <= 0f)
        {
            Graphics.Blit(source, destination);
            return;
        }
        var temp = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
        blur.SetVector("_Axis", new Vector4(blurRadius * source.height / source.width, 0f, 0f, 0f));
        Graphics.Blit(source, temp, blur);
        blur.SetVector("_Axis", new Vector4(0f, blurRadius, 0f, 0f));
        Graphics.Blit(temp, destination, blur);
        RenderTexture.ReleaseTemporary(temp);
    }

    private void OnDisable()
    {
        if (!overlay) return;
        transform.localRotation = restingRotation;
        if (player) player.enabled = true;
        Destroy(overlay.gameObject);
        Destroy(lidTexture);
        Destroy(lowPass);
        Destroy(blur);
    }
}
