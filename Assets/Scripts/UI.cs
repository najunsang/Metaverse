using System.Text;
using Photon.Pun;
using UnityEngine;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
[RequireComponent(typeof(UIDocument), typeof(Game), typeof(RoundScores))]
public class UI : MonoBehaviour
{
    private Game game;
    private RoundScores scores;
    private Coop coop;
    private Network network;
    private TreasureCollection treasures;
    private RoundFeedback feedback;
    private Label scoreLabel;
    private VisualElement gameplayHud;
    private Label timerLabel;
    private Label missionLabel;
    private VisualElement noticeRow;
    private Label noticeLabel;
    private int displayedSeconds;
    private int previousPoints;
    private float noticeUntil;
    private bool doorWasOpen;

    private VisualElement resultsView;
    private Label resultTitle;
    private Label resultStandings;
    private Label resultStatus;
    private Button replayButton;
    private Button resultLeaveButton;
    private Game.RoundOutcome shownResult;
    private float resultShownAt;

    internal bool ShowsRoundResults =>
        isActiveAndEnabled && resultsView != null &&
        game.IsLocalRoundParticipant && game.Outcome != Game.RoundOutcome.None;

    private void OnEnable()
    {
        game = GetComponent<Game>();
        scores = GetComponent<RoundScores>();
        coop = GetComponent<Coop>();
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        if (root == null)
        {
            Debug.LogError("PhotonSession의 UI Document와 Panel Settings를 확인하세요.", this);
            enabled = false;
            return;
        }

        scoreLabel = CreateHudLabel();
        scoreLabel.style.position = Position.Absolute;
        scoreLabel.style.top = 16;
        scoreLabel.style.left = 16;
        root.Add(scoreLabel);

        gameplayHud = new VisualElement { pickingMode = PickingMode.Ignore };
        gameplayHud.style.position = Position.Absolute;
        gameplayHud.style.top = 0;
        gameplayHud.style.right = 0;
        gameplayHud.style.bottom = 0;
        gameplayHud.style.left = 0;
        gameplayHud.style.display = DisplayStyle.None;
        root.Add(gameplayHud);

        timerLabel = CreateHudLabel();
        timerLabel.style.fontSize = 24;
        AddCenteredRow(gameplayHud, timerLabel, 16, fromBottom: false);

        missionLabel = CreateHudLabel();
        missionLabel.style.position = Position.Absolute;
        missionLabel.style.top = 16;
        missionLabel.style.right = 16;
        gameplayHud.Add(missionLabel);

        noticeLabel = CreateHudLabel();
        noticeRow = AddCenteredRow(gameplayHud, noticeLabel, 100, fromBottom: true);
        noticeRow.style.display = DisplayStyle.None;

        displayedSeconds = -1;
        previousPoints = -1;
        noticeUntil = 0f;
        doorWasOpen = false;

        network = GetComponent<Network>();
        treasures = GetComponent<TreasureCollection>();
        feedback = new RoundFeedback(transform, root, coop != null ? coop.GateTransform : null);
        if (treasures != null)
        {
            treasures.ChestClaimed += OnChestClaimed;
        }

        shownResult = Game.RoundOutcome.None;
        CreateResultsView(root);

        scores.StandingsChanged += RefreshScores;
        RefreshScores();
    }

    private void OnDisable()
    {
        if (scores != null)
        {
            scores.StandingsChanged -= RefreshScores;
        }

        if (treasures != null)
        {
            treasures.ChestClaimed -= OnChestClaimed;
        }

        feedback?.Dispose();
        feedback = null;

        scoreLabel?.RemoveFromHierarchy();
        gameplayHud?.RemoveFromHierarchy();
        resultsView?.RemoveFromHierarchy();
        scoreLabel = null;
        gameplayHud = null;
        timerLabel = null;
        missionLabel = null;
        noticeRow = null;
        noticeLabel = null;
        resultsView = null;
        resultTitle = null;
        resultStandings = null;
        resultStatus = null;
        replayButton = null;
        resultLeaveButton = null;
    }

