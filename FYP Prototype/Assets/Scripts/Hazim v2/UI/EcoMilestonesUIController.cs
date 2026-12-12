using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class EcoMilestonesUIController : MonoBehaviour
{
    [Header("References")]
    public EcoLedgerManager ecoLedgerManager;
    public WorkshopViewManager viewManager;
    public GameObject milestonesPanel;

    [Header("Top 4-Stat KPI Bar (Module 5)")]
    public TMP_Text kpiEWasteText;
    public TMP_Text kpiCarbonText;
    public TMP_Text kpiLifespanText;
    public TMP_Text kpiBadgesText;

    [Header("Header & Eco-Badge Logo Shelf")]
    [Tooltip("Optional summary text at the top of the panel showing live Eco-Ledger totals.")]
    public TMP_Text summaryHeaderText;
    [Tooltip("Optional badge count readout (e.g., 'Eco-Badges: 2 / 6').")]
    public TMP_Text badgeCountText;
    [Tooltip("Image slots on the Computer UI that display unlocked Eco-Badge logos (matched 1-to-1 with milestones).")]
    public Image[] badgeLogoSlots;
    [Tooltip("Optional fallback sprite shown in badge slots before a logo sprite is assigned.")]
    public Sprite fallbackBadgeSprite;
    public Color unlockedBadgeColor = Color.white;
    public Color lockedBadgeColor = new Color(0.25f, 0.25f, 0.25f, 0.45f);

    [System.Serializable]
    public struct MilestoneUIEntry
    {
        public TMP_Text titleText;
        public TMP_Text progressText;
        [Tooltip("Optional Filled/Horizontal Image for visual milestone progress bar (Module 5).")]
        public Image progressBarFill;
        public TMP_Text rewardText;
        [Tooltip("Optional small badge logo preview on this milestone row.")]
        public Image badgeLogoImage;
        public Button claimButton;
        public TMP_Text claimButtonLabel;
    }

    [Header("Milestone Rows")]
    public MilestoneUIEntry[] milestoneEntries = new MilestoneUIEntry[6];

    private bool isPanelOpen = false;

    private void OnEnable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated += HandleEcoDataChanged;
        EcoLedgerManager.OnEcoMilestonesChanged += HandleEcoDataChanged;
    }

    private void OnDisable()
    {
        EcoLedgerManager.OnEcoLedgerUpdated -= HandleEcoDataChanged;
        EcoLedgerManager.OnEcoMilestonesChanged -= HandleEcoDataChanged;
    }

    private void Start()
    {
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        if (milestonesPanel != null)
        {
            milestonesPanel.SetActive(false);
        }

        for (int i = 0; i < milestoneEntries.Length; i++)
        {
            int index = i;
            if (milestoneEntries[i].claimButton != null)
            {
                milestoneEntries[i].claimButton.onClick.AddListener(() => OnClaimClicked(index));
            }
        }
    }

    public void OpenPanel()
    {
        isPanelOpen = true;
        if (milestonesPanel != null) milestonesPanel.SetActive(true);
        RefreshUI();
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    public void ClosePanel()
    {
        isPanelOpen = false;
        if (milestonesPanel != null) milestonesPanel.SetActive(false);
        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void HandleEcoDataChanged()
    {
        if (isPanelOpen)
        {
            RefreshUI();
        }
    }

    public void RefreshUI()
    {
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (ecoLedgerManager == null) return;

        ecoLedgerManager.EnsureDefaultMilestones();
        List<EcoMilestoneDefinition> milestones = ecoLedgerManager.milestones;

        if (summaryHeaderText != null)
        {
            summaryHeaderText.text =
                $"E-Waste: {ecoLedgerManager.totalEWastePreventedKg:F1} kg  |  " +
                $"CO2 Saved: {ecoLedgerManager.totalCarbonSavedKg:F1} kg  |  " +
                $"Lifespan: +{ecoLedgerManager.totalLifespanAddedYears:F1} yrs  |  " +
                $"Parts Reused: {ecoLedgerManager.partsReusedCount}";
        }

        int claimedCount = 0;
        for (int i = 0; i < milestones.Count; i++)
        {
            if (ecoLedgerManager.IsMilestoneClaimed(milestones[i].id))
            {
                claimedCount++;
            }
        }

        if (badgeCountText != null)
        {
            badgeCountText.text = $"Eco-Badges Unlocked: {claimedCount} / {milestones.Count}";
        }

        // Top 4-Stat KPI Bar (Module 5)
        if (kpiEWasteText != null) kpiEWasteText.text = $"{ecoLedgerManager.totalEWastePreventedKg:F1} kg";
        if (kpiCarbonText != null) kpiCarbonText.text = $"{ecoLedgerManager.totalCarbonSavedKg:F1} kg";
        if (kpiLifespanText != null) kpiLifespanText.text = $"+{ecoLedgerManager.totalLifespanAddedYears:F1} yrs";
        if (kpiBadgesText != null) kpiBadgesText.text = $"{claimedCount} / {milestones.Count}";

        // Update the Eco-Badge logo shelf on the Computer UI
        if (badgeLogoSlots != null)
        {
            for (int i = 0; i < badgeLogoSlots.Length; i++)
            {
                if (badgeLogoSlots[i] == null) continue;

                if (i < milestones.Count)
                {
                    EcoMilestoneDefinition m = milestones[i];
                    bool claimed = ecoLedgerManager.IsMilestoneClaimed(m.id);
                    Sprite spriteToUse = m.badgeLogo != null ? m.badgeLogo : fallbackBadgeSprite;

                    badgeLogoSlots[i].gameObject.SetActive(true);
                    if (spriteToUse != null)
                    {
                        badgeLogoSlots[i].sprite = spriteToUse;
                    }
                    badgeLogoSlots[i].color = claimed ? unlockedBadgeColor : lockedBadgeColor;
                }
                else
                {
                    badgeLogoSlots[i].gameObject.SetActive(false);
                }
            }
        }

        // Update each milestone row
        for (int i = 0; i < milestoneEntries.Length; i++)
        {
            MilestoneUIEntry entry = milestoneEntries[i];

            if (i < milestones.Count)
            {
                EcoMilestoneDefinition m = milestones[i];
                float currentVal = ecoLedgerManager.GetMetricValue(m.metric);
                bool reached = ecoLedgerManager.IsMilestoneReached(m);
                bool claimed = ecoLedgerManager.IsMilestoneClaimed(m.id);

                if (entry.titleText != null)
                {
                    entry.titleText.text = m.title;
                }

                if (entry.progressText != null)
                {
                    entry.progressText.text = EcoLedgerManager.FormatMetricProgress(m.metric, currentVal, m.targetValue);
                }

                if (entry.progressBarFill != null)
                {
                    float fill = m.targetValue > 0f ? Mathf.Clamp01(currentVal / m.targetValue) : (reached ? 1f : 0f);
                    entry.progressBarFill.fillAmount = fill;
                }

                if (entry.rewardText != null)
                {
                    entry.rewardText.text = $"+${m.cashReward} · +{m.xpReward} XP";
                }

                if (entry.badgeLogoImage != null)
                {
                    Sprite spriteToUse = m.badgeLogo != null ? m.badgeLogo : fallbackBadgeSprite;
                    if (spriteToUse != null)
                    {
                        entry.badgeLogoImage.sprite = spriteToUse;
                        entry.badgeLogoImage.preserveAspect = true;
                    }
                    entry.badgeLogoImage.color = claimed ? unlockedBadgeColor : lockedBadgeColor;
                }

                if (entry.claimButton != null)
                {
                    entry.claimButton.gameObject.SetActive(true);
                    entry.claimButton.interactable = reached && !claimed;
                }

                if (entry.claimButtonLabel != null)
                {
                    if (claimed)
                    {
                        entry.claimButtonLabel.text = "Claimed";
                    }
                    else if (reached)
                    {
                        entry.claimButtonLabel.text = "Claim Reward";
                    }
                    else
                    {
                        entry.claimButtonLabel.text = "In Progress";
                    }
                }
            }
            else
            {
                if (entry.titleText != null) entry.titleText.text = string.Empty;
                if (entry.progressText != null) entry.progressText.text = string.Empty;
                if (entry.rewardText != null) entry.rewardText.text = string.Empty;
                if (entry.claimButton != null) entry.claimButton.gameObject.SetActive(false);
            }
        }
    }

    private void OnClaimClicked(int index)
    {
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (ecoLedgerManager == null) return;

        ecoLedgerManager.EnsureDefaultMilestones();
        if (index < 0 || index >= ecoLedgerManager.milestones.Count) return;

        if (ecoLedgerManager.ClaimMilestone(ecoLedgerManager.milestones[index].id))
        {
            RefreshUI();
        }
    }
}
