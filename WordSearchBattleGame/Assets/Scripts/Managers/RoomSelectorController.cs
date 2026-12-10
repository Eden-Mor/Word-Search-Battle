using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordSearchBattleShared.Models;

public class RoomSelectorController : MonoBehaviour
{
    public TextMeshProUGUI roomCodeTxt;
    public TextMeshProUGUI playerCountTxt;
    public TextMeshProUGUI playerNamesTxt;
    public Button joinButton;
    private Action<string> OnJoinClicked;


    public void Initialize(PublicGameInfo room, Action<string> onJoinClicked)
    {
        OnJoinClicked = onJoinClicked;
        roomCodeTxt.text = room.RoomCode;
        playerCountTxt.text = $"( {room.PlayerCount} / {room.MaxPlayers} )";

        if (playerNamesTxt != null)
            playerNamesTxt.text = room.PlayerNames == null ? string.Empty : string.Join(", ", room.PlayerNames);

        if (joinButton != null)
        {
            bool isFull = room.PlayerCount >= room.MaxPlayers;
            joinButton.interactable = !isFull;

            var joinTxt = joinButton.GetComponentInChildren<TextMeshProUGUI>(true);
            if (joinTxt != null)
                joinTxt.text = isFull ? "FULL" : "JOIN";
        }
    }

    public void JoinClicked()
    {
        if (joinButton != null && !joinButton.interactable)
            return;

        OnJoinClicked?.Invoke(roomCodeTxt.text);
    }
}