    private void Update()
    {
        RefreshResultsView();

        bool showHud = game.IsLocalRoundParticipant && game.Outcome == Game.RoundOutcome.None;
        gameplayHud.style.display = showHud ? DisplayStyle.Flex : DisplayStyle.None;

        if (!showHud)
        {
            displayedSeconds = -1;
            noticeUntil = 0f;
            doorWasOpen = false;
            if (game.Outcome == Game.RoundOutcome.None)
            {
                feedback.ResetRound();
            }

            return;
        }

        int seconds = Mathf.CeilToInt((float)game.SecondsRemaining);
        if (seconds != displayedSeconds)
        {
            displayedSeconds = seconds;
            timerLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        bool doorOpen = coop != null && coop.TryGetUnlockParticipants(out _, out _);
        feedback.SetGateUnlocked(doorOpen);
        feedback.UpdatePickup();
        missionLabel.text = doorOpen
            ? "Mission\nFind the final treasure."
            : "Mission\nStand on separate plates.";
        if (doorOpen && !doorWasOpen)
        {
            ShowNotice("Ancient gate unlocked.");
        }

        doorWasOpen = doorOpen;
        noticeRow.style.display = Time.unscaledTime < noticeUntil
            ? DisplayStyle.Flex
            : DisplayStyle.None;
    }

    private void OnChestClaimed(TreasureChest chest, int winner)
    {
        if (!chest.IsFinalTreasure && game.IsLocalRoundPlaying &&
            PhotonNetwork.LocalPlayer?.ActorNumber == winner)
        {
            feedback.ShowPickup(chest.transform.position + Vector3.up * 0.65f, chest.Points, chest.IsRare);
        }
    }

    private void RefreshScores()
    {
        Photon.Realtime.Player localPlayer = PhotonNetwork.LocalPlayer;
        Game.RoundOutcome outcome = game.Outcome;
        bool finished = outcome != Game.RoundOutcome.None;
        var standings = finished ? scores.FinalStandings : scores.Standings;

        if (localPlayer == null || !game.IsLocalRoundParticipant || standings.Count == 0)
        {
            previousPoints = -1;
            scoreLabel.style.display = DisplayStyle.None;
            resultStandings.text = "Waiting for final standings...";
            return;
        }

        var text = new StringBuilder(finished ? "Final standings" : "Standings");

        foreach (var entry in standings)
        {
            text.Append('\n').Append('#').Append(entry.Rank).Append("  ");

            if (entry.ActorNumber == localPlayer.ActorNumber)
            {
                text.Append("You");
                if (!finished && previousPoints >= 0 && entry.Points > previousPoints)
                {
                    ShowNotice($"+{entry.Points - previousPoints} points");
                }

                previousPoints = entry.Points;
            }
            else
            {
                text.Append("Player ").Append(entry.ActorNumber);
            }

            text.Append("  ").Append(entry.Points).Append(" pts");
        }

        if (finished)
        {
            resultStandings.text = text.ToString();
            scoreLabel.style.display = DisplayStyle.None;
        }
        else
        {
            scoreLabel.text = text.ToString();
            scoreLabel.style.display = DisplayStyle.Flex;
        }
    }

    private void CreateResultsView(VisualElement root)
    {
        resultsView = new VisualElement();
        resultsView.style.position = Position.Absolute;
        resultsView.style.top = 0;
        resultsView.style.right = 0;
        resultsView.style.bottom = 0;
        resultsView.style.left = 0;
        resultsView.style.justifyContent = Justify.Center;
        resultsView.style.alignItems = Align.Center;
        resultsView.style.backgroundColor = new Color(0.02f, 0.04f, 0.06f, 0.72f);
        resultsView.style.display = DisplayStyle.None;

        var card = new VisualElement();
        card.style.width = Length.Percent(92);
        card.style.maxWidth = 440;
        card.style.paddingTop = 20;
        card.style.paddingBottom = 20;
        card.style.paddingLeft = 20;
        card.style.paddingRight = 20;
        card.style.backgroundColor = new Color(0.08f, 0.12f, 0.16f, 0.98f);
        card.style.color = Color.white;

        resultTitle = new Label();
        resultTitle.style.fontSize = 28;
        resultTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
        resultTitle.style.marginBottom = 12;

        resultStandings = new Label { enableRichText = false };
        resultStandings.style.whiteSpace = WhiteSpace.Normal;
        resultStandings.style.marginBottom = 12;

        resultStatus = new Label { enableRichText = false };
        resultStatus.style.whiteSpace = WhiteSpace.Normal;
        resultStatus.style.marginBottom = 8;

        replayButton = new Button(() => { game.RequestRoundReset(); }) { text = "Play Again" };
        replayButton.style.minHeight = 36;
        resultLeaveButton = new Button(() => network?.LeaveCurrentRoom()) { text = "Leave Room" };
        resultLeaveButton.style.minHeight = 36;

        card.Add(resultTitle);
        card.Add(resultStandings);
        card.Add(resultStatus);
        card.Add(replayButton);
        card.Add(resultLeaveButton);
        resultsView.Add(card);
        root.Add(resultsView);
    }

    private void RefreshResultsView()
    {
        bool showResults = ShowsRoundResults;
        resultsView.style.display = showResults ? DisplayStyle.Flex : DisplayStyle.None;
        if (!showResults)
        {
            shownResult = Game.RoundOutcome.None;
            return;
        }

        Game.RoundOutcome outcome = game.Outcome;
        if (shownResult != outcome)
        {
            shownResult = outcome;
            resultShownAt = Time.unscaledTime;
            bool success = outcome == Game.RoundOutcome.TreasureSuccess;
            resultTitle.text = outcome switch
            {
                Game.RoundOutcome.TreasureSuccess => "Team succeeded",
                Game.RoundOutcome.PlayerLeft => "Connection lost - Round ended",
                _ => "Time expired - Team failed"
            };
            resultTitle.style.color = success ? new Color(1f, 0.84f, 0.48f) : new Color(1f, 0.66f, 0.58f);
            feedback.ShowResult(success);
        }

        resultsView.style.opacity = Mathf.Clamp01((Time.unscaledTime - resultShownAt) / 0.35f);

        bool isHost = PhotonNetwork.IsMasterClient;
        bool teammateLeft = outcome == Game.RoundOutcome.PlayerLeft;
        replayButton.text = teammateLeft ? "Return to Lobby" : "Play Again";
        replayButton.style.display = isHost ? DisplayStyle.Flex : DisplayStyle.None;
        replayButton.SetEnabled(PhotonNetwork.IsConnectedAndReady && !game.StartPending);
        resultLeaveButton.SetEnabled(network != null && network.CanLeaveRoom && !game.StartPending);

        if (game.StartPending)
        {
            resultStatus.text = "Preparing the lobby...";
        }
        else if (isHost && !string.IsNullOrEmpty(game.StartError))
        {
            resultStatus.text = game.StartError;
        }
        else
        {
            resultStatus.text = isHost && teammateLeft
                ? "Your score is shown above. Return to the lobby to invite a teammate."
                : isHost
                ? "Play Again returns both players to the lobby."
                : "Waiting for the host to play again.";
        }
    }

    private void ShowNotice(string message)
    {
        noticeLabel.text = message;
        noticeUntil = Time.unscaledTime + 2.5f;
    }

    private static VisualElement AddCenteredRow(
        VisualElement parent, Label label, int offset, bool fromBottom)
    {
        var row = new VisualElement { pickingMode = PickingMode.Ignore };
        row.style.position = Position.Absolute;
        row.style.left = 0;
        row.style.right = 0;
        row.style.alignItems = Align.Center;

        if (fromBottom)
        {
            row.style.bottom = offset;
        }
        else
        {
            row.style.top = offset;
        }

        row.Add(label);
        parent.Add(row);
        return row;
    }

    private static Label CreateHudLabel()
    {
        var label = new Label
        {
            pickingMode = PickingMode.Ignore,
            enableRichText = false
        };
        label.style.paddingTop = 8;
        label.style.paddingBottom = 8;
        label.style.paddingLeft = 12;
        label.style.paddingRight = 12;
        label.style.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 0.94f);
        label.style.color = Color.white;
        label.style.fontSize = 16;
        return label;
    }
}
