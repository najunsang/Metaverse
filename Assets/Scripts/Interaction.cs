using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(Network), typeof(UIDocument))]
public class Interaction : MonoBehaviour
{
    private const float InteractionHeight = 1f;

    [SerializeField] private Camera aimCamera;
    [SerializeField, Min(0.1f)] private float interactionDistance = 2.5f;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[16];

    private Network network;
    private InputAction interactAction;
    private VisualElement promptContainer;
    private Label promptLabel;
    private Interactable displayedTarget;
    private Interactable heldTarget;

    private void OnEnable()
    {
        network = GetComponent<Network>();
        UIDocument document = GetComponent<UIDocument>();
        interactAction = InputSystem.actions?.FindAction("Player/Interact");

        if (aimCamera == null ||
            interactAction == null ||
            document.rootVisualElement == null)
        {
            Debug.LogError(
                "Interaction의 Aim Camera, Player/Interact 및 UI Document를 확인하세요.",
                this);
            enabled = false;
            return;
        }

        CreatePrompt(document.rootVisualElement);
    }

    private void OnDisable()
    {
        heldTarget = null;
        displayedTarget = null;
        promptContainer?.RemoveFromHierarchy();
        promptContainer = null;
    }

    private void LateUpdate()
    {
        if (!Application.isFocused ||
            !network.TryGetLocalInteractionPlayer(out Player player))
        {
            heldTarget = null;
            UpdatePrompt(null);
            return;
        }

        Interactable target = FindTarget(player);
        UpdatePrompt(target);

        if (interactAction.WasPressedThisFrame())
        {
            heldTarget = target;
        }

        if (heldTarget != target)
        {
            heldTarget = null;
        }

        if (heldTarget != null && interactAction.WasPerformedThisFrame())
        {
            Interactable completedTarget = heldTarget;
            heldTarget = null;
            completedTarget.Interact(player);
        }

        if (interactAction.WasReleasedThisFrame())
        {
            heldTarget = null;
        }
    }

    private Interactable FindTarget(Player player)
    {
        Transform playerRoot = player.transform;
        Vector3 origin = playerRoot.position + Vector3.up * InteractionHeight;
        Ray cameraRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float cameraRange = Vector3.Distance(cameraRay.origin, origin) + interactionDistance;

        if (!TryGetClosestHit(cameraRay, cameraRange, playerRoot, out RaycastHit aimedHit))
        {
            return null;
        }

        Interactable target = aimedHit.collider.GetComponentInParent<Interactable>();
        if (target == null || !target.CanInteract(player))
        {
            return null;
        }

        Vector3 toHit = aimedHit.point - origin;
        float distance = toHit.magnitude;
        if (distance > interactionDistance)
        {
            return null;
        }

        if (distance > 0.001f &&
            TryGetClosestHit(new Ray(origin, toHit), distance, playerRoot, out RaycastHit obstruction) &&
            obstruction.collider.GetComponentInParent<Interactable>() != target)
        {
            return null;
        }

        return target;
    }

    internal bool CanReachChest(Transform playerRoot, BoxCollider hitbox)
    {
        Vector3 origin = playerRoot.position + Vector3.up * InteractionHeight;
        Vector3 toChest = hitbox.ClosestPoint(origin) - origin;
        float distance = toChest.magnitude;

        if (distance > interactionDistance)
        {
            return false;
        }

        return distance <= 0.001f ||
               !TryGetClosestHit(new Ray(origin, toChest), distance, playerRoot, out RaycastHit hit) ||
               hit.collider == hitbox;
    }


    private bool TryGetClosestHit(
        Ray ray,
        float maxDistance,
        Transform playerRoot,
        out RaycastHit closestHit)
    {
        RaycastHit[] hits = hitBuffer;
        int count = Physics.RaycastNonAlloc(
            ray, hits, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (count == hits.Length)
        {
            hits = Physics.RaycastAll(
                ray, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            count = hits.Length;
        }

        closestHit = default;
        float closestDistance = float.PositiveInfinity;

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];
            Collider collider = hit.collider;

            if (collider == null ||
                collider.transform.IsChildOf(playerRoot) ||
                hit.distance >= closestDistance)
            {
                continue;
            }

            closestHit = hit;
            closestDistance = hit.distance;
        }

        return closestHit.collider != null;
    }

    private void CreatePrompt(VisualElement root)
    {
        promptContainer = new VisualElement { pickingMode = PickingMode.Ignore };
        promptContainer.style.position = Position.Absolute;
        promptContainer.style.left = 0;
        promptContainer.style.right = 0;
        promptContainer.style.bottom = 48;
        promptContainer.style.alignItems = Align.Center;
        promptContainer.style.display = DisplayStyle.None;

        promptLabel = new Label
        {
            pickingMode = PickingMode.Ignore,
            enableRichText = false
        };
        promptLabel.style.fontSize = 18;
        promptLabel.style.color = Color.white;
        promptLabel.style.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 0.94f);
        promptLabel.style.paddingLeft = 12;
        promptLabel.style.paddingRight = 12;
        promptLabel.style.paddingTop = 6;
        promptLabel.style.paddingBottom = 6;

        promptContainer.Add(promptLabel);
        root.Add(promptContainer);
    }

    private void UpdatePrompt(Interactable target)
    {
        if (ReferenceEquals(displayedTarget, target))
        {
            return;
        }

        displayedTarget = target;
        promptContainer.style.display = target != null ? DisplayStyle.Flex : DisplayStyle.None;

        if (target != null)
        {
            promptLabel.text = $"[Hold E] {target.Prompt}";
        }
    }
}
