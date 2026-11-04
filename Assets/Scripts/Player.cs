using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class Player : MonoBehaviour
{
    private const float Gravity = -9.81f;
    private const float GroundedVerticalSpeed = -2f;

    [SerializeField, Min(0f)] private float walkSpeed = 3.5f;
    [SerializeField, Min(0f)] private float runSpeed = 6f;
    [SerializeField] private ThirdPersonCamera movementCamera;


    private CharacterController controller;
    private InputAction moveAction;
    private InputAction sprintAction;
    private float verticalSpeed;

    public bool IsSprinting { get; private set; }

    public void SetMovementCamera(ThirdPersonCamera camera)
    {
        movementCamera = camera;
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        InputActionAsset actions = InputSystem.actions;
        moveAction = actions?.FindAction("Player/Move");
        sprintAction = actions?.FindAction("Player/Sprint");

        if (moveAction == null || sprintAction == null)
        {
            Debug.LogError(
                "프로젝트 입력 액션에서 Player/Move와 Player/Sprint를 확인하세요.",
                this);
            enabled = false;
        }
    }

    private void Update()
    {
        Vector2 moveInput = moveAction.ReadValue<Vector2>();
        Vector3 moveDirection = Vector3.ClampMagnitude(
            new Vector3(moveInput.x, 0f, moveInput.y),
            1f);

        if (movementCamera != null && movementCamera.isActiveAndEnabled)
        {
            moveDirection = movementCamera.YawRotation * moveDirection;
        }

        if (moveDirection.sqrMagnitude > 0.0001f)
        {
            transform.rotation = Quaternion.LookRotation(moveDirection);
        }

        float deltaTime = Time.deltaTime;
        IsSprinting = sprintAction.IsPressed();
        float speed = IsSprinting ? runSpeed : walkSpeed;

        verticalSpeed = controller.isGrounded
            ? GroundedVerticalSpeed
            : verticalSpeed + Gravity * deltaTime;

        Vector3 velocity = moveDirection * speed + Vector3.up * verticalSpeed;
        controller.Move(velocity * deltaTime);
    }
}