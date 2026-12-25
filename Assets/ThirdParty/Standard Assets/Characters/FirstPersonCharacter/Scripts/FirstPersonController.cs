using UnityEngine;
using UnityEngine.Serialization;
using System.Collections.Generic;

namespace UnityStandardAssets.Characters.FirstPerson
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(AudioSource))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float m_WalkSpeed = 3.2f;
        [SerializeField] private float m_RunSpeed = 6.2f;
        [SerializeField] private float m_Acceleration = 16f;
        [SerializeField] private float m_Deceleration = 32f;
        [SerializeField, Range(0f, 1f)] private float m_AirControl = 0.35f;
        [SerializeField] private float m_JumpSpeed = 5.5f;
        [SerializeField] private float m_Gravity = 20f;
        [SerializeField] private float m_GroundStickForce = 5f;
        [SerializeField] private float m_SlopeLimit = 45f;

        [Header("Mouse Look")]
        [SerializeField] private MouseLook m_MouseLook = new MouseLook();
        [SerializeField] private float m_MinLookAngle = -85f;
        [SerializeField] private float m_MaxLookAngle = 85f;

        [Header("Camera - Head Bob")]
        [SerializeField] private bool m_EnableHeadBob = true;
        [SerializeField, Min(0f)] private float m_BobStrength = 1f;
        [SerializeField, Min(0f)] private float m_BobSideways = 0.04f;
        [SerializeField, Min(0f)] private float m_BobVertical = 0.04f;
        [Tooltip("Ground distance per footfall at full walking speed.")]
        [SerializeField, Min(0.1f)] private float m_WalkStepInterval = 2.3f;
        [SerializeField, Min(0.1f)] private float m_RunStepInterval = 2.3f;
        [SerializeField, Min(0.01f)] private float m_CameraSmoothTime = 0.045f;

        [Header("Camera - Idle Breathing")]
        [SerializeField] private bool m_EnableIdleBreathing = true;
        [SerializeField] private float m_BreathingSpeed = 0.42f;
        [SerializeField] private float m_BreathingAmount = 0.002f;
        [SerializeField] private float m_BreathingForwardAmount = 0.001f;
        [SerializeField] private float m_BreathingBlendSpeed = 2.5f;

        [Header("Camera - Landing")]
        [SerializeField] private float m_LandingCameraDip = 0.055f;
        [SerializeField] private float m_LandingRecoverySpeed = 8f;

        [Header("Sprint FOV")]
        [SerializeField] private bool m_EnableSprintFOV = true;
        [SerializeField] private float m_NormalFOV = 75f;
        [SerializeField] private float m_SprintFOV = 80f;
        [SerializeField] private float m_FOVSmoothSpeed = 7f;

        [Header("Audio")]
        [SerializeField] private AudioClip[] m_FootstepSounds;
        [SerializeField] private AudioClip m_JumpSound;
        [SerializeField] private AudioClip m_LandSound;
        [SerializeField, Range(0f, 1f)] private float m_FootstepVolume = 0.8f;

        [Header("Breathing audio")]
        [Tooltip("Alternating inhale and exhale clips in playback order.")]
        [SerializeField] private AudioClip[] m_BreathCycles = new AudioClip[2];
        [Tooltip("Peak breathing volume. Resting gain is 25% of this.")]
        [SerializeField, Range(0f, 1f)] private float m_BreathingVolume = 0.32f;

        [Header("Mobile Controls")]
        [FormerlySerializedAs("m_UseMobileControls")]
        [SerializeField] private bool isMobile;
        [SerializeField] private GameObject pauseMenu;
        [SerializeField] private float m_MobileLookSensitivity = 0.12f;
        [SerializeField, Range(0f, 1f)] private float m_MobileSprintThreshold = 0.85f;

        private CharacterController m_Controller;
        private AudioSource m_AudioSource;
        private Camera m_Camera;
        private TurnBlur m_TurnBlur;
        private Vector3 m_RestOffset;

        private Vector2 m_Input;
        private Vector2 m_MobileMoveInput;
        private Vector2 m_MobileLookInput;

        private Vector3 m_HorizontalVelocity;
        private Vector3 m_VerticalVelocity;
        private Vector3 m_CameraBasePosition;
        private Vector3 m_CameraPositionVelocity;
        private AudioSource m_BreathSource;
        private float m_BreathPause;
        private int m_NextBreath;
        private float m_Exertion;
        private bool m_AudioPaused;
        private readonly System.Random m_BreathRandom = new System.Random();

        private float m_CameraPitch;
        // One unit per footfall. Two units return to the same foot.
        private float m_StepPhase;
        private float m_BobBlend;
        private float m_BreathTime;
        private float m_BreathBlend;
        private float m_LandingOffset;
        private float m_FOVVelocity;
        private float m_TargetFOV;

        private bool m_JumpRequested;
        private bool m_MobileJumpRequested;
        private bool m_IsSprinting;
        private static bool? sessionMobile;
        private readonly List<GameObject> mobileZones = new List<GameObject>();
        private bool focused, suspended, paused, inputActive;
        private float previousTimeScale;
        public bool InputActive => isActiveAndEnabled && focused && !suspended && !paused && Time.timeScale > 0f;
        public bool MobileInputActive => InputActive && isMobile;
        public bool DesktopInputActive => InputActive && !isMobile;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => sessionMobile = null;

        private void Awake()
        {
            isMobile = sessionMobile ?? isMobile;
            sessionMobile = isMobile;
            if (pauseMenu != null) pauseMenu.SetActive(false);
        }

        private void Start()
        {
            m_Controller = GetComponent<CharacterController>();
            m_AudioSource = GetComponent<AudioSource>();
            m_Camera = GetComponentInChildren<Camera>();

            if (m_Camera == null)
                m_Camera = Camera.main;

            if (m_Camera == null)
            {
                Debug.LogError("FirstPersonController: No camera found.");
                enabled = false;
                return;
            }

            m_TurnBlur = m_Camera.GetComponent<TurnBlur>();
            m_CameraBasePosition = m_Camera.transform.localPosition;
            m_CameraPitch = m_Camera.transform.localEulerAngles.x;
            if (m_CameraPitch > 180f)
                m_CameraPitch -= 360f;

            m_Camera.fieldOfView = m_NormalFOV;
            m_TargetFOV = m_NormalFOV;

            m_MouseLook.Init(transform, m_Camera.transform);
        }

        private void Update()
        {
            if (focused && !suspended && Input.GetKeyDown(KeyCode.Escape))
            {
                SetPaused(!paused);
                return;
            }

            // Preserve click-to-resume when the scene has no dedicated pause panel.
            if (paused && pauseMenu == null && focused && !suspended && !isMobile && Input.GetMouseButtonDown(0))
            {
                Resume();
                return;
            }

            if (sessionMobile != isMobile || inputActive != InputActive)
            {
                sessionMobile = isMobile;
                ApplyInputState();
            }
            if (!inputActive) return;
            if (!isMobile && (Cursor.lockState != CursorLockMode.Locked || Cursor.visible))
                ApplyCursorState();

            if (isMobile)
            {
                UpdateMobileLook();
                m_Input = Vector2.ClampMagnitude(m_MobileMoveInput, 1f);

                if (m_MobileJumpRequested)
                {
                    m_JumpRequested = true;
                    m_MobileJumpRequested = false;
                }
            }
            else
            {
                m_Input = new Vector2(
                    Input.GetAxisRaw("Horizontal"),
                    Input.GetAxisRaw("Vertical")
                );
                m_Input = Vector2.ClampMagnitude(m_Input, 1f);

                if (Input.GetButtonDown("Jump"))
                    m_JumpRequested = true;

                RotateView();
            }

            m_IsSprinting = isMobile
                ? m_MobileMoveInput.y >= m_MobileSprintThreshold
                : Input.GetKey(KeyCode.LeftShift) && m_Input.y > 0.1f;

            float distance = HandleMovement();
            float speed = distance / Mathf.Max(Time.deltaTime, 0.00001f);
            HandleFootsteps(distance, speed);
            HandleCamera(speed);
            HandleBreathing(speed);
            HandleFOV();
        }

        private float HandleMovement()
        {
            bool grounded = m_Controller.isGrounded;
            Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            Vector3 desiredDirection = Vector3.Cross(Vector3.up, forward) * m_Input.x + forward * m_Input.y;

            if (grounded)
            {
                RaycastHit hit;
                Vector3 origin = transform.position + Vector3.up * 0.1f;

                if (Physics.SphereCast(
                    origin,
                    Mathf.Max(0.05f, m_Controller.radius * 0.9f),
                    Vector3.down,
                    out hit,
                    m_Controller.height * 0.5f,
                    Physics.AllLayers,
                    QueryTriggerInteraction.Ignore))
                {
                    if (Vector3.Angle(hit.normal, Vector3.up) <= m_SlopeLimit)
                        desiredDirection = Vector3.ProjectOnPlane(desiredDirection, hit.normal).normalized * m_Input.magnitude;
                }
            }

            float targetSpeed = m_IsSprinting ? m_RunSpeed : m_WalkSpeed;
            Vector3 targetVelocity = desiredDirection * targetSpeed;

            float control = grounded ? 1f : m_AirControl;
            float rate = targetVelocity.sqrMagnitude < m_HorizontalVelocity.sqrMagnitude
                ? m_Deceleration : m_Acceleration;
            float dt = Time.deltaTime;
            Vector3 previous = m_HorizontalVelocity;
            float change = Mathf.Max(0.01f, rate) * control;
            m_HorizontalVelocity = Vector3.MoveTowards(previous, targetVelocity, change * dt);

            // Integrate the ramp, including frames that reach the target partway through.
            float rampTime = change > 0f ? Mathf.Min(dt, (targetVelocity - previous).magnitude / change) : 0f;
            Vector3 travel = m_HorizontalVelocity * dt + (previous - m_HorizontalVelocity) * (0.5f * rampTime);

            if (grounded)
            {
                m_VerticalVelocity.y = -m_GroundStickForce;
                if (m_JumpRequested)
                {
                    m_VerticalVelocity.y = m_JumpSpeed;
                    PlayJumpSound();
                }
            }
            else
            {
                m_VerticalVelocity.y -= m_Gravity * Time.deltaTime;
            }

            m_JumpRequested = false;

            // Only this Move contributes to gait. The loop shift happens later, in LateUpdate.
            Vector3 start = transform.position;
            m_Controller.Move(travel + m_VerticalVelocity * dt);
            if (!m_Controller.isGrounded) return 0f;
            if (!grounded && m_VerticalVelocity.y < -m_GroundStickForce - 2f)
            {
                m_LandingOffset = -m_LandingCameraDip;
                PlayLandingSound();
            }

            Vector3 delta = transform.position - start;
            delta.y = 0f;
            return delta.magnitude;
        }

        private void HandleCamera(float speed)
        {
            bool moving = speed > 0.04f;
            float weight = m_EnableHeadBob && moving ? Mathf.Sqrt(Mathf.Clamp01(speed / m_WalkSpeed)) : 0f;
            m_BobBlend = Mathf.MoveTowards(m_BobBlend, weight, Time.deltaTime * 8f);

            float phase = Mathf.PI * m_StepPhase;
            Vector3 stride = new Vector3(m_BobSideways * Mathf.Cos(phase),
                -m_BobVertical * Mathf.Cos(2f * phase), 0f) * (m_BobStrength * m_BobBlend);

            Vector3 offset = Vector3.zero;
            float breathTarget = m_EnableIdleBreathing && !moving && m_Controller.isGrounded ? 1f : 0f;
            m_BreathBlend = Mathf.MoveTowards(
                m_BreathBlend,
                breathTarget,
                m_BreathingBlendSpeed * Time.deltaTime
            );

            if (m_BreathBlend > 0f)
            {
                m_BreathTime += Time.deltaTime * m_BreathingSpeed * Mathf.PI * 2f;

                float breath = Mathf.Sin(m_BreathTime);
                float gentleSway = Mathf.Sin(m_BreathTime * 0.5f);

                offset.y += breath * m_BreathingAmount * m_BreathBlend;
                offset.z += gentleSway * m_BreathingForwardAmount * m_BreathBlend;
            }

            m_LandingOffset = Mathf.Lerp(
                m_LandingOffset, 0f, m_LandingRecoverySpeed * Time.deltaTime
            );
            offset.y += m_LandingOffset;

            // Only smooth breathing and landing recovery. Integer stride phases are foot strikes.
            m_RestOffset = Vector3.SmoothDamp(m_RestOffset, offset,
                ref m_CameraPositionVelocity, m_CameraSmoothTime);
            m_Camera.transform.localPosition = m_CameraBasePosition + m_RestOffset + stride;
        }

        private void HandleFOV()
        {
            if (!m_EnableSprintFOV)
                return;

            m_TargetFOV = m_IsSprinting && m_Input.y > 0.1f
                ? m_SprintFOV
                : m_NormalFOV;

            m_Camera.fieldOfView = Mathf.SmoothDamp(
                m_Camera.fieldOfView,
                m_TargetFOV,
                ref m_FOVVelocity,
                1f / Mathf.Max(0.01f, m_FOVSmoothSpeed)
            );
        }

        private void HandleFootsteps(float distance, float speed)
        {
            if (speed <= 0.04f) return;

            float strength = Mathf.Clamp01(speed / m_WalkSpeed);
            float length = Mathf.Lerp(0.48f * m_WalkStepInterval, m_WalkStepInterval, strength);
            if (speed > m_WalkSpeed)
                length = Mathf.Lerp(m_WalkStepInterval, m_RunStepInterval,
                    Mathf.InverseLerp(m_WalkSpeed, m_RunSpeed, speed));

            float next = m_StepPhase + distance / Mathf.Max(0.1f, length);
            if (Mathf.FloorToInt(next) != Mathf.FloorToInt(m_StepPhase))
                PlayFootstep(Mathf.Lerp(0.4f, 1f, strength));
            m_StepPhase = Mathf.Repeat(next, 2f);
        }

        private void HandleBreathing(float speed)
        {
            float effort = speed <= 0.04f ? 0f : speed <= m_WalkSpeed
                ? 0.4f * speed / m_WalkSpeed
                : Mathf.Lerp(0.4f, 1f, Mathf.InverseLerp(m_WalkSpeed, m_RunSpeed, speed));
            float seconds = effort > m_Exertion ? 8f : 7f;
            m_Exertion = Mathf.MoveTowards(m_Exertion, effort, Time.deltaTime / seconds);

            float volume = m_BreathingVolume * Mathf.SmoothStep(0.25f, 1f, m_Exertion);
            if (m_BreathSource)
            {
                m_BreathSource.volume = volume;
                if (m_BreathSource.isPlaying) return;
            }

            m_BreathPause -= Time.deltaTime;
            if (m_BreathPause > 0f || m_BreathCycles == null || m_BreathCycles.Length == 0) return;
            int clipIndex = -1;
            for (int i = 0; i < m_BreathCycles.Length; i++)
            {
                int index = (m_NextBreath + i) % m_BreathCycles.Length;
                if (!m_BreathCycles[index]) continue;
                clipIndex = index;
                if (!m_BreathSource || m_BreathCycles[index] != m_BreathSource.clip) break;
            }
            if (clipIndex < 0) return;
            m_NextBreath = (clipIndex + 1) % m_BreathCycles.Length;
            float gap = clipIndex % 2 == 0 ? 0.18f : 1.25f;
            m_BreathPause = gap * Mathf.Lerp(1f, 0.18f, m_Exertion)
                * (0.8f + (float)m_BreathRandom.NextDouble() * 0.4f);
            if (!m_BreathSource)
            {
                // Player-owned, so reloads and enable/disable cycles cannot stack sources.
                m_BreathSource = gameObject.AddComponent<AudioSource>();
                m_BreathSource.playOnAwake = false;
                m_BreathSource.spatialBlend = 0f;
                m_BreathSource.outputAudioMixerGroup = m_AudioSource.outputAudioMixerGroup;
            }
            m_BreathSource.volume = volume;
            m_BreathSource.clip = m_BreathCycles[clipIndex];
            m_BreathSource.Play();
        }

        private void SyncAudioPause()
        {
            if (!m_AudioSource || m_AudioPaused == !inputActive) return;
            m_AudioPaused = !inputActive;
            if (m_AudioPaused)
            {
                m_AudioSource.Pause();
                if (m_BreathSource) m_BreathSource.Pause();
            }
            else
            {
                m_AudioSource.UnPause();
                if (m_BreathSource) m_BreathSource.UnPause();
            }
        }

        private void RotateView()
        {
            m_MouseLook.LookRotation(transform, m_Camera.transform,
                new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")));
        }

        private void UpdateMobileLook()
        {
            if (m_MobileLookInput.sqrMagnitude < 0.0001f)
                return;

            float yaw = m_MobileLookInput.x * m_MobileLookSensitivity;
            float pitch = m_MobileLookInput.y * m_MobileLookSensitivity;

            transform.Rotate(0f, yaw, 0f);

            m_CameraPitch -= pitch;
            m_CameraPitch = Mathf.Clamp(m_CameraPitch, m_MinLookAngle, m_MaxLookAngle);
            m_Camera.transform.localRotation = Quaternion.Euler(m_CameraPitch, 0f, 0f);

            m_MobileLookInput = Vector2.zero;
        }

        private void PlayFootstep(float gain)
        {
            if (m_FootstepSounds == null || m_FootstepSounds.Length == 0)
                return;

            AudioClip clip = m_FootstepSounds[Random.Range(0, m_FootstepSounds.Length)];
            if (clip != null)
                m_AudioSource.PlayOneShot(clip, m_FootstepVolume * gain);
        }

        private void PlayJumpSound()
        {
            if (m_JumpSound != null)
                m_AudioSource.PlayOneShot(m_JumpSound);
        }

        private void PlayLandingSound()
        {
            if (m_LandSound != null)
                m_AudioSource.PlayOneShot(m_LandSound);
        }

        private void OnEnable()
        {
            mobileZones.Clear();
            foreach (var zone in FindObjectsByType<MobileJoystick>(FindObjectsInactive.Include))
                if (zone.Player == this) mobileZones.Add(zone.gameObject);
            foreach (var zone in FindObjectsByType<MobileLookArea>(FindObjectsInactive.Include))
                if (zone.Player == this) mobileZones.Add(zone.gameObject);
            focused = Application.isFocused;
            suspended = false;
            ApplyInputState();
        }

        private void OnDisable()
        {
            if (paused) SetPaused(false);
            else ApplyInputState();
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            if (isActiveAndEnabled) ApplyInputState();
        }

        private void OnApplicationPause(bool value)
        {
            suspended = value;
            if (isActiveAndEnabled) ApplyInputState();
        }

        public void SetPaused(bool value)
        {
            if (paused == value || (value && !InputActive)) return;
            if (value) previousTimeScale = Time.timeScale;
            paused = value;
            Time.timeScale = paused ? 0f : previousTimeScale;
            if (pauseMenu != null) pauseMenu.SetActive(paused);
            ApplyInputState();
        }

        public void Resume() => SetPaused(false);

        private void ApplyInputState()
        {
            if (m_TurnBlur) m_TurnBlur.ResetHistory();
            inputActive = InputActive;
            SyncAudioPause();
            m_Input = m_MobileMoveInput = m_MobileLookInput = Vector2.zero;
            m_JumpRequested = m_MobileJumpRequested = m_IsSprinting = false;
            foreach (var zone in mobileZones)
                if (zone != null) zone.SetActive(MobileInputActive);

            if (m_Camera != null && inputActive)
            {
                m_MouseLook.Init(transform, m_Camera.transform);
                m_CameraPitch = Mathf.DeltaAngle(0f, m_Camera.transform.localEulerAngles.x);
            }

            ApplyCursorState();
        }

        private void ApplyCursorState()
        {
            bool locked = DesktopInputActive;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void SetMobileMoveInput(Vector2 input)
        {
            if (MobileInputActive) m_MobileMoveInput = Vector2.ClampMagnitude(input, 1f);
        }

        public void AddMobileLookInput(Vector2 delta)
        {
            if (MobileInputActive)
                m_MobileLookInput += delta;
        }

        public void MobileJump()
        {
            if (MobileInputActive)
                m_MobileJumpRequested = true;
        }

        public void SetMobileSprintAmount(float amount, bool sprinting)
        {
            if (MobileInputActive) m_IsSprinting = sprinting;
        }

        public bool IsUsingMobileControls()
        {
            return isMobile;
        }

        public void ResetView()
        {
            if (m_Camera == null)
                return;

            m_MouseLook.Init(transform, m_Camera.transform);
            m_CameraPitch = 0f;
        }

        public event System.Action Teleporting;

        public void ShiftForLoop(Vector3 offset)
        {
            Teleporting?.Invoke();
            if (m_TurnBlur) m_TurnBlur.ResetHistory();
            transform.position += offset;
            Physics.SyncTransforms();
        }

        public void TeleportTo(Vector3 position)
        {
            TeleportTo(position, transform.rotation);
        }

        public void TeleportTo(Vector3 position, Quaternion rotation)
        {
            Teleporting?.Invoke();
            if (m_TurnBlur) m_TurnBlur.ResetHistory();
            if (m_Controller == null)
                m_Controller = GetComponent<CharacterController>();

            m_Controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);

            m_HorizontalVelocity = Vector3.zero;
            m_VerticalVelocity = Vector3.zero;
            m_Input = Vector2.zero;
            m_MobileMoveInput = Vector2.zero;
            m_MobileLookInput = Vector2.zero;
            m_JumpRequested = false;
            m_MobileJumpRequested = false;
            m_StepPhase = m_BobBlend = 0f;
            m_RestOffset = m_CameraPositionVelocity = Vector3.zero;
            m_LandingOffset = 0f;

            m_Controller.enabled = true;

            if (m_Camera != null)
            {
                m_MouseLook.Init(transform, m_Camera.transform);
                m_CameraPitch = 0f;
                m_Camera.transform.localPosition = m_CameraBasePosition;
            }

        }
    }
}
