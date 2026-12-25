using UnityEngine;
using UnityStandardAssets.Characters.FirstPerson;

[System.Serializable]
public sealed class TurnBackScare
{
    [SerializeField] private GameObject enemy;
    [SerializeField] private AudioClip audioClip;
    [SerializeField, Range(0f, 1f)] private float probability = 1f;
    [SerializeField] private Vector2 distance = new Vector2(1f, 1.5f);
    [SerializeField, Min(0.05f)] private float duration = 1f;
    [SerializeField, Min(0f)] private float cooldown = 0f;
    [SerializeField] private bool debugLogs;

    private enum Phase { Idle, Armed, WaitingForView, Visible }
    private Phase phase;
    private readonly System.Random random = new System.Random();
    private FirstPersonController player;
    private CharacterController body;
    private Camera view;
    private Transform owner, rudra;
    private AudioSource voice;
    private Vector3 origin;
    private float startYaw, lastYaw, lastMotion, loggedAngle, deadline, readyAt;
    private bool turning;

    public void Initialize(FirstPersonController controls, CharacterController controller, Transform parent)
    {
        player = controls;
        body = controller;
        owner = parent;
        view = player.GetComponentInChildren<Camera>();
    }

    // Pitch rotates around camera right, so even looking straight up leaves yaw stable.
    private float Yaw => Mathf.Atan2(-view.transform.right.z, view.transform.right.x) * Mathf.Rad2Deg;

    public void BeginLoop(AnomalyManager anomalies, bool enteredOpening)
    {
        Cancel();
        // CrossBoundary has selected the destination section before ShiftForLoop.
        bool active = anomalies && anomalies.HasActiveAnomaly && !anomalies.HasWon;
        if (debugLogs) Debug.Log($"[Rudra] Section {(enteredOpening ? "A" : "B")}, anomaly={active}");
        if (!active) return;
        if (!enemy || !view || !body)
        {
            if (debugLogs) Debug.LogWarning("[Rudra] Blocked by missing model, camera or controller.");
            return;
        }
        startYaw = lastYaw = Yaw;
        origin = body.transform.position;
        turning = false;
        loggedAngle = 0f;
        phase = Phase.Armed;
    }

    public void Cancel()
    {
        phase = Phase.Idle;
        if (rudra) rudra.gameObject.SetActive(false);
    }

