using System.Collections;
using UnityEngine;
using UnityStandardAssets.Characters.FirstPerson;

public class StaircaseLoopManager : MonoBehaviour
{
    [Header("Player")]
    public FirstPersonController player;

    [Header("Teleport Points")]
    public Transform openingCube;
    public Transform endingCube;

    [Header("Teleport Triggers")]
    public Collider openingTrigger;
    public Collider endingTrigger;

    [Header("Anomalies")]
    public AnomalyManager anomalyManager;

    [SerializeField] private TurnBackScare turnBackScare = new TurnBackScare();

    [Header("Spatial Whisper")]
    [SerializeField] private AudioClip whisperClip;
    [SerializeField, Range(0f, 1f)] private float whisperProbability = 0.2f;
    [SerializeField] private Vector2 whisperDelaySeconds = new Vector2(3f, 10f);
    [SerializeField] private Vector2 whisperCooldownSeconds = new Vector2(45f, 90f);
    [SerializeField] private Vector2 whisperDistanceMetres = new Vector2(1f, 3f);
    [SerializeField, Range(0f, 1f)] private float whisperVolume = 1f;

    // Keep whisper rolls independent of the anomaly system's random sequence.
    private readonly System.Random whisperRandom = new System.Random();
    private AudioSource whisperSource;
    private Coroutine whisperRoutine;
    private float nextWhisperTime;

    private CharacterController controller;
    private bool locked;
    private bool? pendingOpening;
    private bool? entryOpening;

    private void Awake()
    {
        if (player != null)
        {
            controller = player.GetComponent<CharacterController>();
            turnBackScare.Initialize(player, controller, transform);
        }
    }

    private void OnEnable()
    {
        if (player) player.Teleporting += turnBackScare.Cancel;
    }

    public void EnterEnd(bool enteredOpening)
    {
        if (locked || (anomalyManager != null && anomalyManager.HasWon) || !isActiveAndEnabled || controller == null || !controller.enabled ||
            openingCube == null || endingCube == null ||
            openingTrigger == null || endingTrigger == null)
            return;

        locked = true;
        pendingOpening = enteredOpening;
    }

    private void LateUpdate()
    {
        if (!pendingOpening.HasValue)
            turnBackScare.Tick(anomalyManager);

        if (!locked || controller == null || !controller.enabled)
            return;

        // Finish this frame's Move and local camera animation before shifting the whole rig.
        if (pendingOpening.HasValue)
        {
            bool enteredOpening = pendingOpening.Value;
            pendingOpening = null;
            turnBackScare.Cancel();

            // The shift places us at the opposite trigger. Returning through
            // that same destination on the next crossing means turning back.
            bool? turnedBack = entryOpening.HasValue ? entryOpening.Value == enteredOpening : (bool?)null;
            entryOpening = !enteredOpening;
            if (anomalyManager != null)
                anomalyManager.CrossBoundary(enteredOpening, turnedBack);

            if (whisperClip != null && whisperRoutine == null && Time.time >= nextWhisperTime &&
                whisperRandom.NextDouble() < whisperProbability)
                whisperRoutine = StartCoroutine(PlayWhisper());

            // The existing exit is below the opening. Keep the final descent there.
            if (enteredOpening && anomalyManager != null && anomalyManager.HasWon)
                return;

            Vector3 offset = endingCube.position - openingCube.position;
            player.ShiftForLoop(enteredOpening ? offset : -offset);
            turnBackScare.BeginLoop(anomalyManager, enteredOpening);
            return;
        }

        // Ignore destination entry and contact jitter until the capsule is clear.
        Bounds bounds = controller.bounds;
        bounds.Expand(2f * controller.skinWidth);
        locked = openingTrigger.bounds.Intersects(bounds) || endingTrigger.bounds.Intersects(bounds);
    }

    private float SampleRange(Vector2 range)
    {
        return Mathf.Max(0f, Mathf.Lerp(range.x, range.y, (float)whisperRandom.NextDouble()));
    }

    private IEnumerator PlayWhisper()
    {
        yield return new WaitForSeconds(SampleRange(whisperDelaySeconds));
        // Include any teleport and camera motion on the playback frame.
        yield return new WaitForEndOfFrame();

        if (player != null && whisperClip != null)
        {
            if (whisperSource == null)
            {
                whisperSource = new GameObject("Spatial Whisper").AddComponent<AudioSource>();
                whisperSource.transform.SetParent(transform, false);
                whisperSource.playOnAwake = false;
                whisperSource.spatialBlend = 1f;
                whisperSource.dopplerLevel = 0f;
            }

            AudioListener listener = player.GetComponentInChildren<AudioListener>();
            Transform head = listener != null ? listener.transform : player.transform;
            Vector3 direction;
            switch (whisperRandom.Next(4))
            {
                case 0: direction = -head.forward; break;
                case 1: direction = -head.right; break;
                case 2: direction = head.right; break;
                default: direction = Vector3.up; break;
            }

            whisperSource.transform.position = head.position + direction * SampleRange(whisperDistanceMetres);
            whisperSource.clip = whisperClip;
            whisperSource.volume = whisperVolume;
            whisperSource.Play();
            while (whisperSource.isPlaying)
                yield return null;

            nextWhisperTime = Time.time + SampleRange(whisperCooldownSeconds);
        }
        whisperRoutine = null;
    }

    private void OnDisable()
    {
        if (player) player.Teleporting -= turnBackScare.Cancel;
        turnBackScare.Cancel();
        if (whisperRoutine != null)
            StopCoroutine(whisperRoutine);
        whisperRoutine = null;
        if (whisperSource != null)
            whisperSource.Stop();
    }
}
