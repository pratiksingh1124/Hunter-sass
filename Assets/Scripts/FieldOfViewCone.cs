using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public sealed class FieldOfViewCone : MonoBehaviour
{
    [SerializeField] private EnemyGuard owner;
    [SerializeField, Min(4)] private int rayCount = 48;
    [SerializeField] private float updateInterval = 0.08f;
    [SerializeField] private float groundOffset = 0.035f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private Color patrolColor = new Color(1f, 0.78f, 0.2f, 0.18f);
    [SerializeField] private Color suspiciousColor = new Color(1f, 0.36f, 0.06f, 0.24f);
    [SerializeField] private Color alertColor = new Color(1f, 0.08f, 0.12f, 0.3f);

    private Mesh _mesh;
    private MeshRenderer _renderer;
    private float _updateTimer;

    private void Awake()
    {
        _renderer = GetComponent<MeshRenderer>();
        _mesh = new Mesh { name = "Guard Vision Fan" };
        GetComponent<MeshFilter>().sharedMesh = _mesh;
        if (owner == null) owner = GetComponentInParent<EnemyGuard>();
        if (_renderer != null) _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void LateUpdate()
    {
        if (owner == null || owner.State == GuardState.Dead)
        {
            if (_renderer != null) _renderer.enabled = false;
            return;
        }
        if (_renderer != null) _renderer.enabled = true;
        _updateTimer -= Time.deltaTime;
        if (_updateTimer <= 0f)
        {
            _updateTimer = updateInterval;
            RebuildFan();
        }
        if (_renderer != null && _renderer.sharedMaterial != null)
        {
            _renderer.material.color = owner.State == GuardState.Alert ? alertColor
                : owner.State == GuardState.Suspicious ? suspiciousColor : patrolColor;
        }
    }

    private void RebuildFan()
    {
        if (owner == null || _mesh == null) return;
        float radius = owner.VisionRadius;
        float halfAngle = owner.FieldOfView * 0.5f;
        Vector3[] vertices = new Vector3[rayCount + 2];
        int[] triangles = new int[rayCount * 3];
        vertices[0] = Vector3.up * groundOffset;
        Vector3 eye = owner.transform.position + Vector3.up * owner.EyeHeight;
        float step = owner.FieldOfView / rayCount;
        for (int i = 0; i <= rayCount; i++)
        {
            float angle = -halfAngle + step * i;
            Vector3 localDirection = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 worldDirection = owner.transform.TransformDirection(localDirection);
            float distance = radius;
            if (Physics.Raycast(eye, worldDirection, out RaycastHit hit, radius, obstacleMask, QueryTriggerInteraction.Ignore)
                && owner.IsBlockingCollider(hit.collider))
            {
                distance = hit.distance;
            }
            Vector3 localEnd = localDirection * distance;
            vertices[i + 1] = new Vector3(localEnd.x, groundOffset, localEnd.z);
            if (i < rayCount)
            {
                int index = i * 3;
                triangles[index] = 0;
                triangles[index + 1] = i + 1;
                triangles[index + 2] = i + 2;
            }
        }
        _mesh.Clear();
        _mesh.vertices = vertices;
        _mesh.triangles = triangles;
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
    }

    private void OnDestroy()
    {
        if (_mesh != null) Destroy(_mesh);
    }
}
