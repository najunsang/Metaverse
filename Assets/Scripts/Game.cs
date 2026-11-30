using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[DisallowMultipleComponent]
public class Game : MonoBehaviourPunCallbacks
{
    public const int MinimumPlayers = 2;
    internal const int ReconnectGraceSeconds = 60;

    private const int LobbyPhase = 0;
    private const int PlayingPhase = 1;
    
    private const int FinishedPhase = 2;
    private const double PhotonClockPeriod = 4294967.296d;
    private const string RoundDeadlineKey = "ti_round_deadline";
    private const string RoundOutcomeKey = "ti_round_outcome";
    private const string RoundPausedAtKey = "ti_round_paused_at";
    private const double NotPaused = -1d;

    public enum RoundOutcome
    {
        None = 0,
        TimeExpired = 1,
        TreasureSuccess = 2,
        PlayerLeft = 3
    }

    private enum RoundPresence { Present, Inactive, Left }

    [SerializeField, Range(1, 3600)]
    private int roundDurationSeconds = 600;

    private double nextRoundStateAttemptAt;

    private const string PhaseKey = "ti_phase";
    private const string RoomTokenKey = "ti_room_token";
    private const string RoundActorsKey = "ti_round_actors";
    private const string ReadyRoomKey = "ti_ready_room";
    private const string ReadyActorKey = "ti_ready_actor";

    public bool StartPending { get; private set; }
    public string StartError { get; private set; } = string.Empty;

    public bool HasStarted =>
        PhotonNetwork.InRoom &&
        (HasPhase(PhotonNetwork.CurrentRoom, PlayingPhase) ||
         HasPhase(PhotonNetwork.CurrentRoom, FinishedPhase));

    public bool IsLocalRoundParticipant
    {
        get
        {
            Photon.Realtime.Player player = PhotonNetwork.LocalPlayer;
            return PhotonNetwork.InRoom &&
                   player != null &&
                   Array.IndexOf(GetRoundActors(PhotonNetwork.CurrentRoom), player.ActorNumber) >= 0;
        }
    }

    public RoundOutcome Outcome => GetRoundOutcome(PhotonNetwork.CurrentRoom);

    public bool IsWaitingForReconnect
    {
        get
        {
            Room room = PhotonNetwork.CurrentRoom;
            return HasPhase(room, PlayingPhase) && (GetPausedAt(room) >= 0d || GetPresence(room) == RoundPresence.Inactive);
        }
    }

    public int ReconnectSecondsRemaining
    {
        get
        {
            double pausedAt = GetPausedAt(PhotonNetwork.CurrentRoom);
            return pausedAt < 0d ? ReconnectGraceSeconds : Mathf.CeilToInt((float)Math.Max(0d,
                ReconnectGraceSeconds - GetTimeDifference(PhotonNetwork.Time, pausedAt)));
        }
    }

    public double SecondsRemaining =>
        TryGetRoundClock(PhotonNetwork.CurrentRoom, out _, out double remaining)
            ? Math.Max(0d, remaining)
            : 0d;

    internal static RoundOutcome GetRoundOutcome(Room room)
    {
        if (!HasPhase(room, FinishedPhase) ||
            !room.CustomProperties.TryGetValue(RoundOutcomeKey, out object value) ||
            value is not int outcome)
        {
            return RoundOutcome.None;
        }

        return (RoundOutcome)outcome;
    }

    public int ReadyPlayerCount => CountReadyPlayers(PhotonNetwork.CurrentRoom);

    public bool CanStartRound => CanRequestStart && ReadyPlayerCount >= MinimumPlayers;

    private const string RoundTokenKey = "ti_round_token";

    public bool IsLocalRoundPlaying
    {
        get
        {
            Photon.Realtime.Player player = PhotonNetwork.LocalPlayer;
            return PhotonNetwork.InRoom &&
                   player != null &&
                   TryGetPlayingRound(PhotonNetwork.CurrentRoom, player.ActorNumber, out _);
        }
    }

    internal static int[] GetRoundActors(Room room)
    {
        if (room != null &&
            room.CustomProperties.TryGetValue(RoundActorsKey, out object roster) &&
            roster is int[] actors)
        {
            return actors;
        }

        return Array.Empty<int>();
    }

    internal static bool TryGetPlayingRound(Room room, int actorNumber, out string token)
    {
        token = null;
        return Array.IndexOf(GetRoundActors(room), actorNumber) >= 0 &&
               TryGetOpenRound(room, out token);
    }

