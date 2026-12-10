using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NavMeshAgent))]
public sealed class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float clickMoveSpeed = 4.6f;
    [SerializeField] private float keyboardMoveSpeed = 4.2f;
    [SerializeField] private float acceleration = 18f;
    [SerializeField] private float turnSpeed = 720f;
    [SerializeField] private float destinationTolerance = 0.25f;
    [SerializeField] private LayerMask groundRayMask = ~0;
    [SerializeField] private Camera viewCamera;
    [SerializeField] private GameObject targetIndicatorPrefab;

    private NavMeshAgent _agent;
    private GameObject _targetIndicator;
    private float _targetIndicatorTime;
    private float _currentKeyboardSpeed;
    private bool _movementLocked;
    private GameManager _gameManager;

    public NavMeshAgent Agent => _agent;
    public bool IsMoving => _agent != null && (_agent.velocity.sqrMagnitude > 0.06f || _currentKeyboardSpeed > 0.1f);

    private void Awake()
    {
        _agent = GetComponent<NavMeshAgent>();
        _agent.updateRotation = false;
        _agent.speed = clickMoveSpeed;
        _gameManager = FindFirstObjectByType<GameManager>();
        if (viewCamera == null) viewCamera = Camera.main;
    }

    private void Update()
    {
        if (_movementLocked || (_gameManager != null && !_gameManager.IsPlaying)) return;
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;

        Vector2 move = ReadKeyboardMovement();
        if (move.sqrMagnitude > 0.001f)
        {
            MoveWithKeyboard(move);
            return;
        }

        _currentKeyboardSpeed = 0f;
        _agent.speed = clickMoveSpeed;
        _agent.isStopped = false;
        if (TryReadPointerClick(out Vector2 pointerPosition)) TrySetDestination(pointerPosition);
        FaceVelocity();
        UpdateTargetIndicator();
    }

    public void SetMovementLocked(bool locked)
    {
        _movementLocked = locked;
        if (locked && _agent != null && _agent.enabled && _agent.isOnNavMesh)
        {
            _agent.ResetPath();
            _agent.isStopped = true;
        }
        else if (!locked && _agent != null && _agent.enabled)
        {
            _agent.isStopped = false;
        }
    }

    public bool TrySetDestination(Vector3 worldPosition)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return false;
        if (!NavMesh.SamplePosition(worldPosition, out NavMeshHit hit, 0.45f, NavMesh.AllAreas)) return false;
        _agent.isStopped = false;
        _agent.speed = clickMoveSpeed;
        bool accepted = _agent.SetDestination(hit.position);
        if (accepted) ShowTargetIndicator(hit.position);
        return accepted;
    }

    public void DashStep(Vector3 direction, float distance)
    {
        if (_agent == null || !_agent.enabled || !_agent.isOnNavMesh) return;
        _agent.isStopped = false;
        _agent.ResetPath();
        _agent.Move(direction.normalized * distance);
    }

    private void MoveWithKeyboard(Vector2 input)
    {
        _agent.ResetPath(); // The agent remains the sole movement authority for both control schemes.
        _agent.isStopped = false;
        _agent.speed = keyboardMoveSpeed;
        Vector3 forward = viewCamera != null ? Vector3.ProjectOnPlane(viewCamera.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = viewCamera != null ? Vector3.ProjectOnPlane(viewCamera.transform.right, Vector3.up).normalized : Vector3.right;
        Vector3 direction = (right * input.x + forward * input.y).normalized;
        _currentKeyboardSpeed = Mathf.MoveTowards(_currentKeyboardSpeed, keyboardMoveSpeed, acceleration * Time.deltaTime);
        _agent.Move(direction * _currentKeyboardSpeed * Time.deltaTime);
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
        }
        HideTargetIndicator();
    }

    private void FaceVelocity()
    {
        Vector3 planarVelocity = Vector3.ProjectOnPlane(_agent.velocity, Vector3.up);
        if (planarVelocity.sqrMagnitude < 0.025f) return;
        Quaternion targetRotation = Quaternion.LookRotation(planarVelocity.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    private Vector2 ReadKeyboardMovement()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null) return Vector2.zero;
        float x = (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed ? 1f : 0f)
                  - (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f)
                  - (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f);
        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
    }

    private bool TryReadPointerClick(out Vector2 position)
    {
        position = default;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            position = mouse.position.ReadValue();
            return true;
        }
        Touchscreen touchscreen = Touchscreen.current;
        if (touchscreen != null && touchscreen.primaryTouch.press.wasPressedThisFrame)
        {
            position = touchscreen.primaryTouch.position.ReadValue();
            return true;
        }
        return false;
    }

    private void TrySetDestination(Vector2 pointerPosition)
    {
        if (viewCamera == null) return;
        Ray ray = viewCamera.ScreenPointToRay(pointerPosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 250f, groundRayMask, QueryTriggerInteraction.Ignore)
            && hit.collider.GetComponentInParent<WalkableGround>() != null)
        {
            TrySetDestination(hit.point);
        }
    }

    private void ShowTargetIndicator(Vector3 position)
    {
        if (_targetIndicator == null)
        {
            if (targetIndicatorPrefab != null)
            {
                _targetIndicator = Instantiate(targetIndicatorPrefab);
            }
            else
            {
                _targetIndicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                _targetIndicator.name = "Move Target Ring";
                Collider collider = _targetIndicator.GetComponent<Collider>();
                if (collider != null) Destroy(collider);
                _targetIndicator.transform.localScale = new Vector3(0.62f, 0.015f, 0.62f);
            }
        }
        _targetIndicator.transform.position = position + Vector3.up * 0.035f;
        _targetIndicator.SetActive(true);
        _targetIndicatorTime = 0.75f;
    }

    private void HideTargetIndicator()
    {
        if (_targetIndicator != null) _targetIndicator.SetActive(false);
        _targetIndicatorTime = 0f;
    }

    private void UpdateTargetIndicator()
    {
        if (_targetIndicator == null) return;
        _targetIndicatorTime -= Time.deltaTime;
        if (_targetIndicatorTime <= 0f)
        {
            _targetIndicator.SetActive(false);
            return;
        }
        float pulse = 1f + Mathf.Sin((0.75f - _targetIndicatorTime) * 12f) * 0.12f;
        _targetIndicator.transform.localScale = new Vector3(0.62f * pulse, 0.015f, 0.62f * pulse);
    }
}
