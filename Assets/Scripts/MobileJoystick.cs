using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityStandardAssets.Characters.FirstPerson;

/// <summary>
/// Touch joystick. Attach this component to an ACTIVE touch-zone object,
/// not to the joystick background that gets hidden on release.
/// </summary>
public class MobileJoystick : MonoBehaviour,
    IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [Header("References")]
    [SerializeField] private RectTransform joystickBackground;
    [SerializeField] private RectTransform joystickHandle;
    [SerializeField] private FirstPersonController player;

    [Header("Joystick Settings")]
    [SerializeField, Min(1f)] private float handleRange = 60f;
    [SerializeField, Range(0f, 1f)] private float sprintThreshold = 0.85f;
    [SerializeField] private bool hideJoystickWhenReleased = true;

    private Canvas canvas;
    private Camera uiCamera;
    private bool isDragging;
    private int activeFingerId = int.MinValue;

    private void Awake()
    {
        canvas = GetComponentInParent<Canvas>();

        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            uiCamera = canvas.worldCamera;

        //if (player != null)
        //player.SetMobileControls(true);

        ResetJoystickVisuals();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (isDragging || joystickBackground == null ||
            joystickHandle == null || player == null || canvas == null)
            return;

        isDragging = true;
        activeFingerId = eventData.pointerId;
        //player.SetMobileControls(true);

        // Place the floating joystick base under the finger.
        RectTransform parentRect = joystickBackground.parent as RectTransform;
        if (parentRect != null &&
            RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect, eventData.position, uiCamera, out Vector2 parentLocal))
        {
            joystickBackground.anchoredPosition = parentLocal;
        }

        joystickBackground.gameObject.SetActive(true);
        joystickHandle.anchoredPosition = Vector2.zero;
        UpdateJoystick(eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activeFingerId)
            return;

        UpdateJoystick(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!isDragging || eventData.pointerId != activeFingerId)
            return;

        ReleaseJoystick();
    }

    private void UpdateJoystick(PointerEventData eventData)
    {
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            joystickBackground, eventData.position, uiCamera, out Vector2 localPoint))
            return;

        Rect rect = joystickBackground.rect;
        float radiusX = Mathf.Max(1f, rect.width * 0.5f);
        float radiusY = Mathf.Max(1f, rect.height * 0.5f);

        Vector2 normalized = new Vector2(localPoint.x / radiusX, localPoint.y / radiusY);
        normalized = Vector2.ClampMagnitude(normalized, 1f);

        joystickHandle.anchoredPosition = new Vector2(
            normalized.x * handleRange,
            normalized.y * handleRange
        );

        player.SetMobileMoveInput(normalized);

        bool sprinting = normalized.y >= sprintThreshold;
        player.SetMobileSprintAmount(normalized.y, sprinting);
    }

    private void ReleaseJoystick()
    {
        isDragging = false;
        activeFingerId = int.MinValue;

        if (joystickHandle != null)
            joystickHandle.anchoredPosition = Vector2.zero;

        if (hideJoystickWhenReleased && joystickBackground != null)
            joystickBackground.gameObject.SetActive(false);

        if (player != null)
        {
            player.SetMobileMoveInput(Vector2.zero);
            player.SetMobileSprintAmount(0f, false);
        }
    }

    private void ResetJoystickVisuals()
    {
        if (joystickHandle != null)
            joystickHandle.anchoredPosition = Vector2.zero;

        if (joystickBackground != null && hideJoystickWhenReleased)
            joystickBackground.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        ReleaseJoystick();
        ResetJoystickVisuals();
    }
}
