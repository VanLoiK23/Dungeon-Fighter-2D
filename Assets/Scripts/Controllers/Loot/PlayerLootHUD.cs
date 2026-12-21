using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD slot controller bound to a specific player slot (1 or 2) via BindPlayer() or auto-match.
/// Supports both a single HeldRandomPotion slot and dedicated Damage/Hitbox/Invulnerable slots.
/// </summary>
public class PlayerLootHUD : MonoBehaviour
{
    [Header("Player Binding (1 = P1, 2 = P2)")]
[SerializeField, Range(1, 2)] public int playerSlot = 1;
[SerializeField] private PlayerController targetPlayer;

    [Header("Visibility")]
    [SerializeField] private GameObject pveHudRoot;
    [SerializeField] private bool hideEntireHudInPvp = false;
    [SerializeField] private GameObject reviveCoinSlotRoot;
    [SerializeField] private bool hideReviveSlotInPvp = true;

    [Header("Held Random Potion Slot (Nút chọn / kích hoạt buff)")]
    [SerializeField] private Image heldRandomPotionIcon;
    [SerializeField] private GameObject emptyRandomSlotOverlay;
    [SerializeField] private TMP_Text heldRandomPotionLabel;
    [SerializeField] private TMP_Text randomPotionKeyText;
    [SerializeField] private TMP_Text activeBuffTimerText;
    [SerializeField] private TMP_Text buffCycleCountdownText;
    [SerializeField] private Image buffCycleCountdownFill;
    [SerializeField] private bool fillCountdownDrains = true;
    [SerializeField] private bool hideRandomIconWhenEmpty = true;

    [Header("Dedicated Buff Slots (BuffDame / BuffHitbox / BuffInvul)")]
    [SerializeField] private GameObject damageBuffRoot;
    [SerializeField] private Image damageBuffIcon;
    [SerializeField] private TMP_Text damageBuffText;
    [SerializeField] private TMP_Text damageBuffCountText;
    [SerializeField] private GameObject damageBuffActiveIndicator;
    [SerializeField] private GameObject damageBuffSelectedBorder;

    [SerializeField] private GameObject hitboxBuffRoot;
    [SerializeField] private Image hitboxBuffIcon;
    [SerializeField] private TMP_Text hitboxBuffText;
    [SerializeField] private TMP_Text hitboxBuffCountText;
    [SerializeField] private GameObject hitboxBuffActiveIndicator;
    [SerializeField] private GameObject hitboxBuffSelectedBorder;

    [SerializeField] private GameObject invulBuffRoot;
    [SerializeField] private Image invulBuffIcon;
    [SerializeField] private TMP_Text invulBuffText;
    [SerializeField] private TMP_Text invulBuffCountText;
    [SerializeField] private GameObject invulBuffActiveIndicator;
    [SerializeField] private GameObject invulBuffSelectedBorder;

    [SerializeField] private bool showHeldBuffInDedicatedSlot = true;
    [SerializeField] private bool showActiveTimerInDedicatedSlot = true;
    [SerializeField] private bool scaleSelectedSlot = true;
    [SerializeField, Min(1f)] private float selectedSlotScale = 1.12f;

    [Header("Random Potion Sprites (Kéo Sprite icon vào sau)")]
    [SerializeField] private Sprite emptySlotSprite;
    [SerializeField] private Sprite damageBoostSprite;
    [SerializeField] private Sprite hitboxExpandSprite;
    [SerializeField] private Sprite invulnerableSprite;

    [Header("Full Potions Slots")]
    [SerializeField] private Image fullHealthPotionIcon;
    [SerializeField] private TMP_Text fullHealthPotionCountText;
    [SerializeField] private TMP_Text fullHealthPotionKeyText;
    [SerializeField] private Image fullManaPotionIcon;
    [SerializeField] private TMP_Text fullManaPotionCountText;
    [SerializeField] private TMP_Text fullManaPotionKeyText;

    [Header("Revive Coins Slot (PvE)")]
    [SerializeField] private Image reviveCoinIcon;
    [SerializeField] private TMP_Text reviveCoinCountText;
    [SerializeField] private TMP_Text revivesRemainingText;

    [Header("Display Formatting")]
    [SerializeField, Range(0f, 1f)] private float emptyIconAlpha = 0.35f;

