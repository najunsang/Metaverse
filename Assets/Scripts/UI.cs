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

        scores.StandingsChanged += RefreshScores;
        RefreshScores();
    }

    private void OnDisable()
    {
        if (scores != null)
        {
            scores.StandingsChanged -= RefreshScores;
        }

        scoreLabel?.RemoveFromHierarchy();
        gameplayHud?.RemoveFromHierarchy();
        scoreLabel = null;
        gameplayHud = null;
        timerLabel = null;
        missionLabel = null;
        noticeRow = null;
        noticeLabel = null;
    }

    private void Update()
    {
        bool showHud = game.IsLocalRoundParticipant && game.Outcome == Game.RoundOutcome.None;
        gameplayHud.style.display = showHud ? DisplayStyle.Flex : DisplayStyle.None;

        if (!showHud)
        {
            displayedSeconds = -1;
            noticeUntil = 0f;
            doorWasOpen = false;
            return;
        }

        int seconds = Mathf.CeilToInt((float)game.SecondsRemaining);
        if (seconds != displayedSeconds)
        {
            displayedSeconds = seconds;
            timerLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }

        bool doorOpen = coop != null && coop.TryGetUnlockParticipants(out _, out _);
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

    private void RefreshScores()
    {
        Photon.Realtime.Player localPlayer = PhotonNetwork.LocalPlayer;
        Game.RoundOutcome outcome = game.Outcome;
        var standings = outcome == Game.RoundOutcome.None
            ? scores.Standings
            : scores.FinalStandings;

        if (localPlayer == null || !game.IsLocalRoundParticipant || standings.Count == 0)
        {
            previousPoints = -1;
            scoreLabel.style.display = DisplayStyle.None;
            return;
        }

        var text = new StringBuilder(outcome switch
        {
            Game.RoundOutcome.TimeExpired => "Time expired — Team failed\nFinal standings",
            Game.RoundOutcome.TreasureSuccess => "Treasure found — Team succeeded\nFinal standings",
            _ => "Standings"
        });

        foreach (var entry in standings)
        {
            text.Append('\n').Append('#').Append(entry.Rank).Append("  ");

            if (entry.ActorNumber == localPlayer.ActorNumber)
            {
                text.Append("You");
                if (outcome == Game.RoundOutcome.None &&
                    previousPoints >= 0 && entry.Points > previousPoints)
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

        scoreLabel.text = text.ToString();
        scoreLabel.style.display = DisplayStyle.Flex;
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
