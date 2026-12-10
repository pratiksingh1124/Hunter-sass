using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using TMPro;

public enum GuardState { Patrol, Suspicious, Alert, Dead }

[RequireComponent(typeof(NavMeshAgent))]
public sealed class EnemyGuard : MonoBehaviour
{
    [Header("Vision")]
    [SerializeField] private float visionRadius = 7.5f;
    [SerializeField, Range(20f, 180f)] private float fieldOfView = 85f;
    [SerializeField] private float eyeHeight = 1.15f;
    [SerializeField] private float detectionTime = 2.2f;
    [SerializeField] private LayerMask lineOfSightMask = ~0;

    [Header("Movement and combat")]
    [SerializeField] private float patrolSpeed = 2.0f;
    [SerializeField] private float chaseSpeed = 3.45f;
    [SerializeField] private float waypointWait = 1.1f;
    [SerializeField] private float attackRange = 5.5f;
    [SerializeField] private float attackCooldown = 1.7f;
    [SerializeField] private int attackDamage = 1;
    [SerializeField] private float chaseMemory = 5f;
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private FieldOfViewCone visionCone;
    [SerializeField] private TMP_Text alertIndicator;
    [SerializeField] private GameObject gemPrefab;
    [SerializeField] private GameObject eliminationEffectPrefab;
    [SerializeField] private LineRenderer laserLine;

    private NavMeshAgent _agent;
    private Transform _player;
    private PlayerAssassin _playerAssassin;
    private GameManager _gameManager;
    private GuardState _state = GuardState.Patrol;
    private int _waypointIndex;
    private float _waitTimer;
    private float _detectionProgress;
    private float _lastSeenTime;
    private float _nextAttackTime;
    private Vector3 _lastKnownPosition;
    private Vector3 _lastAgentDestination;
    private bool _registered;

