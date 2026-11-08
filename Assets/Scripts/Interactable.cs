using UnityEngine;

[DisallowMultipleComponent]
public class Interactable : MonoBehaviour
{
    [SerializeField] private string prompt = "Inspect object";

    public string Prompt => prompt;

    public virtual bool CanInteract(Player player)
    {
        return isActiveAndEnabled && player != null;
    }

    public virtual void Interact(Player player)
    {
        if (CanInteract(player))
        {
            Debug.Log($"Interaction: {name} by {player.name}", this);
        }
    }
}
