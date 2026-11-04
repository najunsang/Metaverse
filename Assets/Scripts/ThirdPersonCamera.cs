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

    private InputAction lookAction;
    private float yaw;
    private float pitch;

    public Quaternion YawRotation => Quaternion.Euler(0f, yaw, 0f);
    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    private void OnEnable()
    {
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
        Vector3 position = pivot - rotation * Vector3.forward * distance;
        transform.SetPositionAndRotation(position, rotation);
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