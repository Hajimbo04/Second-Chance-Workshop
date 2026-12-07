using System.Collections.Generic;
using UnityEngine;
using TMPro;
using DG.Tweening;

/// <summary>
/// Manages the 3D Trophy Display Shelf in the workshop.
/// Automatically unlocks and animates each low-poly 3D trophy when its matching
/// Eco-Ledger Milestone is claimed on the Computer OS.
/// </summary>
public class TrophyDisplayShelf : MonoBehaviour
{
    [System.Serializable]
    public struct TrophySlot
    {
        [Tooltip("Must match the EcoLedgerManager milestone ID (e.g., eco_ewaste_3, eco_parts_10, eco_carbon_20, eco_lifespan_10, eco_ewaste_15, eco_carbon_75).")]
        public string milestoneId;
        [Tooltip("Optional title displayed on plaqueText when unlocked.")]
        public string trophyTitle;
        [Tooltip("Your pre-placed low-poly 3D trophy model on the shelf (starts hidden until claimed).")]
        public GameObject trophyModel;
        [Tooltip("Optional locked pedestal / hologram silhouette shown while locked.")]
        public GameObject lockedSilhouette;
        [Tooltip("Optional world-space nameplate text below the trophy.")]
        public TMP_Text plaqueText;
    }

    [Header("References")]
    public EcoLedgerManager ecoLedgerManager;

    [Header("Trophy Pedestal Slots (6 Eco Milestones)")]
    public List<TrophySlot> trophySlots = new List<TrophySlot>();

    [Header("Unlock Pop-In Animation")]
    public float popInDuration = 0.45f;

    private Vector3[] originalScales;
    private bool[] wasUnlocked;

    private void Awake()
    {
        CacheInitialScales();
    }

    private void OnEnable()
    {
        EcoLedgerManager.OnEcoMilestonesChanged += RefreshTrophiesAnimated;
    }

    private void OnDisable()
    {
        EcoLedgerManager.OnEcoMilestonesChanged -= RefreshTrophiesAnimated;
    }

    private void Start()
    {
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        CacheInitialScales();
        RefreshTrophies(animateNewlyUnlocked: false);
    }

    private void CacheInitialScales()
    {
        int count = trophySlots != null ? trophySlots.Count : 0;
        if (originalScales != null && originalScales.Length == count) return;

        originalScales = new Vector3[count];
        wasUnlocked = new bool[count];
        for (int i = 0; i < count; i++)
        {
            originalScales[i] = trophySlots[i].trophyModel != null
                ? trophySlots[i].trophyModel.transform.localScale
                : Vector3.one;
        }
    }

    private void RefreshTrophiesAnimated()
    {
        RefreshTrophies(animateNewlyUnlocked: true);
    }

    public void RefreshTrophies(bool animateNewlyUnlocked)
    {
        if (ecoLedgerManager == null) ecoLedgerManager = FindFirstObjectByType<EcoLedgerManager>();
        if (trophySlots == null) return;
        CacheInitialScales();

        for (int i = 0; i < trophySlots.Count; i++)
        {
            TrophySlot slot = trophySlots[i];
            bool unlocked = ecoLedgerManager != null && ecoLedgerManager.IsMilestoneClaimed(slot.milestoneId);
            bool newlyUnlocked = unlocked && !wasUnlocked[i];
            wasUnlocked[i] = unlocked;

            if (slot.lockedSilhouette != null)
            {
                slot.lockedSilhouette.SetActive(!unlocked);
            }

            if (slot.plaqueText != null)
            {
                slot.plaqueText.text = unlocked
                    ? (!string.IsNullOrWhiteSpace(slot.trophyTitle) ? slot.trophyTitle : slot.milestoneId)
                    : "???";
            }

            if (slot.trophyModel != null)
            {
                slot.trophyModel.SetActive(unlocked);
                if (unlocked)
                {
                    Transform t = slot.trophyModel.transform;
                    t.DOKill();
                    if (animateNewlyUnlocked && newlyUnlocked && popInDuration > 0f)
                    {
                        t.localScale = Vector3.zero;
                        t.DOScale(originalScales[i], popInDuration)
                            .SetEase(Ease.OutBack)
                            .SetUpdate(true);
                    }
                    else
                    {
                        t.localScale = originalScales[i];
                    }
                }
            }
        }
    }
}
