using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class VersusMatchManager : MonoBehaviour
{
    private PlayerController player1;
    private PlayerController player2;
    private bool matchEnded;
    private string resultText;

    [SerializeField] private string homeSceneName = "Home Screen";
    [SerializeField] private float returnDelay = 10f;

    public void Initialize(PlayerController firstPlayer, PlayerController secondPlayer)
    {
        player1 = firstPlayer;
        player2 = secondPlayer;

        player1.Died += HandlePlayerDied;
        player2.Died += HandlePlayerDied;
    }

    private void HandlePlayerDied(PlayerController defeatedPlayer)
    {
        if (matchEnded)
        {
            return;
        }

        matchEnded = true;
        PlayerController winner = defeatedPlayer == player1 ? player2 : player1;
        resultText = winner.isPlayer1 ? "P1 THẮNG!" : "P2 THẮNG!";

        StopPlayer(winner);
        Debug.Log(resultText, this);

        // Bắt đầu đếm ngược 10s để quay về Home Screen
        StartCoroutine(ReturnToHomeRoutine());
    }

    private IEnumerator ReturnToHomeRoutine()
    {
        yield return new WaitForSeconds(returnDelay);
        SceneManager.LoadScene(homeSceneName);
    }

    private static void StopPlayer(PlayerController player)
    {
        if (player == null)
        {
            return;
        }

        Rigidbody2D playerBody = player.GetComponent<Rigidbody2D>();
        if (playerBody != null)
        {
            playerBody.linearVelocity = Vector2.zero;
        }

        player.enabled = false;
    }

    private void OnGUI()
    {
        if (!matchEnded)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 42,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;

        Rect resultRect = new Rect(
            0f,
            Screen.height * 0.35f,
            Screen.width,
            Screen.height * 0.3f);
        GUI.Label(resultRect, resultText, style);
    }

    private void OnDestroy()
    {
        if (player1 != null)
        {
            player1.Died -= HandlePlayerDied;
        }

        if (player2 != null)
        {
            player2.Died -= HandlePlayerDied;
        }
    }
}
