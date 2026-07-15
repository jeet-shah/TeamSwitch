using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using Hashtable = ExitGames.Client.Photon.Hashtable;
using System.Collections;
using TMPro;

public class TeamVoteManager : MonoBehaviourPun
{
    public static TeamVoteManager Instance;

    [Header("Dead Player UI (The Choice)")]
    public GameObject deathOptionsPanel;

    [Header("Enemy Team UI (The Vote)")]
    public GameObject votingPanel;
    public GameObject votingPromptObject; // Changed to GameObject for easy dragging
    public GameObject timerTextObject;   // Changed to GameObject for easy dragging

    private TMP_Text votingPromptText;    // Assigned automatically in Awake
    private TMP_Text timerText;           // Assigned automatically in Awake

    private int yesVotes = 0;
    private int noVotes = 0;
    private int expectedVotes = 0;
    private int deadPlayerActorNumber;
    private int targetTeam;

    private const string TEAM_PROP = "Team";
    private const int ALUF_TEAM_INDEX = 3;

    private void Awake()
    {
        if (Instance == null) Instance = this;

        deathOptionsPanel.SetActive(false);
        votingPanel.SetActive(false);

        // Automatically fetch the TextMeshPro components from the GameObjects
        if (votingPromptObject != null) votingPromptText = votingPromptObject.GetComponent<TMP_Text>();
        if (timerTextObject != null) timerText = timerTextObject.GetComponent<TMP_Text>();
    }

    // --- 1. LOCAL PLAYER DIES AND SEES OPTIONS ---
    // --- 1. LOCAL PLAYER DIES AND SEES OPTIONS ---
    public void ShowDeathOptions()
    {
        deathOptionsPanel.SetActive(true);

        // Unlock and show the mouse cursor so the player can click!
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    public void ChooseAluf()
    {
        deathOptionsPanel.SetActive(false);
        RespawnAs(ALUF_TEAM_INDEX);
    }

    public void RequestTeamSwitch()
    {
        deathOptionsPanel.SetActive(false);

        int myTeam = (int)PhotonNetwork.LocalPlayer.CustomProperties[TEAM_PROP];
        targetTeam = (myTeam == 1) ? 2 : 1;

        yesVotes = 0;
        noVotes = 0;

        expectedVotes = 0;
        foreach (Player p in PhotonNetwork.PlayerList)
        {
            if (p.CustomProperties.ContainsKey(TEAM_PROP) && (int)p.CustomProperties[TEAM_PROP] == targetTeam)
            {
                expectedVotes++;
            }
        }

        if (expectedVotes == 0)
        {
            RespawnAs(targetTeam);
            return;
        }

        photonView.RPC("RPC_ShowVoteScreen", RpcTarget.All, PhotonNetwork.LocalPlayer.ActorNumber, targetTeam);
        StartCoroutine(VoteTimeoutRoutine());
    }

    // --- 2. ENEMY TEAM RECEIVES THE REQUEST ---
    [PunRPC]
    private void RPC_ShowVoteScreen(int requesterActorNum, int requestedTeam)
    {
        int myTeam = (int)PhotonNetwork.LocalPlayer.CustomProperties[TEAM_PROP];

        if (myTeam == requestedTeam)
        {
            deadPlayerActorNumber = requesterActorNum;
            Player requestingPlayer = PhotonNetwork.CurrentRoom.GetPlayer(requesterActorNum);

            if (votingPromptText != null)
            {
                if (requestingPlayer != null)
                {
                    votingPromptText.text = requestingPlayer.NickName + " wants to join your team. Allow?";
                }
                else
                {
                    votingPromptText.text = "A player wants to join your team. Allow?";
                }
            }

            votingPanel.SetActive(true);
            if (timerText != null) timerText.text = "Time Remaining: 10s";
        }
    }

    public void VoteYes()
    {
        votingPanel.SetActive(false);
        Player deadPlayer = PhotonNetwork.CurrentRoom.GetPlayer(deadPlayerActorNumber);
        photonView.RPC("RPC_ReceiveVote", deadPlayer, true);
    }

    public void VoteNo()
    {
        votingPanel.SetActive(false);
        Player deadPlayer = PhotonNetwork.CurrentRoom.GetPlayer(deadPlayerActorNumber);
        photonView.RPC("RPC_ReceiveVote", deadPlayer, false);
    }

    // --- 3. COUNTING VOTES & COUNTDOWN SYSTEM ---
    [PunRPC]
    private void RPC_ReceiveVote(bool isYes)
    {
        if (isYes) yesVotes++;
        else noVotes++;

        if (yesVotes + noVotes >= expectedVotes)
        {
            StopAllCoroutines();
            ProcessVoteResult();
        }
    }

    private void ProcessVoteResult()
    {
        photonView.RPC("RPC_HideVoteScreen", RpcTarget.All);

        if (yesVotes > noVotes)
        {
            Debug.Log("Vote Passed! Joining new team.");
            RespawnAs(targetTeam);
        }
        else
        {
            Debug.Log("Vote Failed! Becoming Aluf.");
            RespawnAs(ALUF_TEAM_INDEX);
        }
    }

    private IEnumerator VoteTimeoutRoutine()
    {
        float duration = 10f;
        while (duration > 0f)
        {
            photonView.RPC("RPC_UpdateTimerUI", RpcTarget.All, Mathf.CeilToInt(duration));
            yield return new WaitForSeconds(1f);
            duration -= 1f;
        }
        ProcessVoteResult();
    }

    [PunRPC]
    private void RPC_UpdateTimerUI(int secondsLeft)
    {
        if (timerText != null && votingPanel.activeSelf)
        {
            timerText.text = "Time Remaining: " + secondsLeft + "s";
        }
    }

    [PunRPC]
    private void RPC_HideVoteScreen()
    {
        votingPanel.SetActive(false);
    }

    private void RespawnAs(int newTeamIndex)
    {
        Hashtable hash = new Hashtable();
        hash.Add(TEAM_PROP, newTeamIndex);
        PhotonNetwork.LocalPlayer.SetCustomProperties(hash);

        PhotonNetwork.Instantiate("Player", Vector3.zero, Quaternion.identity);
    }
}