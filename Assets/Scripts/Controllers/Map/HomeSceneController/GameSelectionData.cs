using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Persists the player's mode, player count, save action, and chosen characters across scenes.
/// </summary>
public static class GameSelectionData
{
    public const int HaneCharacterIndex = 1;
    public const int MineCharacterIndex = 2;
    public const int ThirdCharacterIndex = 3;
    public const string PvpArenaSceneName = "Arena_Map";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlayModeStart()
    {
        Reset();
    }

    public static bool IsPvpSceneActive()
    {
        return SceneManager.GetActiveScene().name == PvpArenaSceneName;
    }

    public static bool IsPvpModeActive()
    {
        return IsPvpSceneActive() || (HasSelection && IsVersusMode);
    }

    public static bool HasSelection { get; private set; }
    public static int PlayerCount { get; private set; } = 1;
    public static bool IsVersusMode { get; private set; }
    public static bool IsLoadGame { get; private set; }
    public static int Player1CharacterIndex { get; private set; } = HaneCharacterIndex;
    public static int Player2CharacterIndex { get; private set; } = MineCharacterIndex;
    public static PvEDifficulty Difficulty { get; private set; } = PvEDifficulty.Easy;

    public static void SetSelection(
        int playerCount,
        bool isVersusMode,
        bool isLoadGame,
        int player1CharacterIndex,
        int player2CharacterIndex)
    {
        SetSelection(
            playerCount,
            isVersusMode,
            isLoadGame,
            player1CharacterIndex,
            player2CharacterIndex,
            Difficulty);
    }

    public static void SetSelection(
        int playerCount,
        bool isVersusMode,
        bool isLoadGame,
        int player1CharacterIndex,
        int player2CharacterIndex,
        PvEDifficulty difficulty)
    {
        HasSelection = true;
        PlayerCount = playerCount >= 2 ? 2 : 1;
        IsVersusMode = isVersusMode;
        IsLoadGame = isLoadGame;
        Player1CharacterIndex = player1CharacterIndex > 0 ? player1CharacterIndex : HaneCharacterIndex;
        Player2CharacterIndex = player2CharacterIndex > 0 ? player2CharacterIndex : MineCharacterIndex;
        Difficulty = difficulty;
    }

    public static void SetDifficulty(PvEDifficulty difficulty)
    {
        Difficulty = difficulty;
    }

    public static int GetCharacterIndex(int playerSlot)
    {
        return playerSlot == 2 ? Player2CharacterIndex : Player1CharacterIndex;
    }

    public static void Reset()
    {
        HasSelection = false;
        PlayerCount = 1;
        IsVersusMode = false;
        IsLoadGame = false;
        Player1CharacterIndex = HaneCharacterIndex;
        Player2CharacterIndex = MineCharacterIndex;
        Difficulty = PvEDifficulty.Easy;
    }
}