    public void Tick(AnomalyManager anomalies)
    {
        if (phase == Phase.Idle) return;
        if (!anomalies || anomalies.HasWon || !anomalies.HasActiveAnomaly ||
            !player || !body || !body.enabled || !view)
        {
            if (debugLogs) Debug.Log("[Rudra] Cancelled by section, ending or missing rig.");
            Cancel();
            return;
        }
        if (!player.isActiveAndEnabled)
        {
            if (phase != Phase.Armed) Cancel();
            return;
        }
        if (phase == Phase.Visible)
        {
            if (Time.time >= deadline) Cancel();
            return;
        }
        if (!player.InputActive) return;

        if (phase == Phase.Armed)
        {
            float yaw = Yaw;
            if (Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw)) > 0.01f)
            {
                turning = true;
                lastMotion = Time.time;
            }
            else if (Time.time - lastMotion > 0.4f) turning = false;
            lastYaw = yaw;
            if (!turning)
            {
                startYaw = yaw;
                origin = body.transform.position;
                return;
            }
            float angle = Mathf.Abs(Mathf.DeltaAngle(startYaw, yaw));
            if (debugLogs && (Mathf.Abs(angle - loggedAngle) >= 10f || angle >= 100f))
            {
                Debug.Log($"[Rudra] Camera turn {angle:F1} degrees");
                loggedAngle = angle;
            }
            if (angle < 99.999f) return;
            // Consume the first turn even on a missed roll or obstructed landing.
            phase = Phase.Idle;
            if (Time.time < readyAt || random.NextDouble() >= probability)
            {
                if (debugLogs) Debug.Log("[Rudra] Blocked by cooldown or probability.");
                return;
            }
            if (!Place()) return;
            phase = Phase.WaitingForView;
        }

        if (!InView(voice.transform.position) &&
            !InView(Vector3.Lerp(rudra.position, voice.transform.position, 0.75f))) return;

        phase = Phase.Visible;
        if (debugLogs) Debug.Log("[Rudra] Visible, starting timer.");
        deadline = Time.time + duration;
        readyAt = Time.time + cooldown;
        if (audioClip) voice.PlayOneShot(audioClip);
    }

    private bool InView(Vector3 point)
    {
        Vector3 p = view.WorldToViewportPoint(point);
        return p.z > view.nearClipPlane && p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f &&
            !Physics.Linecast(view.transform.position, point, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
    }

    private bool Place()
    {
        float feet = origin.y - (body.transform.position.y - body.bounds.min.y);
        float height = (view.transform.position.y - body.bounds.min.y) * 1.07f;
        Vector3 entry = Quaternion.Euler(0f, startYaw, 0f) * Vector3.forward;
        float min = Mathf.Max(0.1f, Mathf.Min(distance.x, distance.y));
        float max = Mathf.Max(min, Mathf.Max(distance.x, distance.y));
        string reason = "no walkable ground";

        for (int i = 0; i < 9; i++)
        {
            float angle = i % 3 == 0 ? 0f : (i % 3 == 1 ? 14f : -14f);
            Vector3 forward = Quaternion.AngleAxis(angle, Vector3.up) * entry;
            float range = i == 0 ? max : Mathf.Lerp(min, max, (float)random.NextDouble());
            Vector3 start = origin - forward * range;
            start.y = feet + 1.2f;
            if (!Physics.Raycast(start, Vector3.down, out var hit, 2.4f, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f || hit.collider == body) continue;

            Vector3 facing = Vector3.ProjectOnPlane(body.transform.position - hit.point, Vector3.up);
            if (facing.sqrMagnitude < 0.01f) continue;
            Quaternion rotation = Quaternion.LookRotation(facing);
            Vector3 stance = rotation * Vector3.right * (height * 0.065f);
            if (!Supported(hit.point - stance) || !Supported(hit.point + stance))
            {
                reason = "unsupported feet";
                continue;
            }
            Vector3 head = hit.point + Vector3.up * (height * 0.93f);
            if (Physics.Linecast(view.transform.position, head, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore))
            {
                reason = "obstructed sightline";
                continue;
            }
            // Keep the clearance test above the supporting tread and its contact margin.
            Vector3 center = hit.point + Vector3.up * (height * 0.5f + 0.08f);
            Vector3 half = new Vector3(height * 0.16f, height * 0.5f - 0.08f, height * 0.09f);
            bool blocked = false;
            foreach (var obstacle in Physics.OverlapBox(center, half, rotation,
                         Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                if (obstacle != body) { reason = obstacle.name; blocked = true; break; }
            if (blocked) continue;

            if (!rudra) CreateRudra();
            rudra.SetPositionAndRotation(hit.point, rotation);
            rudra.localScale = Vector3.one * height;
            voice.transform.position = head;
            rudra.gameObject.SetActive(true);
            if (debugLogs) Debug.Log($"[Rudra] Spawned at {hit.point}, facing {rotation.eulerAngles.y:F1}");
            return true;
        }
        if (debugLogs) Debug.LogWarning($"[Rudra] Placement blocked by {reason}.");
        return false;
    }

    private static bool Supported(Vector3 foot)
    {
        return Physics.Raycast(foot + Vector3.up * 0.1f, Vector3.down, out var hit, 0.2f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y >= 0.9f;
    }

    private void CreateRudra()
    {
        rudra = new GameObject("Rudra encounter").transform;
        rudra.SetParent(owner, false);
        rudra.gameObject.SetActive(false);
        var model = Object.Instantiate(enemy, rudra, false);
        model.SetActive(true);
        var animator = model.GetComponentInChildren<Animator>(true);
        if (animator) animator.enabled = false;
        // Lower the imported rig's outstretched arms inside the clearance box.
        foreach (var bone in model.GetComponentsInChildren<Transform>(true))
        {
            if (bone.name != "upper_arm.L" && bone.name != "upper_arm.R") continue;
            if (bone.childCount == 0) continue;
            Vector3 arm = bone.GetChild(0).position - bone.position;
            bone.rotation = Quaternion.FromToRotation(arm, Vector3.down + rudra.forward * 0.12f) * bone.rotation;
        }
        // Normalize the imported model to unit height without requiring readable meshes.
        float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
        foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            renderer.gameObject.SetActive(true);
            renderer.enabled = true;
            if (renderer is SkinnedMeshRenderer skin) skin.updateWhenOffscreen = true;
            Bounds bounds = renderer is SkinnedMeshRenderer skinned && skinned.sharedMesh
                ? skinned.sharedMesh.bounds : renderer.localBounds;
            Matrix4x4 matrix = rudra.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
            float y = matrix.MultiplyPoint3x4(bounds.center).y;
            float extent = Mathf.Abs(matrix.m10) * bounds.extents.x +
                Mathf.Abs(matrix.m11) * bounds.extents.y + Mathf.Abs(matrix.m12) * bounds.extents.z;
            bottom = Mathf.Min(bottom, y - extent);
            top = Mathf.Max(top, y + extent);
        }
        if (top > bottom)
        {
            model.transform.localScale /= top - bottom;
            model.transform.localPosition = (model.transform.localPosition - Vector3.up * bottom) / (top - bottom);
        }
        voice = new GameObject("Rudra voice").AddComponent<AudioSource>();
        voice.transform.SetParent(rudra, false);
        voice.playOnAwake = false;
        voice.spatialBlend = 1f;
        voice.dopplerLevel = 0f;
    }
}
