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

        scoreLabel = new Label
        {
            pickingMode = PickingMode.Ignore,
            enableRichText = false
        };
        scoreLabel.style.position = Position.Absolute;
        scoreLabel.style.top = 16;
        scoreLabel.style.right = 16;
        scoreLabel.style.paddingTop = 8;
        scoreLabel.style.paddingBottom = 8;
        scoreLabel.style.paddingLeft = 12;
        scoreLabel.style.paddingRight = 12;
        scoreLabel.style.backgroundColor = new Color(0.08f, 0.10f, 0.13f, 0.94f);
        scoreLabel.style.color = Color.white;
        scoreLabel.style.fontSize = 16;

        root.Add(scoreLabel);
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
        scoreLabel = null;
    }

    private void RefreshScores()
    {
        Photon.Realtime.Player localPlayer = PhotonNetwork.LocalPlayer;
        if (localPlayer == null || !game.IsLocalRoundPlaying || scores.Standings.Count == 0)
        {
            scoreLabel.style.display = DisplayStyle.None;
            return;
        }

        var text = new StringBuilder("Standings");
        foreach (var entry in scores.Standings)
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
}