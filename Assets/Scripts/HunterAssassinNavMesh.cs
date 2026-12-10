using UnityEngine;
using UnityEngine.AI;

/// <summary>Registers the editor-baked navigation data whenever this scene is loaded.</summary>
public sealed class HunterAssassinNavMesh : MonoBehaviour
{
    [SerializeField] private NavMeshData navMeshData;
    private NavMeshDataInstance _instance;

    public NavMeshData Data
    {
        get => navMeshData;
        set => navMeshData = value;
    }

    private void OnEnable()
    {
        if (navMeshData != null && !_instance.valid) _instance = NavMesh.AddNavMeshData(navMeshData);
    }

    private void OnDisable()
    {
        if (_instance.valid) _instance.Remove();
    }
}
