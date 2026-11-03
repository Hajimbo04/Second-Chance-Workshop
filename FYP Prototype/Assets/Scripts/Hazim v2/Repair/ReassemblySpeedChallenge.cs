using System;
using UnityEngine;
using TMPro;
#if FMOD_UNITY
using FMODUnity;
#endif

/// <summary>
/// Triggers a speed bonus countdown during the reassembly sequence.
/// Starts when the back panel is snapped into place or when the first bolt begins reassembly.
/// Completes when all bolts are fully tightened and secured back onto the appliance.
/// Awards bonus cash and Eco-Points if beaten before time runs out.
/// </summary>
public class ReassemblySpeedChallenge : MonoBehaviour
{
    public static ReassemblySpeedChallenge Instance { get; private set; }

    [Header("Challenge Settings")]
    [Tooltip("Time limit per bolt to place and tighten (in seconds).")]
    public float secondsPerBolt = 5.0f;
    [Tooltip("Extra seconds allowed for positioning and snapping the back panel.")]
    public float panelSnapGraceSeconds = 5f;

    [Header("Rewards & Penalties")]
    public int bonusCashReward = 30;
    public int bonusEcoReward = 35;
    [Tooltip("Seconds deducted from the shift timer if the player fails this speed challenge.")]
    public float timePenaltySeconds = 15f;

    [Header("UI Feedback (Screen Space / Floating Badge)")]
    [Tooltip("Optional container GameObject for the speed challenge badge.")]
    public GameObject badgeRoot;
    [Tooltip("Text component displaying 'REASSEMBLY SPEED: 00:15'.")]
    public TMP_Text speedTimerText;
    [Tooltip("Text component flashing '+30 REASSEMBLY BONUS!' upon success.")]
    public TMP_Text successNoticeText;

    [Header("Audio SFX")]
    public AudioSource audioSource;
    public AudioClip challengeSuccessClip;
    public AudioClip challengePenaltyClip;
    public string fmodSuccessEvent = "";
    public string fmodPenaltyEvent = "";

    [Header("Dependencies")]
    public ShiftTimerManager timerManager;
    public SaveManager saveManager;
    public EcoLedgerManager ecoLedger;
    public WorkshopViewManager viewManager;

    // Runtime state
    private ReassemblyController activeReassembly;
    private DisassemblyController activeDisassembly;
    private bool isChallengeActive = false;
    private bool isChallengeCompleted = false;
    private float timeRemaining = 0f;
    private float totalTargetDuration = 0f;

    public bool IsActive => isChallengeActive;
    public float TimeRemaining => Mathf.Max(0f, timeRemaining);

