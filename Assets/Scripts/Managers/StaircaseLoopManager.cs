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

    private CharacterController controller;
    private bool locked;
    private bool? pendingOpening;

    private void Awake()
    {
        if (player != null)
            controller = player.GetComponent<CharacterController>();
    }

    public void EnterEnd(bool enteredOpening)
    {
        if (locked || !isActiveAndEnabled || controller == null || !controller.enabled ||
            openingCube == null || endingCube == null ||
            openingTrigger == null || endingTrigger == null)
            return;

        locked = true;
        pendingOpening = enteredOpening;
    }

    private void LateUpdate()
    {
        if (!locked || controller == null || !controller.enabled)
            return;

        // Finish this frame's Move and local camera animation before shifting the whole rig.
        if (pendingOpening.HasValue)
        {
            bool enteredOpening = pendingOpening.Value;
            pendingOpening = null;

            if (anomalyManager != null)
            {
                if (enteredOpening)
                    anomalyManager.TriggerFloorA();
                else
                    anomalyManager.TriggerFloorB();
            }

            Vector3 offset = endingCube.position - openingCube.position;
            player.ShiftForLoop(enteredOpening ? offset : -offset);
            return;
        }

        // Ignore destination entry and contact jitter until the capsule is clear.
        Bounds bounds = controller.bounds;
        bounds.Expand(2f * controller.skinWidth);
        locked = openingTrigger.bounds.Intersects(bounds) || endingTrigger.bounds.Intersects(bounds);
    }
}
