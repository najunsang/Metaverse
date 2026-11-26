using System;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Game))]
public class Coop : MonoBehaviourPunCallbacks
{
    private const string PlateAKey = "ti_plate_a_actor";
    private const string PlateBKey = "ti_plate_b_actor";
    private const string UnlockAKey = "ti_unlock_a_actor";
    private const string UnlockBKey = "ti_unlock_b_actor";
    private const double SampleInterval = 0.1d;

    [SerializeField] private BoxCollider plateA;
    [SerializeField] private BoxCollider plateB;
    [SerializeField] private GameObject lockedDoor;
    [SerializeField] private GameObject plateAIndicator;
    [SerializeField] private GameObject plateBIndicator;

    private double nextSampleAt;

    internal Transform GateTransform => lockedDoor != null ? lockedDoor.transform : null;

    private bool PlatesAreConfigured =>
        IsUsablePlate(plateA) && IsUsablePlate(plateB) && plateA != plateB;

    public override void OnEnable()
    {
        base.OnEnable();
        nextSampleAt = 0d;
        RefreshScene(PhotonNetwork.CurrentRoom);
    }

    internal bool TrySeedRound(Hashtable changes)
    {
        if (!isActiveAndEnabled || !PlatesAreConfigured || lockedDoor == null ||
            plateA.bounds.Intersects(plateB.bounds))
        {
            return false;
        }

        ClearRound(changes);
        return true;
    }

    internal static void ClearRound(Hashtable changes)
    {
        changes[PlateAKey] = 0;
        changes[PlateBKey] = 0;
        changes[UnlockAKey] = 0;
        changes[UnlockBKey] = 0;
    }

    public bool TryGetUnlockParticipants(out int actorA, out int actorB)
    {
        return TryReadUnlockParticipants(PhotonNetwork.CurrentRoom, out actorA, out actorB);
    }

    private void LateUpdate()
    {
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient ||
            !PhotonNetwork.IsConnectedAndReady || PhotonNetwork.OfflineMode)
        {
            return;
        }

        double now = Time.unscaledTimeAsDouble;
        if (now < nextSampleAt)
        {
            return;
        }

        nextSampleAt = now + SampleInterval;
        Room room = PhotonNetwork.CurrentRoom;
        if (!PlatesAreConfigured || !Game.TryGetOpenRound(room, out string token))
        {
            return;
        }

        ReadOccupants(room, out int actorA, out int actorB);
        PublishOccupancy(room, token, actorA, actorB);
    }

    private void ReadOccupants(Room room, out int actorA, out int actorB)
    {
        actorA = 0;
        actorB = 0;
        int[] roundActors = Game.GetRoundActors(room);

        foreach (PhotonView view in PhotonNetwork.PhotonViewCollection)
        {
            if (view == null ||
                !view.TryGetComponent<PunPlayerAvatar>(out var avatar) ||
                !avatar.isActiveAndEnabled)
            {
                continue;
            }

            int actorNumber = view.OwnerActorNr;
            if (actorNumber <= 0 || view.CreatorActorNr != actorNumber ||
                Array.IndexOf(roundActors, actorNumber) < 0)
            {
                continue;
            }

            Photon.Realtime.Player owner = room.GetPlayer(actorNumber);
            if (owner == null || owner.IsInactive)
            {
                continue;
            }

            Vector3 feet = avatar.transform.position;
            if (ContainsPoint(plateA, feet))
            {
                actorA = actorA == 0 ? actorNumber : Math.Min(actorA, actorNumber);
            }
            else if (ContainsPoint(plateB, feet))
            {
                actorB = actorB == 0 ? actorNumber : Math.Min(actorB, actorNumber);
            }
        }
    }

    private static void PublishOccupancy(Room room, string token, int actorA, int actorB)
    {
        bool unlockNow = actorA > 0 && actorB > 0 && actorA != actorB &&
                         ReadActor(room, UnlockAKey) == 0 && ReadActor(room, UnlockBKey) == 0;

        if (!unlockNow && ReadActor(room, PlateAKey) == actorA &&
                          ReadActor(room, PlateBKey) == actorB)
        {
            return;
        }

        var changes = new Hashtable
        {
            [PlateAKey] = actorA,
            [PlateBKey] = actorB
        };

        Hashtable expected = Game.CreatePlayingRoundExpectation(token);
        if (unlockNow)
        {
            expected[UnlockAKey] = 0;
            expected[UnlockBKey] = 0;
            changes[UnlockAKey] = actorA;
            changes[UnlockBKey] = actorB;
        }

        room.SetCustomProperties(changes, expected);
    }

    public override void OnJoinedRoom() => RefreshScene(PhotonNetwork.CurrentRoom);

    public override void OnRoomPropertiesUpdate(Hashtable changedProperties) =>
        RefreshScene(PhotonNetwork.CurrentRoom);

    public override void OnLeftRoom() => RefreshScene(null);

    public override void OnDisconnected(DisconnectCause cause) => RefreshScene(null);

    public override void OnMasterClientSwitched(Photon.Realtime.Player newMasterClient)
    {
        nextSampleAt = 0d;
        RefreshScene(PhotonNetwork.CurrentRoom);
    }

    private void RefreshScene(Room room)
    {
        bool playing = Game.TryGetOpenRound(room, out _);
        if (plateAIndicator != null)
        {
            plateAIndicator.SetActive(playing && ReadActor(room, PlateAKey) > 0);
        }

        if (plateBIndicator != null)
        {
            plateBIndicator.SetActive(playing && ReadActor(room, PlateBKey) > 0);
        }

        if (lockedDoor != null)
        {
            lockedDoor.SetActive(!TryReadUnlockParticipants(room, out _, out _));
        }
    }

    private static bool TryReadUnlockParticipants(Room room, out int actorA, out int actorB)
    {
        actorA = ReadActor(room, UnlockAKey);
        actorB = ReadActor(room, UnlockBKey);
        return actorA > 0 && actorB > 0 && actorA != actorB;
    }

    private static int ReadActor(Room room, string key)
    {
        return room != null && room.CustomProperties.TryGetValue(key, out object value) &&
               value is int actorNumber ? actorNumber : 0;
    }

    private static bool IsUsablePlate(BoxCollider plate)
    {
        return plate != null && plate.enabled && plate.isTrigger &&
               plate.gameObject.activeInHierarchy;
    }

    private static bool ContainsPoint(BoxCollider plate, Vector3 worldPoint)
    {
        Vector3 offset = plate.transform.InverseTransformPoint(worldPoint) - plate.center;
        Vector3 halfSize = plate.size * 0.5f;

        return Mathf.Abs(offset.x) <= halfSize.x &&
               Mathf.Abs(offset.y) <= halfSize.y &&
               Mathf.Abs(offset.z) <= halfSize.z;
    }
}