    internal static bool TryGetOpenRound(Room room, out string token)
    {
        if (TryGetRoundClock(room, out token, out double remaining) && remaining > 0d
            && GetPausedAt(room) < 0d && GetPresence(room) == RoundPresence.Present)
        {
            return true;
        }

        token = null;
        return false;
    }

    private static bool TryGetRoundClock(Room room, out string token, out double remaining)
    {
        token = null;
        remaining = 0d;

        if (!HasPhase(room, PlayingPhase) ||
            !room.CustomProperties.TryGetValue(RoundTokenKey, out object tokenValue) ||
            tokenValue is not string roundToken || string.IsNullOrEmpty(roundToken) ||
            !room.CustomProperties.TryGetValue(RoundDeadlineKey, out object deadlineValue) ||
            deadlineValue is not double deadline)
        {
            return false;
        }

        token = roundToken;
        double pausedAt = GetPausedAt(room);
        remaining = GetTimeDifference(deadline, pausedAt >= 0d ? pausedAt : PhotonNetwork.Time);
        return true;
    }

    private static double GetTimeDifference(double later, double earlier)
    {
        double remaining = later - earlier;

        // Photon 시간이 범위 끝에서 0으로 돌아가는 경우를 보정한다.
        if (remaining > PhotonClockPeriod / 2d)
        {
            remaining -= PhotonClockPeriod;
        }
        else if (remaining < -PhotonClockPeriod / 2d)
        {
            remaining += PhotonClockPeriod;
        }

        return remaining;
    }

    internal static Hashtable CreatePlayingRoundExpectation(string token) => ExpectPlayingRound(token, NotPaused);

    private static Hashtable ExpectPlayingRound(string token, double pausedAt)
    {
        return new Hashtable
        {
            [PhaseKey] = PlayingPhase,
            [RoundTokenKey] = token,
            [RoundPausedAtKey] = pausedAt
        };
    }


    private bool CanRequestStart =>
        !StartPending &&
        PhotonNetwork.InRoom &&
        !PhotonNetwork.OfflineMode &&
        PhotonNetwork.IsConnectedAndReady &&
        PhotonNetwork.IsMasterClient &&
        HasPhase(PhotonNetwork.CurrentRoom, LobbyPhase);

    public static Hashtable CreateLobbyProperties()
    {
        return new Hashtable
        {
            [PhaseKey] = LobbyPhase,
            [RoundTokenKey] = string.Empty,
            [RoundPausedAtKey] = NotPaused,
            [TreasureSpawnLayout.RoomKey] = new Hashtable(),
            [RoomTokenKey] = Guid.NewGuid().ToString("N")
        };
    }

    internal static bool IsResetLobby(Hashtable changedProperties)
    {
        return changedProperties.ContainsKey(RoomTokenKey) &&
               HasPhase(PhotonNetwork.CurrentRoom, LobbyPhase);
    }

    public override void OnEnable()
    {
        base.OnEnable();
        PhotonNetwork.NetworkingClient.OpResponseReceived += OnOperationResponse;
    }

    public override void OnDisable()
    {
        PhotonNetwork.NetworkingClient.OpResponseReceived -= OnOperationResponse;
        base.OnDisable();
        ResetStartRequest();
    }

    public bool MarkLocalAvatarReady()
    {
        Room room = PhotonNetwork.CurrentRoom;
        Photon.Realtime.Player player = PhotonNetwork.LocalPlayer;

        if (!PhotonNetwork.InRoom ||
            player == null ||
            !HasPhase(room, LobbyPhase) ||
            !TryGetRoomToken(room, out string token))
        {
            return false;
        }

        return player.SetCustomProperties(new Hashtable
        {
            [ReadyRoomKey] = token,
            [ReadyActorKey] = player.ActorNumber
        });
    }

