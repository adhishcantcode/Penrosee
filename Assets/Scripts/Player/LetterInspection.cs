using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityStandardAssets.Characters.FirstPerson;

[RequireComponent(typeof(Camera)), DisallowMultipleComponent]
public sealed class LetterInspection : MonoBehaviour
{
    [SerializeField] private Collider table;
    [SerializeField] private FirstPersonController player;
    [SerializeField] private GameObject recording, crosshair;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField, Min(0.1f)] private float distance = 5.5f;
    [SerializeField] private AudioClip pickup, putDown;
    [SerializeField, TextArea(8, 24)] private string message;

    private Camera view;
    private RectTransform page, copy;
    private Texture2D paper;
    private Canvas overlay;
    private TextMeshProUGUI prompt;
    private AudioSource audioSource;
    private bool inspecting, closing, tapped, mobile, hadRecording, hadCrosshair;
    private float progress;

    private void Start()
    {
        view = GetComponent<Camera>();
        page = CreatePage();
        copy = Instantiate(page);
        copy.name = "Letter in hand";
        copy.gameObject.SetActive(false);
        CreatePrompt();
        if (pickup || putDown)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.playOnAwake = false;
        }
    }

    private RectTransform CreatePage()
    {
        var canvas = new GameObject("Letter on table", typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = view;
        var rect = (RectTransform)canvas.transform;
        rect.SetParent(table.transform, false);
        // Table mesh coordinates, between the teapot and the front rim.
        rect.localPosition = new Vector3(-0.337f, 0.934f, 0.17f);
        rect.localRotation = Quaternion.Euler(90f, 117f, 0f);
        rect.localScale = Vector3.one * 0.00019f;
        rect.sizeDelta = new Vector2(900f, 1170f);
        paper = MakePaper();
        var sheet = canvas.gameObject.AddComponent<RawImage>();
        sheet.texture = paper;
        sheet.raycastTarget = false;

        var ink = new GameObject("Ink", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        ink.rectTransform.SetParent(rect, false);
        ink.rectTransform.sizeDelta = new Vector2(778f, 1030f);
        ink.font = font;
        ink.color = new Color32(51, 35, 24, 255);
        ink.alignment = TextAlignmentOptions.MidlineLeft;
        ink.enableAutoSizing = true;
        ink.fontSizeMin = 16f;
        ink.fontSizeMax = 39f;
        ink.raycastTarget = false;
        ink.text = message;
        return rect;
    }

    private static Texture2D MakePaper()
    {
        // Stained margins, softened horizontal folds and fine fibre grain.
        const int w = 384, h = 500;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[w * h];
        var random = new System.Random(47);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
            float stain = Mathf.PerlinNoise(x * 0.037f, y * 0.037f);
            float crease = Mathf.Abs(y % (h / 3) - 1f);
            float tone = 1f - 0.14f * stain + random.Next(-5, 6) * 0.009f
                - 0.32f * Mathf.Exp(-edge / (4f + stain * 14f))
                - 0.09f * Mathf.Exp(-crease / 2f);
            pixels[y * w + x] = new Color(tone, tone * 0.89f, tone * 0.68f, 1f);
        }
        texture.SetPixels32(pixels);
        texture.Apply(true, true);
        return texture;
    }

    private void CreatePrompt()
    {
        overlay = new GameObject("Letter interaction", typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster)).GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.sortingOrder = 100;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        prompt = new GameObject("Inspect", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        prompt.rectTransform.SetParent(overlay.transform, false);
        prompt.rectTransform.sizeDelta = new Vector2(300f, 100f);
        prompt.font = font;
        prompt.fontSize = 30f;
        prompt.alignment = TextAlignmentOptions.Center;
        prompt.color = new Color32(246, 236, 214, 245);
        prompt.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1f, -2f);
        var button = prompt.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => tapped = true);
        prompt.gameObject.SetActive(false);
    }

    private bool AimedAtPage()
    {
        // Use the existing solid tabletop. No new physics contacts or triggers.
        var ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f));
        if (!Physics.Raycast(ray, out var hit, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) || hit.collider != table) return false;
        return page.rect.Contains(page.InverseTransformPoint(hit.point));
    }

    private void LateUpdate()
    {
        bool interact = Input.GetKeyDown(KeyCode.E) || tapped;
        tapped = false;
        if (!inspecting)
        {
            bool aimed = player.InputActive && AimedAtPage();
            prompt.gameObject.SetActive(aimed);
            if (!aimed) return;
            mobile = player.MobileInputActive;
            prompt.text = mobile ? "Tap to inspect" : "[E] Inspect";
            prompt.raycastTarget = mobile;
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.5f, 0.42f);
            if (!interact) return;

            inspecting = true;
            hadRecording = recording.activeSelf;
            hadCrosshair = crosshair.activeSelf;
            recording.SetActive(false);
            crosshair.SetActive(false);
            player.enabled = false;
            copy.gameObject.SetActive(true);
            prompt.gameObject.SetActive(mobile);
            prompt.text = "Tap to close";
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.5f, 0.055f);
            if (pickup) audioSource.PlayOneShot(pickup);
        }
        else if (!closing && (interact || Input.GetKeyDown(KeyCode.Escape)))
        {
            closing = true;
            prompt.gameObject.SetActive(false);
            if (putDown) audioSource.PlayOneShot(putDown);
        }

        progress = Mathf.MoveTowards(progress, closing ? 0f : 1f, Time.unscaledDeltaTime / 0.42f);
        PoseCopy(Mathf.SmoothStep(0f, 1f, progress));
        if (closing && progress <= 0f) Restore();
    }

    private void PoseCopy(float t)
    {
        float depth = view.nearClipPlane + 0.12f;
        float height = 2f * depth * Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * 0.5f);
        float scale = height * Mathf.Min((mobile ? 0.77f : 0.92f) / page.rect.height,
            view.aspect * 0.93f / page.rect.width);
        Vector3 target = transform.position + transform.forward * depth;
        copy.SetPositionAndRotation(Vector3.Lerp(page.position, target, t)
            + Vector3.up * (0.9f * t * (1f - t)), Quaternion.Slerp(page.rotation, transform.rotation, t));
        copy.localScale = Vector3.one * Mathf.Lerp(page.lossyScale.x, scale, t);
    }

    private void Restore()
    {
        inspecting = closing = false;
        progress = 0f;
        if (copy) copy.gameObject.SetActive(false);
        if (recording) recording.SetActive(hadRecording);
        if (crosshair) crosshair.SetActive(hadCrosshair);
        if (player) player.enabled = true;
    }

    private void OnDisable()
    {
        if (prompt) prompt.gameObject.SetActive(false);
        if (inspecting) Restore();
    }

    private void OnDestroy()
    {
        if (overlay) Destroy(overlay.gameObject);
        if (page) Destroy(page.gameObject);
        if (copy) Destroy(copy.gameObject);
        if (paper) Destroy(paper);
        if (audioSource) Destroy(audioSource);
    }
}
