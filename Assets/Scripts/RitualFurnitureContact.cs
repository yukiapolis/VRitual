using UnityEngine;

// Marker for RitualHandContact. Use the authored volumes, including trigger-only boxes.
[DisallowMultipleComponent]
public sealed class RitualFurnitureContact : MonoBehaviour
{
    public int QueryBoxCount { get; private set; }
    void Awake() => Build();
    public void Build()
    {
        var volumes = transform.Find("ContactVolumes");
        QueryBoxCount = volumes ? volumes.GetComponentsInChildren<BoxCollider>(true).Length : 0;
    }
}