    private PlayerController subscribedPlayer;
    private Vector3 damageSlotBaseScale = Vector3.one;
    private Vector3 hitboxSlotBaseScale = Vector3.one;
    private Vector3 invulSlotBaseScale = Vector3.one;
    private bool baseScalesCached;

public int PlayerSlot
{
    get => playerSlot;
    set => playerSlot = Mathf.Clamp(value, 1, 2);
}
    private void Start()
    {
        CacheSlotBaseScales();
        UpdatePvpVisibility();
        InitializeDedicatedBuffIcons();
        TryBindMatchingPlayer();
        RefreshUI();
    }

    private void CacheSlotBaseScales()
    {
        if (baseScalesCached)
        {
            return;
        }

        if (damageBuffRoot != null) damageSlotBaseScale = damageBuffRoot.transform.localScale;
        if (hitboxBuffRoot != null) hitboxSlotBaseScale = hitboxBuffRoot.transform.localScale;
        if (invulBuffRoot != null) invulSlotBaseScale = invulBuffRoot.transform.localScale;
        baseScalesCached = true;
    }

    private void Update()
    {
        UpdatePvpVisibility();

        if (targetPlayer == null || !targetPlayer.gameObject.activeInHierarchy)
        {
            TryBindMatchingPlayer();
        }

        UpdateRandomPotionSlot();
        UpdateActiveBuffTimerText();
        UpdateDedicatedBuffSlots();
    }

    private void OnDisable()
    {
        Unsubscribe();
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    /// <summary>
    /// Binds this HUD directly to a PlayerController (recommended from spawner or VersusMatchManager).
    /// </summary>
    public void BindPlayer(PlayerController target)
    {
        targetPlayer = target;
        if (targetPlayer != null)
        {
            playerSlot = targetPlayer.isPlayer1 ? 1 : 2;
        }

        SubscribeToPlayer(targetPlayer);
        RefreshUI();
    }

    public void SetTargetPlayer(PlayerController player)
    {
        BindPlayer(player);
    }

    private void InitializeDedicatedBuffIcons()
    {
        if (damageBuffIcon != null && damageBoostSprite != null && damageBuffIcon.sprite == null)
        {
            damageBuffIcon.sprite = damageBoostSprite;
        }

        if (hitboxBuffIcon != null && hitboxExpandSprite != null && hitboxBuffIcon.sprite == null)
        {
            hitboxBuffIcon.sprite = hitboxExpandSprite;
        }

        if (invulBuffIcon != null && invulnerableSprite != null && invulBuffIcon.sprite == null)
        {
            invulBuffIcon.sprite = invulnerableSprite;
        }
    }

    private void UpdatePvpVisibility()
    {
        bool isPvp = GameSelectionData.IsPvpModeActive();

        if (hideEntireHudInPvp && pveHudRoot != null)
        {
            bool shouldShow = !isPvp;
            if (pveHudRoot.activeSelf != shouldShow)
            {
                pveHudRoot.SetActive(shouldShow);
            }
        }

        if (hideReviveSlotInPvp && reviveCoinSlotRoot != null)
        {
            bool showCoins = !isPvp;
            if (reviveCoinSlotRoot.activeSelf != showCoins)
            {
                reviveCoinSlotRoot.SetActive(showCoins);
            }
        }
    }

    private void TryBindMatchingPlayer()
    {
        if (targetPlayer != null && targetPlayer.gameObject.activeInHierarchy)
        {
            SubscribeToPlayer(targetPlayer);
            return;
        }

        bool wantPlayer1 = playerSlot != 2;
        PlayerController resolved = null;

        if (wantPlayer1 && PlayerController.instance != null && PlayerController.instance.isPlayer1)
        {
            resolved = PlayerController.instance;
        }
        else
        {
            PlayerController[] players = FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null && players[i].isPlayer1 == wantPlayer1)
                {
                    resolved = players[i];
                    break;
                }
            }
        }

