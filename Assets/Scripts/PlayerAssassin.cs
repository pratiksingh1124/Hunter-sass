using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerController), typeof(NavMeshAgent))]
public sealed class PlayerAssassin : MonoBehaviour
{
    [SerializeField] private float strikeRange = 2f;
    [SerializeField] private float strikeCooldown = 0.4f;
    [SerializeField] private float dashDistance = 0.45f;
    [SerializeField] private float dashDuration = 0.12f;
    [SerializeField] private float damageInvulnerability = 0.8f;
    [SerializeField] private GameObject hitEffectPrefab;

    private readonly Collider[] _nearby = new Collider[16];
    private PlayerController _controller;
    private GameManager _gameManager;
    private TopDownCameraFollow _cameraFollow;
    private bool _isAssassinating;
    private bool _isInvulnerable;
    private float _nextStrikeTime;

    public PlayerController Controller => _controller;

    private void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _gameManager = FindFirstObjectByType<GameManager>();
        _cameraFollow = FindFirstObjectByType<TopDownCameraFollow>();
    }

    private void Update()
    {
        if (_isAssassinating || (_gameManager != null && !_gameManager.IsPlaying) || Time.time < _nextStrikeTime)
            return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame) return;

        int count = Physics.OverlapSphereNonAlloc(transform.position, strikeRange, _nearby, ~0, QueryTriggerInteraction.Ignore);
        EnemyGuard best = null;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            EnemyGuard guard = _nearby[i] != null ? _nearby[i].GetComponentInParent<EnemyGuard>() : null;
            if (guard == null || !guard.CanBeAssassinated || !IsInStealthPosition(guard)) continue;
            float distance = Vector3.Distance(transform.position, guard.transform.position);
            if (distance < bestDistance) { best = guard; bestDistance = distance; }
        }
        if (best != null) StartCoroutine(PerformAssassination(best));
    }

    public void TakeDamage(int amount)
    {
        if (_isInvulnerable || (_gameManager != null && !_gameManager.IsPlaying)) return;
        if (_gameManager != null) _gameManager.DamagePlayer(amount);
        if (_cameraFollow != null) _cameraFollow.Shake(0.28f, 0.28f);
        if (hitEffectPrefab != null) Instantiate(hitEffectPrefab, transform.position + Vector3.up, Quaternion.identity);
        StartCoroutine(InvulnerabilityWindow());
    }

    private bool IsInStealthPosition(EnemyGuard guard)
    {
        Vector3 toPlayer = transform.position - guard.transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude > strikeRange * strikeRange) return false;
        Vector3 relative = toPlayer.normalized;
        // Behind and side approaches are valid; a direct frontal approach is not.
        if (Vector3.Dot(guard.transform.forward, relative) > 0.38f) return false;
        Vector3 from = transform.position + Vector3.up * 0.75f;
        Vector3 to = guard.transform.position + Vector3.up * 0.75f;
        if (Physics.Linecast(from, to, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != guard.transform && !hit.transform.IsChildOf(guard.transform)) return false;
        }
        return true;
    }

    private IEnumerator PerformAssassination(EnemyGuard guard)
    {
        _isAssassinating = true;
        _nextStrikeTime = Time.time + strikeCooldown;
        _controller.SetMovementLocked(true);
        Vector3 direction = guard.transform.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        float previousTimeScale = Time.timeScale;
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(0.045f);
        Time.timeScale = previousTimeScale;

        float elapsed = 0f;
        while (elapsed < dashDuration && guard != null && guard.CanBeAssassinated)
        {
            float step = dashDistance * Time.deltaTime / Mathf.Max(0.01f, dashDuration);
            _controller.DashStep(direction, step);
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (guard != null && guard.CanBeAssassinated)
        {
            guard.Eliminate();
            if (_cameraFollow != null) _cameraFollow.Shake(0.14f, 0.18f);
        }
        _controller.SetMovementLocked(false);
        _isAssassinating = false;
    }

    private IEnumerator InvulnerabilityWindow()
    {
        _isInvulnerable = true;
        yield return new WaitForSeconds(damageInvulnerability);
        _isInvulnerable = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.1f, 0.9f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, strikeRange);
    }
}
