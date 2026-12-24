using UnityStandardAssets.Characters.FirstPerson;
using UnityEngine;

/// <summary>
/// Adds grounded, physical motion to a first-person hand/flashlight rig.
/// Attach this to the parent transform containing the hand and flashlight.
/// </summary>
public class WeaponMotion : MonoBehaviour
{
    private FirstPersonController controls;

    [Header("References")]
    public Transform player;
    public Camera playerCamera;

    [Header("Weapon Weight & Inertia")]
    [Min(0.01f)] public float positionSmoothness = 11f;
    [Min(0.01f)] public float rotationSmoothness = 9f;
    [Range(0f, 3f)] public float swayAmount = 1.15f;
    [Range(0f, 8f)] public float maxSwayAngle = 2.8f;
    [Min(0f)] public float inertiaAmount = 0.018f;
    [Min(0f)] public float strafeTilt = 1.4f;
    [Range(0f, 1f)] public float lookSwayInfluence = 0.7f;

    [Header("Mobile Look")]
    public float mobileLookSensitivity = 0.08f;
    public float mobileLookSmoothing = 12f;

    [Header("Walking")]
    public float walkBobFrequency = 1.75f;
    public float walkBobAmount = 0.012f;
    public float walkSideAmount = 0.009f;
    public float walkForwardAmount = 0.006f;

    [Header("Sprinting")]
    public float sprintBobFrequency = 2.25f;
    public float sprintBobAmount = 0.026f;
    public float sprintSideAmount = 0.014f;
    public float sprintDrop = 0.035f;
    public float sprintTilt = 3.2f;
    public float sprintBlendSpeed = 4f;

    [Header("Idle Breathing")]
    [Tooltip("Vertical movement caused by breathing. Keep this subtle for horror games.")]
    public float breathingAmount = 0.009f;
    [Tooltip("Breaths per second. 0.22 is a slow, relaxed breathing rhythm.")]
    public float breathingFrequency = 0.22f;
    public float breathingForwardAmount = 0.003f;
    public float breathingRotationAmount = 0.35f;
    public float idleSwayAmount = 0.0015f;
    public float idleBlendSpeed = 2.2f;

    [Header("Movement Transitions")]
    public float accelerationDip = 0.012f;
    public float stopDip = 0.018f;
    public float transitionSpeed = 7f;

    [Header("Landing")]
    public float landingDip = 0.035f;
    public float landingRecovery = 7f;

    [Header("Recoil")]
    public float recoilRecovery = 12f;

    [Header("Optional")]
    [Tooltip("Set false if another script already controls sprint state on mobile.")]
    public bool readDesktopSprintInput = true;
    public bool useUnscaledTime = false;

    private CharacterController controller;

    private Vector3 initialPosition;
    private Quaternion initialRotation;

    private Vector3 currentRecoil;
    private Vector3 targetRecoil;
    private Vector3 positionVelocity;

    private Vector2 mobileLookInput;
    private Vector2 smoothedMobileLook;

    private float bobTimer;
    private float breathingTimer;
    private float idleTimer;
    private float movementWeight;
    private float sprintWeight;
    private float landingOffset;
    private float previousSpeed;
    private float previousForwardInput;
    private float accelerationOffset;
    private float manualSprintUntil;
    private bool wasGrounded;
    private bool sprintRequested;

    private void Awake()
    {
        if (player != null) controls = player.GetComponent<FirstPersonController>();
        initialPosition = transform.localPosition;
        initialRotation = transform.localRotation;

        if (player != null)
            controller = player.GetComponent<CharacterController>();

        if (playerCamera == null)
            playerCamera = Camera.main;

        if (controller == null && player != null)
            Debug.LogWarning("WeaponMotion: No CharacterController found on Player.", this);

        if (playerCamera == null)
            Debug.LogWarning("WeaponMotion: Assign Player Camera in the Inspector.", this);

        wasGrounded = controller == null || controller.isGrounded;
    }

    /// <summary>Call this from the mobile look area with the touch delta.</summary>
    public void AddMobileLookInput(Vector2 delta)
    {
        if (controls != null && controls.MobileInputActive) mobileLookInput += delta;
    }

