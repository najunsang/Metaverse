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
    private Label scoreLabel;
    private Label timerLabel;
    private VisualElement timerContainer;
    private int displayedSeconds;

    private void OnEnable()
    {
        game = GetComponent<Game>();
        scores = GetComponent<RoundScores>();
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
        scoreLabel.style.right = 16;
        root.Add(scoreLabel);

        timerContainer = new VisualElement { pickingMode = PickingMode.Ignore };
        timerContainer.style.position = Position.Absolute;
        timerContainer.style.top = 16;
        timerContainer.style.left = 0;
        timerContainer.style.right = 0;
        timerContainer.style.alignItems = Align.Center;
        timerContainer.style.display = DisplayStyle.None;

        timerLabel = CreateHudLabel();
        displayedSeconds = -1;
        timerContainer.Add(timerLabel);
        root.Add(timerContainer);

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
        timerContainer?.RemoveFromHierarchy();
        scoreLabel = null;
        timerContainer = null;
        timerLabel = null;
    }

    private void Update()
    {
        bool showTimer = game.IsLocalRoundParticipant && game.Outcome == Game.RoundOutcome.None;
        timerContainer.style.display = showTimer ? DisplayStyle.Flex : DisplayStyle.None;

        if (!showTimer)
        {
            return;
        }

        int seconds = Mathf.CeilToInt((float)game.SecondsRemaining);
        if (seconds != displayedSeconds)
        {
            displayedSeconds = seconds;
            timerLabel.text = $"{seconds / 60:00}:{seconds % 60:00}";
        }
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