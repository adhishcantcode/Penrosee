
using UnityEngine;

public class StaircaseLoopTrigger : MonoBehaviour
{
    public StaircaseLoopManager manager;
    public bool isOpening;

    private void OnTriggerEnter(Collider other)
    {
        if (manager != null && manager.player != null && other is CharacterController &&
            other.transform == manager.player.transform)
            manager.EnterEnd(isOpening);
    }
}