    public void RequestStartRound()
    {
        if (!CanRequestStart)
        {
            return;
        }

        Room room = PhotonNetwork.CurrentRoom;
        var readyActors = new List<int>(MinimumPlayers);

        if (CountReadyPlayers(room, readyActors) < MinimumPlayers)
        {
            return;
        }

        int duration = Mathf.Clamp(roundDurationSeconds, 1, 3600);
        var changes = new Hashtable
        {
            [PhaseKey] = PlayingPhase,
            [RoundActorsKey] = readyActors.ToArray(),
            [RoundTokenKey] = Guid.NewGuid().ToString("N"),
            [RoundDeadlineKey] = (PhotonNetwork.Time + duration) % PhotonClockPeriod,
            [RoundPausedAtKey] = NotPaused,
            [RoundOutcomeKey] = (int)RoundOutcome.None
        };

        if (!TryGetComponent<TreasureCollection>(out var treasureCollection) ||
            !treasureCollection.TrySeedRound(changes))
        {
            StartError = "Check Treasure Collection: chest IDs, colliders, or spawn points are misconfigured.";
            return;
        }

        if (!TryGetComponent<Coop>(out var coop) || !coop.TrySeedRound(changes))
        {
            StartError = "Assign two separate trigger plates and a door to Coop on PhotonSession.";
            return;
        }

        var expected = new Hashtable
        {
            [PhaseKey] = LobbyPhase
        };

        StartError = string.Empty;
        StartPending = room.SetCustomProperties(changes, expected);

        if (!StartPending)
        {
            StartError = "Could not send the start request. Try again.";
        }
    }

    public bool RequestRoundReset()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (StartPending || !CanRequestRoundEnd || !HasPhase(room, FinishedPhase) ||
            !room.CustomProperties.TryGetValue(RoundTokenKey, out object value) ||
            value is not string token || string.IsNullOrEmpty(token) ||
            !TryGetComponent<TreasureCollection>(out var treasures))
        {
            return false;
        }

        var changes = CreateLobbyProperties();
        changes[RoundActorsKey] = Array.Empty<int>();
        changes[RoundDeadlineKey] = 0d;
        changes[RoundOutcomeKey] = (int)RoundOutcome.None;
        treasures.ClearRound(changes);
        Coop.ClearRound(changes);

        var expected = new Hashtable { [PhaseKey] = FinishedPhase, [RoundTokenKey] = token };
        StartError = string.Empty;
        StartPending = room.SetCustomProperties(changes, expected);
        if (!StartPending)
        {
            StartError = "Could not send the round reset request. Try again.";
        }

