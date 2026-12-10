using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class ExtractionZone : MonoBehaviour
{
    [SerializeField] private Material activeMaterial;
    private GameManager _gameManager;
    private Renderer _zoneRenderer;

    private void Awake()
    {
        _gameManager = FindFirstObjectByType<GameManager>();
        _zoneRenderer = GetComponent<Renderer>();
        GetComponent<Collider>().isTrigger = true;
    }

    public void SetUnlocked()
    {
        if (_zoneRenderer != null && activeMaterial != null) _zoneRenderer.sharedMaterial = activeMaterial;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerAssassin>() != null && _gameManager != null)
            _gameManager.TryExtract();
    }
}
