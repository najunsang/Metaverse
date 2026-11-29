using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)]
public class ThirdPersonCamera : MonoBehaviour
{
    private const float MinPitch = -10f;
    private const float MaxPitch = 65f;

    [SerializeField] private Transform target;
    [SerializeField, Min(0f)] private float pivotHeight = 1.5f;
    [SerializeField, Min(0.1f)] private float distance = 5f;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField, Min(0.05f)] private float collisionRadius = 0.18f;
    [SerializeField, Min(0.1f)] private float distanceRecoverySpeed = 7f;

    private readonly RaycastHit[] obstacleHits = new RaycastHit[24];
    private InputAction lookAction;
    private Camera viewCamera;
    private float yaw;
    private float pitch;
    private float currentDistance;
    private bool hasResolvedDistance;

    public Quaternion YawRotation => Quaternion.Euler(0f, yaw, 0f);
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
        hasResolvedDistance = false;
    }

    private void OnEnable()
    {
        viewCamera = GetComponent<Camera>();
        hasResolvedDistance = false;
        lookAction = InputSystem.actions?.FindAction("Player/Look");

        if (target == null || lookAction == null)
        {
            Debug.LogError(
                "Third Person Camera의 Target과 프로젝트 입력 액션 Player/Look을 확인하세요.",
                this);
            enabled = false;
            return;
        }

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = Mathf.Clamp(Mathf.DeltaAngle(0f, angles.x), MinPitch, MaxPitch);
        ReleaseCursor();
    }

    private void Update()
    {
        if (!Application.isFocused)
        {
            return;
        }

        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            ReleaseCursor();
            return;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            if (Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.Locked;
            }

            return;
        }

        if (lookAction.activeControl?.device is Mouse)
        {
            Vector2 mouseDelta = lookAction.ReadValue<Vector2>();
            yaw = Mathf.Repeat(yaw + mouseDelta.x * mouseSensitivity, 360f);
            pitch = Mathf.Clamp(
                pitch - mouseDelta.y * mouseSensitivity,
                MinPitch,
                MaxPitch);
        }
    }

    private void LateUpdate()
    {
        if (target == null)
        {
            enabled = false;
            return;
        }

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + Vector3.up * pivotHeight;
        Vector3 backwards = rotation * Vector3.back;
        float safeDistance = GetSafeDistance(pivot, backwards);
        if (!hasResolvedDistance || safeDistance < currentDistance)
        {
            currentDistance = safeDistance;
            hasResolvedDistance = true;
        }
        else
        {
            currentDistance = Mathf.MoveTowards(currentDistance, safeDistance,
                distanceRecoverySpeed * Time.deltaTime);
        }

        transform.SetPositionAndRotation(pivot + backwards * currentDistance, rotation);
    }

    private float GetSafeDistance(Vector3 pivot, Vector3 backwards)
    {
        float radius = collisionRadius;
        if (viewCamera != null && !viewCamera.orthographic)
        {
            float near = viewCamera.nearClipPlane;
            float halfHeight = near * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float halfWidth = halfHeight * viewCamera.aspect;
            radius = Mathf.Max(radius, new Vector3(halfWidth, halfHeight, near).magnitude);
        }

        RaycastHit[] hits = obstacleHits;
        int count = Physics.SphereCastNonAlloc(pivot, radius, backwards, hits, distance,
            obstacleMask, QueryTriggerInteraction.Ignore);
        if (count == hits.Length)
        {
            hits = Physics.SphereCastAll(pivot, radius, backwards, distance,
                obstacleMask, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        float nearest = distance;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.collider == null || hit.collider.transform.IsChildOf(target)
                || hit.collider.GetComponentInParent<Player>() != null)
                continue;

            nearest = Mathf.Min(nearest, Mathf.Max(0f, hit.distance - 0.03f));
        }

        return nearest;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && isActiveAndEnabled)
        {
            ReleaseCursor();
        }
    }

    private void OnDisable()
    {
        ReleaseCursor();
    }

    private static void ReleaseCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