    public static event Action<float> OnReassemblySpeedStarted; // targetDuration
    public static event Action<int, int> OnReassemblySpeedWon;   // (cash, eco)
    public static event Action OnReassemblySpeedExpired;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (badgeRoot != null) badgeRoot.SetActive(false);
        if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);
    }

    private void Start()
    {
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
    }

    private void Update()
    {
        FindActiveControllers();

        if (isChallengeActive)
        {
            timeRemaining -= Time.deltaTime;
            UpdateBadgeUI();

            if (timeRemaining <= 0f)
            {
                ExpireChallenge();
            }
        }
    }

    private void FindActiveControllers()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode)
        {
            if (isChallengeActive) CancelChallenge();
            return;
        }

        if (activeReassembly == null || activeDisassembly == null)
        {
            JobManager jm = FindFirstObjectByType<JobManager>();
            GameObject currentItem = jm != null ? jm.currentActiveItem : null;
            if (currentItem != null)
            {
                ReassemblyController reasm = currentItem.GetComponent<ReassemblyController>();
                DisassemblyController disasm = currentItem.GetComponent<DisassemblyController>();

                if (reasm != null && disasm != null && (reasm != activeReassembly || disasm != activeDisassembly))
                {
                    BindControllers(reasm, disasm);
                }
            }
        }
    }

    public void BindControllers(ReassemblyController reasm, DisassemblyController disasm)
    {
        UnbindCurrent();

        activeReassembly = reasm;
        activeDisassembly = disasm;
        isChallengeCompleted = false;
        isChallengeActive = false;

        if (activeReassembly != null)
        {
            activeReassembly.OnBackPanelInstalled += HandleBackPanelInstalled;
        }

        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltTightened += HandleBoltTightened;
            activeDisassembly.OnAllBoltsTightened += HandleAllBoltsTightened;
        }
    }

    private void UnbindCurrent()
    {
        if (activeReassembly != null)
        {
            activeReassembly.OnBackPanelInstalled -= HandleBackPanelInstalled;
            activeReassembly = null;
        }

        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltTightened -= HandleBoltTightened;
            activeDisassembly.OnAllBoltsTightened -= HandleAllBoltsTightened;
            activeDisassembly = null;
        }
    }

    private void HandleBackPanelInstalled()
    {
        // Start challenge when the back panel is put back on
        TryStartChallenge();
    }

    private void HandleBoltTightened()
    {
        // Fallback: If player began tightening without back panel event triggering first
        TryStartChallenge();
    }

    private void TryStartChallenge()
    {
        if (!isChallengeActive && !isChallengeCompleted && activeDisassembly != null)
        {
            int bolts = Mathf.Max(3, activeDisassembly.totalBolts);
            totalTargetDuration = (bolts * secondsPerBolt) + panelSnapGraceSeconds;
            timeRemaining = totalTargetDuration;
            isChallengeActive = true;

            if (badgeRoot != null) badgeRoot.SetActive(true);
            if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);

            Debug.Log($"[Reassembly Challenge] Reassembly speed challenge started! Target: {totalTargetDuration:F1}s.");
            OnReassemblySpeedStarted?.Invoke(totalTargetDuration);
        }
    }

    private void HandleAllBoltsTightened()
    {
        if (isChallengeActive && timeRemaining > 0f)
        {
            CompleteChallengeSuccess();
        }
    }

    private void CompleteChallengeSuccess()
    {
        isChallengeActive = false;
        isChallengeCompleted = true;

        if (saveManager != null && saveManager.currentData != null)
        {
            saveManager.currentData.playerCash += bonusCashReward;
            saveManager.currentData.totalEcoPoints += bonusEcoReward;
            saveManager.UpdateAccreditationHUD();
        }

        if (ecoLedger != null)
        {
            ecoLedger.UpdateCashUI();
        }

        PlaySuccessAudio();
        ShowSuccessFeedback();

        Debug.Log($"[Reassembly Challenge] SUCCESS! Reassembly completed with {timeRemaining:F1}s remaining. Earned +${bonusCashReward}, +{bonusEcoReward} EP!");
        OnReassemblySpeedWon?.Invoke(bonusCashReward, bonusEcoReward);
    }

    private void ExpireChallenge()
    {
        isChallengeActive = false;
        isChallengeCompleted = true;

        // Apply shift timer penalty
        if (timerManager == null) timerManager = ShiftTimerManager.Instance != null ? ShiftTimerManager.Instance : FindFirstObjectByType<ShiftTimerManager>();
        if (timerManager != null && timePenaltySeconds > 0f)
        {
            timerManager.ApplyTimePenalty(timePenaltySeconds);
        }

        PlayPenaltyAudio();
        ShowPenaltyFeedback();

        Debug.Log($"[Reassembly Challenge] Time expired! Penalty of -{timePenaltySeconds}s deducted from shift clock.");
        OnReassemblySpeedExpired?.Invoke();
    }

    private void CancelChallenge()
    {
        isChallengeActive = false;
        if (badgeRoot != null) badgeRoot.SetActive(false);
        if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);
    }

    private void UpdateBadgeUI()
    {
        if (speedTimerText != null)
        {
            speedTimerText.text = $"⚡ REASSEMBLY BONUS: {timeRemaining:F1}s";
            speedTimerText.color = timeRemaining <= 5f ? Color.red : Color.cyan;
        }
    }

    private void ShowSuccessFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(true);
        if (speedTimerText != null)
        {
            speedTimerText.text = $"<color=#66FF66>⚡ REASSEMBLED IN TIME! +${bonusCashReward}</color>";
        }

        if (successNoticeText != null)
        {
            successNoticeText.gameObject.SetActive(true);
            successNoticeText.text = $"REASSEMBLY BONUS!\n+${bonusCashReward} | +{bonusEcoReward} EP";
        }

        // Fade after 3 seconds
        CancelInvoke(nameof(HideFeedback));
        Invoke(nameof(HideFeedback), 3f);
    }

    private void ShowPenaltyFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(true);
        if (speedTimerText != null)
        {
            speedTimerText.text = $"<color=#FF4444>⚡ TIME EXPIRED! -{timePenaltySeconds:F0}s</color>";
        }

        if (successNoticeText != null)
        {
            successNoticeText.gameObject.SetActive(true);
            successNoticeText.text = $"<color=#FF4444>PENALTY INFLICTED!\n-{timePenaltySeconds:F0}s SHIFT TIME</color>";
        }

        // Fade after 3 seconds
        CancelInvoke(nameof(HideFeedback));
        Invoke(nameof(HideFeedback), 3f);
    }

    private void HideFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(false);
        if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);
    }

    private void PlayPenaltyAudio()
    {
        if (audioSource != null && challengePenaltyClip != null)
        {
            audioSource.PlayOneShot(challengePenaltyClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodPenaltyEvent))
        {
            RuntimeManager.PlayOneShot(fmodPenaltyEvent);
        }
#endif
    }

    private void PlaySuccessAudio()
    {
        if (audioSource != null && challengeSuccessClip != null)
        {
            audioSource.PlayOneShot(challengeSuccessClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodSuccessEvent))
        {
            RuntimeManager.PlayOneShot(fmodSuccessEvent);
        }
#endif
    }

    private void OnDestroy()
    {
        UnbindCurrent();
    }
}