        return StartPending;
    }

    private bool CanRequestRoundEnd =>
        isActiveAndEnabled &&
        PhotonNetwork.InRoom &&
        !PhotonNetwork.OfflineMode &&
        PhotonNetwork.IsConnectedAndReady &&
        PhotonNetwork.IsMasterClient;

    private void Update()
    {
        if (!CanRequestRoundEnd)
        {
            return;
        }

        Room room = PhotonNetwork.CurrentRoom;
        double now = Time.unscaledTimeAsDouble;

        if (now < nextRoundStateAttemptAt ||
            !TryGetRoundClock(room, out string token, out double remaining))
        {
            return;
        }

        double pausedAt = GetPausedAt(room);
        RoundPresence presence = GetPresence(room);
        double photonNow = PhotonNetwork.Time;
        if (remaining <= 0d)
        {
            nextRoundStateAttemptAt = now + 0.5d;
            RequestRoundEnd(room, token, RoundOutcome.TimeExpired, pausedAt: pausedAt);
        }
        else if (presence == RoundPresence.Left || presence == RoundPresence.Inactive && pausedAt >= 0d &&
                 GetTimeDifference(photonNow, pausedAt) >= ReconnectGraceSeconds)
        {
            nextRoundStateAttemptAt = now + 0.5d;
            RequestRoundEnd(room, token, RoundOutcome.PlayerLeft, pausedAt: pausedAt);
        }
        else if (presence == RoundPresence.Inactive && pausedAt < 0d)
        {
            nextRoundStateAttemptAt = now + 0.5d;
            room.SetCustomProperties(new Hashtable { [RoundPausedAtKey] = photonNow },
                ExpectPlayingRound(token, NotPaused));
        }
        else if (presence == RoundPresence.Present && pausedAt >= 0d)
        {
            nextRoundStateAttemptAt = now + 0.5d;
            room.SetCustomProperties(new Hashtable
            {
                [RoundPausedAtKey] = NotPaused,
                [RoundDeadlineKey] = (photonNow + remaining) % PhotonClockPeriod
            }, ExpectPlayingRound(token, pausedAt));
        }
    }

    private static double GetPausedAt(Room room) => room != null &&
        room.CustomProperties.TryGetValue(RoundPausedAtKey, out object value) && value is double pausedAt
        ? pausedAt : NotPaused;

    private static RoundPresence GetPresence(Room room)
    {
        int[] actors = GetRoundActors(room);
        if (actors.Length < MinimumPlayers)
            return RoundPresence.Left;

        bool inactive = false;
        foreach (int actor in actors)
        {
            var player = room.GetPlayer(actor);
            if (player == null)
                return RoundPresence.Left;

            inactive |= player.IsInactive;
        }

        return inactive ? RoundPresence.Inactive : RoundPresence.Present;
    }

    internal bool TryRequestTreasureSuccess(
        string requestedRoundToken, string treasureKey, int claimantActorNumber)
    {
        if (!CanRequestRoundEnd || string.IsNullOrEmpty(treasureKey) || claimantActorNumber <= 0)
        {
            return false;
        }

        Room room = PhotonNetwork.CurrentRoom;
        if (!TryGetOpenRound(room, out string token) || token != requestedRoundToken)
        {
            return false;
        }

        return RequestRoundEnd(
            room, token, RoundOutcome.TreasureSuccess, treasureKey, claimantActorNumber);
    }

    private static bool RequestRoundEnd(
        Room room, string token, RoundOutcome outcome,
        string treasureKey = null, int claimantActorNumber = 0, double pausedAt = NotPaused)
    {
        var changes = new Hashtable
        {
            [PhaseKey] = FinishedPhase,
            [RoundOutcomeKey] = (int)outcome
        };

        Hashtable expected = ExpectPlayingRound(token, pausedAt);
        if (treasureKey != null)
        {
            expected[treasureKey] = 0;
            changes[treasureKey] = claimantActorNumber;
        }

        return room.SetCustomProperties(changes, expected);
    }

    public override void OnJoinedRoom()
    {
        ResetStartRequest();
        CloseStartedRoom();
    }

    public override void OnRoomPropertiesUpdate(Hashtable changedProperties)
    {
        if (changedProperties.ContainsKey(PhaseKey))
        {
            ResetStartRequest();
        }

        RefreshRoomAvailability();
    }

    public override void OnMasterClientSwitched(Photon.Realtime.Player newMasterClient)
    {
        nextRoundStateAttemptAt = 0d;
        ResetStartRequest();
        RefreshRoomAvailability();
    }

    public override void OnLeftRoom()
    {
        ResetStartRequest();
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        ResetStartRequest();
    }

    private void OnOperationResponse(OperationResponse response)
    {
        if (StartPending &&
            response.OperationCode == Photon.Realtime.OperationCode.SetProperties &&
            response.ReturnCode != 0)
        {
            StartPending = false;
            StartError = $"Round request rejected ({response.ReturnCode}). Try again.";
        }
    }

    private void ResetStartRequest()
    {
        StartPending = false;
        StartError = string.Empty;
    }

    private void CloseStartedRoom()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (PhotonNetwork.IsMasterClient && HasStarted && room.IsOpen)
        {
            room.IsOpen = false;
        }
    }

    private void RefreshRoomAvailability()
    {
        Room room = PhotonNetwork.CurrentRoom;
        if (PhotonNetwork.IsMasterClient && HasPhase(room, LobbyPhase) && !room.IsOpen)
        {
            room.IsOpen = true;
        }
        else
        {
            CloseStartedRoom();
        }
    }

    private static int CountReadyPlayers(Room room, List<int> readyActors = null)
    {
        if (!TryGetRoomToken(room, out string token))
        {
            return 0;
        }

        int count = 0;
        foreach (Photon.Realtime.Player player in room.Players.Values)
        {
            if (player.IsInactive ||
                !player.CustomProperties.TryGetValue(ReadyRoomKey, out object roomValue) ||
                !Equals(roomValue, token) ||
                !player.CustomProperties.TryGetValue(ReadyActorKey, out object actorValue) ||
                !(actorValue is int actorNumber) ||
                actorNumber != player.ActorNumber)
            {
                continue;
            }

            count++;
            readyActors?.Add(actorNumber);
        }

        return count;
    }

    private static bool TryGetRoomToken(Room room, out string token)
    {
        token = null;

        if (room != null && room.CustomProperties.TryGetValue(RoomTokenKey, out object value))
        {
            token = value as string;
        }

        return !string.IsNullOrEmpty(token);
    }

    private static bool HasPhase(Room room, int expectedPhase)
    {
        return room != null &&
               room.CustomProperties.TryGetValue(PhaseKey, out object value) &&
               value is int currentPhase &&
               currentPhase == expectedPhase;
    }
}