        if (resolved != null)
        {
            targetPlayer = resolved;
            SubscribeToPlayer(targetPlayer);
            RefreshUI();
        }
    }

    private void SubscribeToPlayer(PlayerController player)
    {
        if (subscribedPlayer == player)
        {
            return;
        }

        Unsubscribe();
        subscribedPlayer = player;
        if (subscribedPlayer != null)
        {
            subscribedPlayer.InventoryOrBuffChanged += RefreshUI;
        }
    }

    private void Unsubscribe()
    {
        if (subscribedPlayer != null)
        {
            subscribedPlayer.InventoryOrBuffChanged -= RefreshUI;
            subscribedPlayer = null;
        }
    }

    public void RefreshUI()
    {
        int fullHpCount = targetPlayer != null ? targetPlayer.FullHealthPotions : 0;
        int fullMpCount = targetPlayer != null ? targetPlayer.FullManaPotions : 0;
        int coins = targetPlayer != null ? targetPlayer.ReviveCoins : 0;
        int revivesLeft = targetPlayer != null ? targetPlayer.RemainingRevives : 0;

        UpdateRandomPotionSlot();
        UpdateCountSlot(fullHealthPotionIcon, fullHealthPotionCountText, fullHpCount);
        UpdateCountSlot(fullManaPotionIcon, fullManaPotionCountText, fullMpCount);
        UpdateReviveCoinSlot(coins, revivesLeft);
        UpdateKeybindLabels();
        UpdateActiveBuffTimerText();
        UpdateDedicatedBuffSlots();
    }

    private void UpdateRandomPotionSlot()
    {
        int totalBuffs = targetPlayer != null ? targetPlayer.TotalBuffPotions : 0;
        RandomPotionBuffType selectedBuff = targetPlayer != null
            ? targetPlayer.SelectedBuffSlot
            : RandomPotionBuffType.None;
        bool isPending = targetPlayer != null && targetPlayer.IsBuffSelectionPending;
        float countdown = targetPlayer != null ? targetPlayer.BuffActivateCountdown : 0f;
        float delay = targetPlayer != null ? targetPlayer.BuffActivateDelay : 1f;

        RandomPotionBuffType displayBuff = selectedBuff != RandomPotionBuffType.None
            ? selectedBuff
            : (targetPlayer != null ? targetPlayer.HeldRandomPotion : RandomPotionBuffType.None);

        bool isEmpty = totalBuffs <= 0 && displayBuff == RandomPotionBuffType.None;
        Sprite chosenSprite = ResolveBuffSprite(displayBuff);

        if (emptyRandomSlotOverlay != null)
        {
            emptyRandomSlotOverlay.SetActive(isEmpty);
        }

        if (heldRandomPotionIcon != null)
        {
            heldRandomPotionIcon.sprite = chosenSprite;

            bool showIcon = chosenSprite != null && (!isEmpty || !hideRandomIconWhenEmpty);
            heldRandomPotionIcon.enabled = showIcon;

            if (showIcon)
            {
                Color iconColor = heldRandomPotionIcon.color;
                iconColor.a = isEmpty ? emptyIconAlpha : 1f;
                heldRandomPotionIcon.color = iconColor;
            }
        }

        if (heldRandomPotionLabel != null)
        {
            if (isEmpty)
            {
                if (randomPotionKeyText == null && targetPlayer != null)
                {
                    heldRandomPotionLabel.text = FormatKeyCode(targetPlayer.UseRandomPotionKey);
                }
                else
                {
                    heldRandomPotionLabel.text = string.Empty;
                }
            }
            else if (selectedBuff != RandomPotionBuffType.None && isPending)
            {
                int selectedCount = targetPlayer.GetBuffPotionCount(selectedBuff);
                heldRandomPotionLabel.text = buffCycleCountdownText != null
                    ? $"{FormatBuffName(selectedBuff)} x{selectedCount}"
                    : $"{FormatBuffName(selectedBuff)} ({countdown:0.0}s)";
            }
            else
            {
                int distinctTypes = CountHeldBuffTypes();
                heldRandomPotionLabel.text = distinctTypes > 1
                    ? $"BUFF x{totalBuffs}"
                    : $"{FormatBuffName(displayBuff)} x{totalBuffs}";
            }
        }

        if (buffCycleCountdownText != null)
        {
            buffCycleCountdownText.enabled = isPending;
            buffCycleCountdownText.text = isPending ? $"{countdown:0.0}s" : string.Empty;
        }

        if (buffCycleCountdownFill != null)
        {
            buffCycleCountdownFill.enabled = isPending;
            float ratio = delay > 0f ? Mathf.Clamp01(countdown / delay) : 0f;
            buffCycleCountdownFill.fillAmount = isPending
                ? (fillCountdownDrains ? ratio : 1f - ratio)
                : 0f;
        }
    }

    private int CountHeldBuffTypes()
    {
        if (targetPlayer == null)
        {
            return 0;
        }

        int count = 0;
        if (targetPlayer.DamageBoostPotions > 0) count++;
        if (targetPlayer.HitboxExpandPotions > 0) count++;
        if (targetPlayer.InvulnerablePotions > 0) count++;
        return count;
    }

    private void UpdateDedicatedBuffSlots()
    {
        CacheSlotBaseScales();

        RandomPotionBuffType selectedSlot = targetPlayer != null
            ? targetPlayer.SelectedBuffSlot
            : RandomPotionBuffType.None;
        bool isSelectionPending = targetPlayer != null && targetPlayer.IsBuffSelectionPending;
        float selectionCountdown = targetPlayer != null ? targetPlayer.BuffActivateCountdown : 0f;

        float dmgRemaining = targetPlayer != null ? targetPlayer.DamageBoostRemaining : 0f;
        float hitboxRemaining = targetPlayer != null ? targetPlayer.HitboxExpandRemaining : 0f;
        float invulRemaining = targetPlayer != null ? targetPlayer.PotionInvulRemaining : 0f;

        int dmgCount = targetPlayer != null ? targetPlayer.DamageBoostPotions : 0;
        int hitboxCount = targetPlayer != null ? targetPlayer.HitboxExpandPotions : 0;
        int invulCount = targetPlayer != null ? targetPlayer.InvulnerablePotions : 0;

        UpdateSingleBuffSlot(
            RandomPotionBuffType.DamageBoost,
            damageBuffRoot,
            damageSlotBaseScale,
            damageBuffIcon,
            damageBuffText,
            damageBuffCountText,
            damageBuffActiveIndicator,
            damageBuffSelectedBorder,
            damageBoostSprite,
            dmgCount,
            selectedSlot == RandomPotionBuffType.DamageBoost && isSelectionPending,
            selectionCountdown,
            dmgRemaining);

        UpdateSingleBuffSlot(
            RandomPotionBuffType.HitboxExpand,
            hitboxBuffRoot,
            hitboxSlotBaseScale,
            hitboxBuffIcon,
            hitboxBuffText,
            hitboxBuffCountText,
            hitboxBuffActiveIndicator,
            hitboxBuffSelectedBorder,
            hitboxExpandSprite,
            hitboxCount,
            selectedSlot == RandomPotionBuffType.HitboxExpand && isSelectionPending,
            selectionCountdown,
            hitboxRemaining);

        UpdateSingleBuffSlot(
            RandomPotionBuffType.Invulnerable,
            invulBuffRoot,
            invulSlotBaseScale,
            invulBuffIcon,
            invulBuffText,
            invulBuffCountText,
            invulBuffActiveIndicator,
            invulBuffSelectedBorder,
            invulnerableSprite,
            invulCount,
            selectedSlot == RandomPotionBuffType.Invulnerable && isSelectionPending,
            selectionCountdown,
            invulRemaining);
    }

    private void UpdateSingleBuffSlot(
        RandomPotionBuffType buffType,
        GameObject root,
        Vector3 baseScale,
        Image icon,
        TMP_Text labelOrTimer,
        TMP_Text countText,
        GameObject activeIndicator,
        GameObject selectedBorder,
        Sprite sprite,
        int heldCount,
        bool isSelectedPending,
        float pendingCountdown,
        float remainingSeconds)
    {
        if (root == null && icon == null && labelOrTimer == null && countText == null &&
            activeIndicator == null && selectedBorder == null)
        {
            return;
        }

        bool hasHeld = showHeldBuffInDedicatedSlot && heldCount > 0;
        bool isActive = showActiveTimerInDedicatedSlot && remainingSeconds > 0.05f;
        bool isSelected = isSelectedPending && heldCount > 0;
        bool highlighted = hasHeld || isActive || isSelected;

        if (root != null)
        {
            if (!root.activeSelf)
            {
                root.SetActive(true);
            }

            float targetScale = (isSelected && scaleSelectedSlot) ? selectedSlotScale : 1f;
            root.transform.localScale = baseScale * targetScale;
        }

        if (icon != null)
        {
            if (sprite != null)
            {
                icon.sprite = sprite;
            }
            icon.enabled = icon.sprite != null;

            Color c = icon.color;
            c.a = highlighted ? 1f : emptyIconAlpha;
            icon.color = c;
        }

        if (activeIndicator != null && activeIndicator.activeSelf != isActive)
        {
            activeIndicator.SetActive(isActive);
        }

        if (selectedBorder != null && selectedBorder.activeSelf != isSelected)
        {
            selectedBorder.SetActive(isSelected);
        }

        if (countText != null)
        {
            countText.enabled = hasHeld;
            countText.text = hasHeld ? $"x{heldCount}" : string.Empty;
        }

        if (labelOrTimer != null)
        {
            if (countText != null)
            {
                if (isSelected)
                {
                    labelOrTimer.enabled = true;
                    labelOrTimer.text = $"{pendingCountdown:0.0}s";
                }
                else if (isActive)
                {
                    labelOrTimer.enabled = true;
                    labelOrTimer.text = $"{Mathf.CeilToInt(remainingSeconds)}s";
                }
                else
                {
                    labelOrTimer.enabled = false;
                    labelOrTimer.text = string.Empty;
                }
            }
            else
            {
                if (isSelected)
                {
                    labelOrTimer.enabled = true;
                    labelOrTimer.text = heldCount > 1
                        ? $"x{heldCount} {pendingCountdown:0.0}s"
                        : $"{pendingCountdown:0.0}s";
                }
                else if (isActive)
                {
                    labelOrTimer.enabled = true;
                    labelOrTimer.text = hasHeld
                        ? $"{Mathf.CeilToInt(remainingSeconds)}s x{heldCount}"
                        : $"{Mathf.CeilToInt(remainingSeconds)}s";
                }
                else if (hasHeld)
                {
                    labelOrTimer.enabled = true;
                    labelOrTimer.text = $"x{heldCount}";
                }
                else
                {
                    labelOrTimer.enabled = false;
                    labelOrTimer.text = string.Empty;
                }
            }
        }
    }

    private void UpdateCountSlot(Image icon, TMP_Text countText, int count)
    {
        bool hasItems = count > 0;

        if (countText != null) Debug.Log($"HUD={name} slot={playerSlot} count={count} text={countText.name} id={countText.GetInstanceID()} root={countText.transform.root.name}");

        if (countText != null)
        {
            countText.enabled = hasItems;
            countText.text = hasItems ? count.ToString() : string.Empty;
        }

        if (icon != null)
        {
            Color color = icon.color;
            color.a = hasItems ? 1f : emptyIconAlpha;
            icon.color = color;
        }
    }

    private void UpdateReviveCoinSlot(int coins, int revivesLeft)
    {
        if (reviveCoinCountText != null)
        {
            reviveCoinCountText.text = coins.ToString();
        }

        if (reviveCoinIcon != null)
        {
            Color color = reviveCoinIcon.color;
            color.a = coins > 0 ? 1f : emptyIconAlpha;
            reviveCoinIcon.color = color;
        }

        if (revivesRemainingText != null)
        {
            revivesRemainingText.text = revivesLeft.ToString();
        }
    }

    private void UpdateKeybindLabels()
    {
        if (targetPlayer == null)
        {
            return;
        }

        if (randomPotionKeyText != null)
        {
            randomPotionKeyText.text = FormatKeyCode(targetPlayer.UseRandomPotionKey);
        }

        if (fullHealthPotionKeyText != null)
        {
            fullHealthPotionKeyText.text = FormatKeyCode(targetPlayer.UseFullHpKey);
        }

        if (fullManaPotionKeyText != null)
        {
            fullManaPotionKeyText.text = FormatKeyCode(targetPlayer.UseFullMpKey);
        }
    }

    private void UpdateActiveBuffTimerText()
    {
        if (activeBuffTimerText == null)
        {
            return;
        }

        if (targetPlayer == null)
        {
            activeBuffTimerText.text = string.Empty;
            return;
        }

        activeBuffTimerText.text = targetPlayer.GetActiveBuffSummary();
    }

    private Sprite ResolveBuffSprite(RandomPotionBuffType buffType)
    {
        switch (buffType)
        {
            case RandomPotionBuffType.DamageBoost:
                return damageBoostSprite;
            case RandomPotionBuffType.HitboxExpand:
                return hitboxExpandSprite;
            case RandomPotionBuffType.Invulnerable:
                return invulnerableSprite;
            default:
                return emptySlotSprite;
        }
    }

    private static string FormatBuffName(RandomPotionBuffType buffType)
    {
        switch (buffType)
        {
            case RandomPotionBuffType.DamageBoost:
                return "DMG x2";
            case RandomPotionBuffType.HitboxExpand:
                return "RANGE+";
            case RandomPotionBuffType.Invulnerable:
                return "SHIELD";
            default:
                return string.Empty;
        }
    }

    private static string FormatKeyCode(KeyCode key)
    {
        if (key == KeyCode.None)
        {
            return string.Empty;
        }

        string raw = key.ToString();
        if (raw.StartsWith("Alpha") && raw.Length == 6)
        {
            return raw.Substring(5);
        }

        if (raw.StartsWith("Keypad"))
        {
            return "Num" + raw.Substring(6);
        }

        return raw;
    }
}