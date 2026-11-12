using System;
using System.Collections.Generic;
using ExitGames.Client.Photon;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(TreasureCollection))]
public sealed class RoundScores : MonoBehaviourPunCallbacks
{
    private TreasureCollection treasures;

    public IReadOnlyList<(int ActorNumber, int Points, int Rank)> Standings { get; private set; }
        = Array.Empty<(int ActorNumber, int Points, int Rank)>();

    public IReadOnlyList<(int ActorNumber, int Points, int Rank)> FinalStandings =>
        Game.GetRoundOutcome(PhotonNetwork.CurrentRoom) != Game.RoundOutcome.None
            ? Standings
            : Array.Empty<(int ActorNumber, int Points, int Rank)>();
    public event Action StandingsChanged;

    public override void OnEnable()
    {
        treasures = GetComponent<TreasureCollection>();
        base.OnEnable();
        RebuildStandings();
    }

    public override void OnDisable()
    {
        base.OnDisable();
        ClearStandings();
    }

    public override void OnJoinedRoom() => RebuildStandings();

    public override void OnRoomPropertiesUpdate(Hashtable changedProperties) => RebuildStandings();

    public override void OnLeftRoom() => ClearStandings();

    public override void OnDisconnected(DisconnectCause cause) => ClearStandings();

    private void RebuildStandings()
    {
        int[] roundActors = Game.GetRoundActors(PhotonNetwork.CurrentRoom);
        if (roundActors.Length == 0)
        {
            ClearStandings();
            return;
        }

        var pointsByActor = new Dictionary<int, int>(roundActors.Length);
        foreach (int actorNumber in roundActors)
        {
            pointsByActor[actorNumber] = 0;
        }

        foreach (var award in treasures.GetConfirmedAwards())
        {
            if (pointsByActor.TryGetValue(award.ActorNumber, out int currentPoints))
            {
                pointsByActor[award.ActorNumber] = currentPoints + award.Points;
            }
        }

        var ordered = new List<KeyValuePair<int, int>>(pointsByActor);
        ordered.Sort((left, right) =>
        {
            int byPoints = right.Value.CompareTo(left.Value);
            return byPoints != 0 ? byPoints : left.Key.CompareTo(right.Key);
        });

        var standings = new List<(int ActorNumber, int Points, int Rank)>(ordered.Count);
        int rank = 0;

        for (int i = 0; i < ordered.Count; i++)
        {
            var player = ordered[i];
            if (i == 0 || player.Value != ordered[i - 1].Value)
            {
                rank = i + 1;
            }

            standings.Add((player.Key, player.Value, rank));
        }

        Standings = standings.AsReadOnly();
        StandingsChanged?.Invoke();
    }

    private void ClearStandings()
    {
        if (Standings.Count == 0)
        {
            return;
        }

        Standings = Array.Empty<(int ActorNumber, int Points, int Rank)>();
        StandingsChanged?.Invoke();
    }
}