    /// <summary>Optional: call this from a mobile sprint button.</summary>
    public void SetSprinting(bool sprinting)
    {
        sprintRequested = sprinting;
        manualSprintUntil = Time.unscaledTime + 0.25f;
    }

    private void LateUpdate()
    {
        if (controls != null && !controls.InputActive)
        {
            mobileLookInput = smoothedMobileLook = Vector2.zero;
            sprintRequested = false;
            return;
        }
        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (dt <= 0f || playerCamera == null)
            return;

        Vector2 lookDelta = ReadLookDelta(dt);

        Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
        float horizontalSpeed = new Vector2(velocity.x, velocity.z).magnitude;
        bool grounded = controller == null || controller.isGrounded;
        bool moving = grounded && horizontalSpeed > 0.12f;

        bool sprinting = controls != null && controls.MobileInputActive
            ? Time.unscaledTime < manualSprintUntil && sprintRequested
            : readDesktopSprintInput && Input.GetKey(KeyCode.LeftShift);
        sprinting &= moving;

        float speedFactor = Mathf.Clamp01(horizontalSpeed / 4f);
        float movementTarget = moving ? 1f : 0f;
        float sprintTarget = sprinting ? 1f : 0f;

        movementWeight = Mathf.MoveTowards(
            movementWeight, movementTarget, idleBlendSpeed * dt);

        sprintWeight = Mathf.MoveTowards(
            sprintWeight, sprintTarget, sprintBlendSpeed * dt);

        // Mouse/touch look creates a small lagging response, not an exaggerated weapon swing.
        Vector3 swayRotation = new Vector3(
            -lookDelta.y * swayAmount * lookSwayInfluence,
            lookDelta.x * swayAmount * lookSwayInfluence,
            -lookDelta.x * swayAmount * 0.45f * lookSwayInfluence
        );

        swayRotation = Vector3.ClampMagnitude(swayRotation, maxSwayAngle);

        Vector3 inertiaPosition = new Vector3(
            -lookDelta.x * inertiaAmount,
            -lookDelta.y * inertiaAmount,
            0f
        );

        // Walking and running have different rhythm and weight.
        float frequency = Mathf.Lerp(walkBobFrequency, sprintBobFrequency, sprintWeight);
        float bobAmount = Mathf.Lerp(walkBobAmount, sprintBobAmount, sprintWeight);
        float sideAmount = Mathf.Lerp(walkSideAmount, sprintSideAmount, sprintWeight);

        if (moving)
            bobTimer += dt * frequency * Mathf.Lerp(0.55f, 1.35f, speedFactor);

        float phase = bobTimer * Mathf.PI * 2f;
        Vector3 bob = Vector3.zero;

        if (moving)
        {
            bob.x = Mathf.Sin(phase * 0.5f) * sideAmount;
            bob.y = -Mathf.Abs(Mathf.Sin(phase)) * bobAmount;
            bob.z = Mathf.Cos(phase) * walkForwardAmount * (1f - sprintWeight);
        }

        // Slow idle breathing. The breathing blends out as the player starts moving.
        float idleWeight = 1f - movementWeight;
        idleWeight *= grounded ? 1f : 0.25f;
        breathingTimer += dt * Mathf.Max(0.01f, breathingFrequency) * Mathf.PI * 2f;

        float breathWave = Mathf.Sin(breathingTimer);
        float breathSecondary = Mathf.Sin(breathingTimer * 0.5f + 0.4f);

        Vector3 breathing = new Vector3(
            breathSecondary * breathingAmount * 0.25f,
            breathWave * breathingAmount,
            breathSecondary * breathingForwardAmount
        ) * idleWeight;

        Vector3 breathingRotation = new Vector3(
            -breathWave * breathingRotationAmount * idleWeight,
            0f,
            breathSecondary * breathingRotationAmount * 0.35f * idleWeight
        );

        // Very slight organic hand drift while standing still.
        idleTimer += dt;
        Vector3 idleSway = new Vector3(
            Mathf.Sin(idleTimer * 0.63f) * idleSwayAmount,
            Mathf.Sin(idleTimer * 0.91f + 1.2f) * idleSwayAmount,
            Mathf.Sin(idleTimer * 0.47f) * idleSwayAmount * 0.5f
        ) * idleWeight;

        Vector3 sprintPosition = new Vector3(
            0f, -sprintDrop * sprintWeight, 0f);

        Vector3 sprintRotation = new Vector3(
            sprintTilt * sprintWeight,
            0f,
            -sprintTilt * sprintWeight
        );

        float localStrafe = player != null
            ? player.InverseTransformDirection(velocity).x
            : 0f;

        Vector3 movementRotation = new Vector3(
            0f,
            0f,
            -localStrafe * strafeTilt
        );

        // Small dip when accelerating or stopping.
        float acceleration = (horizontalSpeed - previousSpeed) / Mathf.Max(dt, 0.001f);
        float forwardInput = moving ? 1f : 0f;
        float inputChange = forwardInput - previousForwardInput;

        accelerationOffset = Mathf.Lerp(
            accelerationOffset,
            Mathf.Clamp(-acceleration * accelerationDip, -0.018f, 0.018f)
                - (inputChange < -0.5f ? stopDip : 0f),
            1f - Mathf.Exp(-transitionSpeed * dt)
        );

        previousSpeed = horizontalSpeed;
        previousForwardInput = forwardInput;

        // Detect landing and smoothly recover from the impact.
        if (controller != null)
        {
            if (!wasGrounded && grounded)
                landingOffset = -landingDip;

            wasGrounded = grounded;
        }

        landingOffset = Mathf.MoveTowards(
            landingOffset, 0f, landingRecovery * dt);

        // Recoil is additive and recovers smoothly.
        currentRecoil = Vector3.Lerp(
            currentRecoil,
            targetRecoil,
            1f - Mathf.Exp(-recoilRecovery * dt)
        );

        targetRecoil = Vector3.Lerp(
            targetRecoil,
            Vector3.zero,
            1f - Mathf.Exp(-recoilRecovery * dt)
        );

        Vector3 targetPosition =
            initialPosition +
            bob +
            breathing +
            idleSway +
            inertiaPosition +
            sprintPosition +
            new Vector3(0f, accelerationOffset + landingOffset, 0f);

        Vector3 targetEuler =
            swayRotation +
            sprintRotation +
            movementRotation +
            breathingRotation +
            currentRecoil;

        Quaternion targetRotation =
            initialRotation * Quaternion.Euler(targetEuler);

        float positionTime = 1f / Mathf.Max(positionSmoothness, 0.01f);
        transform.localPosition = Vector3.SmoothDamp(
            transform.localPosition,
            targetPosition,
            ref positionVelocity,
            positionTime,
            Mathf.Infinity,
            dt
        );

        float rotationBlend = 1f - Mathf.Exp(-rotationSmoothness * dt);
        transform.localRotation = Quaternion.Slerp(
            transform.localRotation,
            targetRotation,
            rotationBlend
        );
    }

