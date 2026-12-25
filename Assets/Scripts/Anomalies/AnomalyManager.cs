using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class Anomaly
{
    public string anomalyName;
    public GameObject[] normalObjects;
    public GameObject[] alteredObjects;
}

public class AnomalyManager : MonoBehaviour
{
    [Header("Floor A Anomalies")]
    public List<Anomaly> floorAAnomalies = new List<Anomaly>();

    [Header("Floor B Anomalies")]
    public List<Anomaly> floorBAnomalies = new List<Anomaly>();

    [Range(0f, 1f)]
    public float noAnomalyChance = 0.25f;

    [Header("Staircase Progression")]
    [Min(1), Tooltip("Consecutive correct decisions required to reveal the exit.")]
    public int targetFloor = 6;
    public int CurrentFloor { get; private set; }
    public bool HasActiveAnomaly { get; private set; }
    public bool HasWon { get; private set; }

    [Header("Floor Signs")]
    [Tooltip("One wall plaque per section. Its first child is the digit template.")]
    public Transform[] floorNumberHolders;
    [Tooltip("Raised numeral meshes in order from 0 to 9.")]
    public Mesh[] digitMeshes = new Mesh[10];
    public Material digitMaterial;

    [Header("Win - Activate Objects")]
    public GameObject[] objectsToActivateOnWin;

    [Header("Win - Deactivate Objects")]
    public GameObject[] objectsToDeactivateOnWin;

    private readonly Dictionary<List<Anomaly>, List<Anomaly>> anomalyBags =
        new Dictionary<List<Anomaly>, List<Anomaly>>();

    private void Start()
    {
        ResetAllAnomalyObjects();
        SetFloor(0);
    }

    private void SetFloor(int floor)
    {
        CurrentFloor = floor;
        if (floorNumberHolders == null || digitMeshes == null || digitMeshes.Length < 10)
            return;

        string digits = floor.ToString();
        float scale = Mathf.Min(1f, 2f / digits.Length);
        foreach (Transform holder in floorNumberHolders)
        {
            if (holder == null || holder.childCount == 0)
                continue;

            // Reuse the first digit and any extra places created on earlier floors.
            while (holder.childCount < digits.Length)
                Instantiate(holder.GetChild(0), holder, false);

            for (int i = 0; i < holder.childCount; i++)
            {
                Transform slot = holder.GetChild(i);
                slot.gameObject.SetActive(i < digits.Length);
                if (i >= digits.Length)
                    continue;

                float x = (i - (digits.Length - 1) * 0.5f) * 0.62f * scale;
                slot.localPosition = new Vector3(x, 0f, -0.002f);
                slot.localScale = new Vector3(scale, scale, 1f);
                slot.GetComponent<MeshFilter>().sharedMesh = digitMeshes[digits[i] - '0'];
                slot.GetComponent<MeshRenderer>().sharedMaterial = digitMaterial;
            }
        }
    }

    // The initial crossing establishes an entry side without scoring a decision.
    internal void CrossBoundary(bool exitedOpening, bool? turnedBack)
    {
        if (HasWon)
            return;

        if (turnedBack.HasValue)
        {
            bool correct = turnedBack.Value == HasActiveAnomaly;
            SetFloor(correct ? CurrentFloor + 1 : 0);

            if (CurrentFloor >= Mathf.Max(1, targetFloor))
            {
                TriggerWin();
                return;
            }
        }

        SelectAnomaly(exitedOpening ? floorAAnomalies : floorBAnomalies);
    }

    private static bool Roll(float chance)
    {
        return chance >= 1f || Random.value < chance;
    }

    private void SelectAnomaly(List<Anomaly> floorAnomalies)
    {
        HasActiveAnomaly = false;

        ResetAllAnomalyObjects();

        if (floorAnomalies == null || floorAnomalies.Count == 0)
            return;

        if (Roll(noAnomalyChance))
        {
            Debug.Log("This loop has no anomaly.");
            return;
        }

        if (!anomalyBags.TryGetValue(
                floorAnomalies,
                out List<Anomaly> bag))
        {
            bag = new List<Anomaly>();
            anomalyBags.Add(floorAnomalies, bag);
        }

        if (bag.Count == 0)
            RefillBag(floorAnomalies, bag);

        if (bag.Count == 0)
            return;

        int lastIndex = bag.Count - 1;

        Anomaly currentAnomaly = bag[lastIndex];
        bag.RemoveAt(lastIndex);

        SetAnomalyObjects(currentAnomaly, true);
        HasActiveAnomaly = true;

        Debug.Log("Active anomaly: " + currentAnomaly.anomalyName);
    }

    private void RefillBag(List<Anomaly> source, List<Anomaly> bag)
    {
        bag.Clear();

        foreach (Anomaly anomaly in source)
        {
            if (anomaly != null)
                bag.Add(anomaly);
        }

        // Shuffle the bag.
        for (int i = bag.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            Anomaly temp = bag[i];
            bag[i] = bag[j];
            bag[j] = temp;
        }
    }

    private void SetAnomalyObjects(Anomaly anomaly, bool showAltered)
    {
        if (anomaly == null)
            return;

        SetObjectsActive(anomaly.normalObjects, !showAltered);
        SetObjectsActive(anomaly.alteredObjects, showAltered);
    }

    private void SetObjectsActive(GameObject[] objects, bool active)
    {
        if (objects == null)
            return;

        foreach (GameObject obj in objects)
        {
            if (obj != null)
                obj.SetActive(active);
        }
    }

    private void ResetAllAnomalyObjects()
    {
        ResetAnomalyList(floorAAnomalies);
        ResetAnomalyList(floorBAnomalies);
    }

    private void ResetAnomalyList(List<Anomaly> anomalies)
    {
        if (anomalies == null)
            return;

        foreach (Anomaly anomaly in anomalies)
        {
            if (anomaly == null)
                continue;

            SetObjectsActive(anomaly.normalObjects, true);
            SetObjectsActive(anomaly.alteredObjects, false);
        }
    }

    private void TriggerWin()
    {
        HasWon = true;
        HasActiveAnomaly = false;
        ResetAllAnomalyObjects();
        SetObjectsActive(objectsToActivateOnWin, true);
        SetObjectsActive(objectsToDeactivateOnWin, false);
    }
}
