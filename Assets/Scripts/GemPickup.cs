using UnityEngine;

[RequireComponent(typeof(Collider))]
public sealed class GemPickup : MonoBehaviour
{
    [SerializeField, Min(1)] private int value = 1;
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float spinDegreesPerSecond = 100f;
    [SerializeField] private GameObject collectionEffectPrefab;

    private Vector3 _startPosition;
    private float _phase;
    private bool _collected;

    private void Awake()
    {
        _startPosition = transform.position;
        _phase = Random.value * Mathf.PI * 2f;
        Collider trigger = GetComponent<Collider>();
        trigger.isTrigger = true;
    }

    private void Update()
    {
        transform.Rotate(Vector3.up, spinDegreesPerSecond * Time.deltaTime, Space.World);
        _phase += Time.deltaTime * 2f;
        transform.position = _startPosition + Vector3.up * (Mathf.Sin(_phase) * bobHeight);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_collected || other.GetComponentInParent<PlayerAssassin>() == null) return;
        GameManager manager = FindFirstObjectByType<GameManager>();
        if (manager == null || !manager.IsPlaying) return;
        _collected = true;
        manager.CollectGem(value);
        if (collectionEffectPrefab != null) Instantiate(collectionEffectPrefab, transform.position, Quaternion.identity);
        Destroy(gameObject);
    }
}