    private Vector2 ReadLookDelta(float dt)
    {
        if (controls == null || !controls.MobileInputActive)
        {
            mobileLookInput = smoothedMobileLook = Vector2.zero;
            return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        }

        Vector2 rawLook = mobileLookInput * mobileLookSensitivity;
        mobileLookInput = Vector2.zero;
        float blend = 1f - Mathf.Exp(-mobileLookSmoothing * dt);
        smoothedMobileLook = Vector2.Lerp(smoothedMobileLook, rawLook, blend);
        return smoothedMobileLook;
    }

    /// <summary>Call when firing or when another action should move the hand.</summary>
    public void AddRecoil(float kickX, float kickY)
    {
        targetRecoil += new Vector3(
            -kickX,
            Random.Range(-kickY, kickY),
            Random.Range(-kickX, kickX) * 0.12f
        );
    }

    public void ResetWeaponPosition()
    {
        currentRecoil = Vector3.zero;
        targetRecoil = Vector3.zero;
        positionVelocity = Vector3.zero;

        mobileLookInput = Vector2.zero;
        smoothedMobileLook = Vector2.zero;

        landingOffset = 0f;
        accelerationOffset = 0f;
        movementWeight = 0f;
        sprintWeight = 0f;
        bobTimer = 0f;

        transform.localPosition = initialPosition;
        transform.localRotation = initialRotation;
    }
}
