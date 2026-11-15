using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Game), typeof(Interaction))]
public sealed class TreasureCollection : MonoBehaviourPunCallbacks, IOnEventCallback
{
    private const byte ClaimEventCode = 41;
    private const int Unclaimed = 0;

    [SerializeField] private TreasureChest[] chests = Array.Empty<TreasureChest>();

    private Interaction interaction;
    private Game game;
    private Coop coop;

    public override void OnEnable()
    {
        base.OnEnable();
        interaction = GetComponent<Interaction>();
        game = GetComponent<Game>();
        coop = GetComponent<Coop>();

        foreach (TreasureChest chest in chests)
        {
            if (chest != null)
            {
                chest.Bind(this);
            }
        }

        RefreshChests();
    }

    internal bool TrySeedRound(Hashtable changes)
    {
        if (!isActiveAndEnabled || !interaction.isActiveAndEnabled || chests.Length == 0)
        {
            return false;
        }

        int finalChestCount = 0;
        foreach (TreasureChest chest in chests)
        {
            if (chest == null || !chest.enabled || chest.TreasureId < 1 ||
                !chest.TryGetComponent<BoxCollider>(out var hitbox) ||
                !hitbox.enabled || hitbox.isTrigger)
            {
                return false;
            }

            string key = ChestKey(chest.TreasureId);
            if (changes.ContainsKey(key))
            {
                return false;
            }

            changes[key] = Unclaimed;
            if (chest.IsFinalTreasure)
            {
                finalChestCount++;
            }
        }

        return finalChestCount == 1;
    }

    internal bool IsAvailable(TreasureChest chest)
    {
        Photon.Realtime.Player localActor = PhotonNetwork.LocalPlayer;
        return localActor != null &&
               IsAvailable(chest, PhotonNetwork.CurrentRoom, localActor.ActorNumber);
    }

    private bool IsAvailable(TreasureChest chest, Room room, int actorNumber)
    {
        if (!isActiveAndEnabled ||
            !TryReadWinner(room, chest.TreasureId, out int winner) || winner != Unclaimed)
        {
            return false;
        }

        return !chest.IsFinalTreasure ||
               (coop != null && coop.TryGetUnlockParticipants(out int actorA, out int actorB) &&
                (actorNumber == actorA || actorNumber == actorB));
    }


    internal void RequestClaim(TreasureChest chest, Player player)
    {
        Photon.Realtime.Player localActor = PhotonNetwork.LocalPlayer;
        if (!IsAvailable(chest) || localActor == null ||
            !Game.TryGetPlayingRound(PhotonNetwork.CurrentRoom, localActor.ActorNumber, out string token) ||
            !player.TryGetComponent<PhotonView>(out var view) ||
            !view.IsMine || view.OwnerActorNr != localActor.ActorNumber)
        {
            return;
        }

        if (PhotonNetwork.IsMasterClient)
        {
            TryClaim(localActor.ActorNumber, token, chest.TreasureId, view.ViewID);
            return;
        }

        PhotonNetwork.RaiseEvent(
            ClaimEventCode,
            new object[] { token, chest.TreasureId, view.ViewID },
            new RaiseEventOptions { Receivers = ReceiverGroup.MasterClient },
            SendOptions.SendReliable);
    }

    public void OnEvent(EventData photonEvent)
    {
        if (photonEvent.Code == ClaimEventCode &&
            photonEvent.CustomData is object[] request && request.Length == 3 &&
            request[0] is string token && request[1] is int treasureId &&
            request[2] is int viewId)
        {
            TryClaim(photonEvent.Sender, token, treasureId, viewId);
        }
    }

    private void TryClaim(int sender, string requestedToken, int treasureId, int viewId)
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (!PhotonNetwork.IsMasterClient ||
            !Game.TryGetPlayingRound(room, sender, out string currentToken) ||
            requestedToken != currentToken)
        {
            return;
        }

        Photon.Realtime.Player actor = room.GetPlayer(sender);
        PhotonView view = PhotonView.Find(viewId);
        TreasureChest chest = Array.Find(
            chests, item => item != null && item.TreasureId == treasureId);

        if (actor == null || actor.IsInactive ||
            view == null || view.OwnerActorNr != sender ||
            !view.TryGetComponent<PunPlayerAvatar>(out var avatar) ||
            !avatar.isActiveAndEnabled ||
            chest == null || !chest.isActiveAndEnabled || !IsAvailable(chest, room, sender) ||
            !interaction.CanReachChest(avatar.transform, chest.Hitbox))
        {
            return;
        }

        string key = ChestKey(treasureId);
        if (chest.IsFinalTreasure)
        {
            game.TryRequestTreasureSuccess(currentToken, key, sender);
            return;
        }
        Hashtable expected = Game.CreatePlayingRoundExpectation(currentToken);
        expected[key] = Unclaimed;

        room.SetCustomProperties(new Hashtable { [key] = sender }, expected);
    }

    public IEnumerable<(int TreasureId, int ActorNumber, int Points)> GetConfirmedAwards()
    {
        Room room = PhotonNetwork.CurrentRoom;
        foreach (TreasureChest chest in chests)
        {
            if (chest == null ||
                !TryReadWinner(room, chest.TreasureId, out int winner) || winner <= 0)
            {
                continue;
            }

            if (!chest.IsFinalTreasure)
            {
                yield return (chest.TreasureId, winner, chest.Points);
            }
            else if (Game.GetRoundOutcome(room) == Game.RoundOutcome.TreasureSuccess &&
                     coop != null && coop.TryGetUnlockParticipants(out int actorA, out int actorB))
            {
                yield return (chest.TreasureId, actorA, chest.Points);
                yield return (chest.TreasureId, actorB, chest.Points);
            }
        }
    }


    public override void OnJoinedRoom() => RefreshChests();
    public override void OnLeftRoom() => RefreshChests();
    public override void OnDisconnected(DisconnectCause cause) => RefreshChests();
    public override void OnRoomPropertiesUpdate(Hashtable changedProperties) => RefreshChests();

    private void RefreshChests()
    {
        Room room = PhotonNetwork.CurrentRoom;
        foreach (TreasureChest chest in chests)
        {
            if (chest == null)
            {
                continue;
            }

            bool claimed = TryReadWinner(room, chest.TreasureId, out int winner) && winner > 0;
            if (chest.gameObject.activeSelf == !claimed)
            {
                continue;
            }

            chest.gameObject.SetActive(!claimed);
            if (claimed)
            {
                string message = chest.IsFinalTreasure
                    ? $"Final treasure {chest.TreasureId} opened by actor {winner}."
                    : $"Treasure {chest.TreasureId} claimed by actor {winner} ({chest.Points} points).";

                Debug.Log(message, chest);
            }
        }
    }

    private static bool TryReadWinner(Room room, int treasureId, out int winner)
    {
        winner = Unclaimed;
        if (room == null || !room.CustomProperties.TryGetValue(ChestKey(treasureId), out object value) ||
            value is not int actorNumber)
        {
            return false;
        }

        winner = actorNumber;
        return true;
    }

    private static string ChestKey(int treasureId) => $"ti_treasure_{treasureId}";
}