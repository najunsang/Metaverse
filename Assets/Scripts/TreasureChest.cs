using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public sealed class TreasureChest : Interactable
{
    [SerializeField, Min(1)] private int treasureId = 1;
    [SerializeField] private bool rare;
    [SerializeField] private bool finalTreasure;

    private TreasureCollection collection;

    internal int TreasureId => treasureId;
    internal bool IsRare => rare;
    internal bool IsFinalTreasure => finalTreasure;
    internal int Points => IsFinalTreasure ? 1000 : (rare ? 300 : 100);
    internal BoxCollider Hitbox => GetComponent<BoxCollider>();

    internal void Bind(TreasureCollection owner)
    {
        collection = owner;
    }

    public override bool CanInteract(Player player)
    {
        return base.CanInteract(player) &&
               collection != null &&
               collection.IsAvailable(this);
    }

    public override void Interact(Player player)
    {
        if (CanInteract(player))
        {
            collection.RequestClaim(this, player);
        }
    }
}