    public GuardState State => _state;
    public float VisionRadius => visionRadius;
    public float FieldOfView => fieldOfView;
    public float EyeHeight => eyeHeight;
    public bool CanBeAssassinated => _state == GuardState.Patrol;

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        if (visionCone == null) visionCone = GetComponentInChildren<FieldOfViewCone>();
        _gameManager = FindFirstObjectByType<GameManager>();
        PlayerAssassin player = FindFirstObjectByType<PlayerAssassin>();
        if (player != null)
        {
            _playerAssassin = player;
            _player = player.transform;
        }
        if (alertIndicator != null) alertIndicator.gameObject.SetActive(false);
        if (laserLine != null) laserLine.enabled = false;
    }

    private void Start()
    {
        if (_gameManager != null)
        {
            _gameManager.RegisterGuard(this);
            _registered = true;
        }
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh && patrolPoints != null && patrolPoints.Length > 0)
        {
            _agent.speed = patrolSpeed;
            _agent.SetDestination(patrolPoints[0].position);
        }
    }

    private void Update()
    {
        if (_state == GuardState.Dead || (_gameManager != null && !_gameManager.IsPlaying)) return;
        if (_player == null)
        {
            PlayerAssassin player = FindFirstObjectByType<PlayerAssassin>();
            if (player != null) { _playerAssassin = player; _player = player.transform; }
        }
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh || _player == null) return;

        bool visible = CanSeePlayer(out Vector3 playerPosition);
        if (visible)
        {
            _lastKnownPosition = playerPosition;
            _lastSeenTime = Time.time;
            _detectionProgress = Mathf.MoveTowards(_detectionProgress, 1f, Time.deltaTime / Mathf.Max(0.1f, detectionTime));
            if (_detectionProgress >= 0.35f && _state == GuardState.Patrol) SetState(GuardState.Suspicious);
            if (_detectionProgress >= 1f) SetState(GuardState.Alert);
        }
        else
        {
            _detectionProgress = Mathf.MoveTowards(_detectionProgress, 0f, Time.deltaTime / (detectionTime * 0.8f));
            if (_state == GuardState.Alert && Time.time - _lastSeenTime > chaseMemory)
            {
                SetState(GuardState.Suspicious);
                _lastKnownPosition = transform.position;
            }
        }

        switch (_state)
        {
            case GuardState.Patrol: UpdatePatrol(); break;
            case GuardState.Suspicious: UpdateSuspicious(); break;
            case GuardState.Alert: UpdateAlert(); break;
        }
    }

    public bool CanSeePlayer(out Vector3 playerPosition)
    {
        playerPosition = _player != null ? _player.position : Vector3.zero;
        if (_player == null) return false;
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = _player.position + Vector3.up * 0.85f;
        Vector3 toPlayer = target - eye;
        float distance = toPlayer.magnitude;
        if (distance > visionRadius || distance < 0.01f) return false;
        if (Vector3.Angle(transform.forward, toPlayer) > fieldOfView * 0.5f) return false;
        if (!Physics.Raycast(eye, toPlayer / distance, out RaycastHit hit, distance, lineOfSightMask, QueryTriggerInteraction.Ignore)) return false;
        if (!hit.transform.IsChildOf(_player) && hit.transform != _player) return false;
        playerPosition = _player.position;
        return true;
    }

    public bool HasLineOfSightToPlayer(float range)
    {
        if (_player == null) return false;
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 target = _player.position + Vector3.up * 0.75f;
        Vector3 delta = target - eye;
        if (delta.magnitude > range) return false;
        return Physics.Raycast(eye, delta.normalized, out RaycastHit hit, delta.magnitude, lineOfSightMask, QueryTriggerInteraction.Ignore)
               && (hit.transform == _player || hit.transform.IsChildOf(_player));
    }

    public bool IsBlockingCollider(Collider collider)
    {
        if (collider == null || collider.transform.IsChildOf(transform) || collider.transform == transform) return false;
        return _player == null || (!collider.transform.IsChildOf(_player) && collider.transform != _player);
    }

    public void Eliminate()
    {
        if (_state == GuardState.Dead) return;
        SetState(GuardState.Dead);
        if (_agent != null)
        {
            if (_agent.enabled && _agent.isOnNavMesh) _agent.ResetPath();
            _agent.enabled = false;
        }
        Collider[] colliders = GetComponentsInChildren<Collider>();
        foreach (Collider col in colliders) col.enabled = false;
        if (visionCone != null) visionCone.gameObject.SetActive(false);
        if (eliminationEffectPrefab != null) Instantiate(eliminationEffectPrefab, transform.position + Vector3.up * 0.75f, Quaternion.identity);
        if (_gameManager != null) _gameManager.GuardEliminated(this);
        if (gemPrefab != null)
        {
            Vector3 dropPosition = transform.position + Vector3.right * 0.35f + Vector3.up * 0.45f;
            Instantiate(gemPrefab, dropPosition, Quaternion.identity);
        }
        StartCoroutine(DisappearAfterDelay());
    }

    private void UpdatePatrol()
    {
        if (patrolPoints == null || patrolPoints.Length == 0) return;
        _agent.speed = patrolSpeed;
        if (!_agent.pathPending && _agent.remainingDistance <= Mathf.Max(_agent.stoppingDistance, 0.22f))
        {
            _waitTimer += Time.deltaTime;
            if (_waitTimer >= waypointWait)
            {
                _waitTimer = 0f;
                _waypointIndex = (_waypointIndex + 1) % patrolPoints.Length;
                _agent.SetDestination(patrolPoints[_waypointIndex].position);
            }
        }
        FaceMovement();
    }

    private void UpdateSuspicious()
    {
        _agent.speed = patrolSpeed * 1.12f;
        SetDestinationIfChanged(_lastKnownPosition);
        if (!_agent.pathPending && _agent.remainingDistance <= Mathf.Max(_agent.stoppingDistance, 0.25f))
        {
            if (Time.time - _lastSeenTime > 2.5f && _detectionProgress <= 0.01f)
            {
                SetState(GuardState.Patrol);
                if (patrolPoints != null && patrolPoints.Length > 0) _agent.SetDestination(patrolPoints[_waypointIndex].position);
            }
        }
        FaceMovement();
    }

    private void UpdateAlert()
    {
        _agent.speed = chaseSpeed;
        SetDestinationIfChanged(_player.position);
        FaceMovement();
        if (Time.time >= _nextAttackTime && HasLineOfSightToPlayer(attackRange))
        {
            _nextAttackTime = Time.time + attackCooldown;
            if (_playerAssassin != null) _playerAssassin.TakeDamage(attackDamage);
            ShowLaser();
        }
    }

    private void SetState(GuardState state)
    {
        if (_state == state) return;
        _state = state;
        if (alertIndicator != null)
        {
            alertIndicator.gameObject.SetActive(state == GuardState.Alert || state == GuardState.Suspicious);
            alertIndicator.text = state == GuardState.Alert ? "!" : "?";
        }
        if (_agent != null && _agent.enabled && _agent.isOnNavMesh && state == GuardState.Alert)
            SetDestinationIfChanged(_lastKnownPosition);
    }

    private void SetDestinationIfChanged(Vector3 destination)
    {
        if (Vector3.SqrMagnitude(destination - _lastAgentDestination) < 0.16f) return;
        _lastAgentDestination = destination;
        _agent.SetDestination(destination);
    }

    private void FaceMovement()
    {
        Vector3 velocity = Vector3.ProjectOnPlane(_agent.velocity, Vector3.up);
        if (velocity.sqrMagnitude < 0.04f) return;
        Quaternion target = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 450f * Time.deltaTime);
    }

    private void ShowLaser()
    {
        if (laserLine == null || _player == null) return;
        StopCoroutine(nameof(HideLaser));
        laserLine.SetPosition(0, transform.position + Vector3.up * 1.05f);
        laserLine.SetPosition(1, _player.position + Vector3.up * 0.75f);
        laserLine.enabled = true;
        StartCoroutine(HideLaser());
    }

    private IEnumerator HideLaser()
    {
        yield return new WaitForSeconds(0.12f);
        if (laserLine != null) laserLine.enabled = false;
    }

    private IEnumerator DisappearAfterDelay()
    {
        yield return new WaitForSeconds(1.1f);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (_registered && _gameManager != null) _gameManager.UnregisterGuard(this);
    }
}
