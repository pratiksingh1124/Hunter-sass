using UnityEngine;

public sealed class TopDownCameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 offset = new Vector3(0f, 16f, -7f);
    [SerializeField] private float followSmoothTime = 0.22f;
    [SerializeField] private float lookHeight = 0.7f;
    [SerializeField] private float shakeDecay = 2.6f;

    private Vector3 _followVelocity;
    private float _shakeStrength;
    private float _shakeTime;

    public void SetTarget(Transform newTarget) => target = newTarget;

    public void Shake(float strength = 0.18f, float duration = 0.2f)
    {
        _shakeStrength = Mathf.Max(_shakeStrength, strength);
        _shakeTime = Mathf.Max(_shakeTime, duration);
    }

    private void LateUpdate()
    {
        if (target == null) return;
        Vector3 desiredPosition = target.position + offset;
        Vector3 position = Vector3.SmoothDamp(transform.position, desiredPosition, ref _followVelocity, followSmoothTime);
        if (_shakeTime > 0f)
        {
            _shakeTime -= Time.deltaTime;
            float envelope = Mathf.Clamp01(_shakeTime / 0.2f);
            position += Random.insideUnitSphere * (_shakeStrength * envelope);
            _shakeStrength = Mathf.MoveTowards(_shakeStrength, 0f, shakeDecay * Time.deltaTime);
        }
        transform.position = position;
        transform.rotation = Quaternion.LookRotation(target.position + Vector3.up * lookHeight - transform.position, Vector3.up);
    }
}
