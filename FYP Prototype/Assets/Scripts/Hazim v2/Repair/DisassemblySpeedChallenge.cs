using System;
using UnityEngine;
using TMPro;
#if FMOD_UNITY
using FMODUnity;
#endif

/// <summary>
/// Triggers a speed bonus countdown during the unscrewing and panel stripping sequence.
/// Starts when the first bolt is unscrewed; completes when the back panel is stripped.
/// Awards bonus cash and Eco-Points if beaten before time runs out.
/// </summary>
public class DisassemblySpeedChallenge : MonoBehaviour
{
    public static DisassemblySpeedChallenge Instance { get; private set; }

    [Header("Challenge Settings")]
    [Tooltip("Time limit per bolt in seconds (e.g. 4.0s per bolt; 4 bolts = 16 seconds speed target).")]
    public float secondsPerBolt = 4.5f;
    [Tooltip("Base extra seconds allowed for stripping the panel once bolts are loose.")]
    public float panelStripGraceSeconds = 4f;

    [Header("Rewards & Penalties")]
    public int bonusCashReward = 25;
    public int bonusEcoReward = 30;
    [Tooltip("Seconds deducted from the shift timer if the player fails this speed challenge.")]
    public float timePenaltySeconds = 15f;

    [Header("UI Feedback (Screen Space / Floating Badge)")]
    [Tooltip("Optional container GameObject for the speed challenge badge.")]
    public GameObject badgeRoot;
    [Tooltip("Text component displaying 'SPEED BONUS: 00:08'.")]
    public TMP_Text speedTimerText;
    [Tooltip("Text component flashing '+25 SPEED BONUS!' upon success.")]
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
    private DisassemblyController activeDisassembly;
    private bool isChallengeActive = false;
    private bool isChallengeCompleted = false;
    private float timeRemaining = 0f;
    private float totalTargetDuration = 0f;

    public bool IsActive => isChallengeActive;
    public float TimeRemaining => Mathf.Max(0f, timeRemaining);

    public static event Action<float> OnSpeedChallengeStarted; // targetDuration
    public static event Action<int, int> OnSpeedChallengeWon;   // (cash, eco)
    public static event Action OnSpeedChallengeExpired;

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
        // Track the current item on workbench
        FindActiveDisassembly();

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

    private void FindActiveDisassembly()
    {
        if (viewManager == null || !viewManager.IsInWorkshopMode)
        {
            if (isChallengeActive) CancelChallenge();
            return;
        }

        if (activeDisassembly == null)
        {
            JobManager jm = FindFirstObjectByType<JobManager>();
            GameObject currentItem = jm != null ? jm.currentActiveItem : null;
            if (currentItem != null)
            {
                DisassemblyController disasm = currentItem.GetComponent<DisassemblyController>();
                if (disasm != null && disasm != activeDisassembly)
                {
                    BindToDisassembly(disasm);
                }
            }
        }
    }

    public void BindToDisassembly(DisassemblyController disasm)
    {
        UnbindCurrent();

        activeDisassembly = disasm;
        isChallengeCompleted = false;
        isChallengeActive = false;

        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltRemoved += HandleBoltRemoved;
            activeDisassembly.OnPanelExtracted += HandlePanelExtracted;
        }
    }

    private void UnbindCurrent()
    {
        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltRemoved -= HandleBoltRemoved;
            activeDisassembly.OnPanelExtracted -= HandlePanelExtracted;
            activeDisassembly = null;
        }
    }

    private void HandleBoltRemoved()
    {
        // If not started yet, start the speed countdown on the very first bolt unbolted!
        if (!isChallengeActive && !isChallengeCompleted && activeDisassembly != null)
        {
            int bolts = Mathf.Max(3, activeDisassembly.totalBolts);
            totalTargetDuration = (bolts * secondsPerBolt) + panelStripGraceSeconds;
            timeRemaining = totalTargetDuration;
            isChallengeActive = true;

            if (badgeRoot != null) badgeRoot.SetActive(true);
            if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);

            Debug.Log($"[Speed Challenge] Disassembly speed challenge started! Target: {totalTargetDuration:F1}s.");
            OnSpeedChallengeStarted?.Invoke(totalTargetDuration);
        }
    }

    private void HandlePanelExtracted(Vector3 pos)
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

        Debug.Log($"[Speed Challenge] SUCCESS! Beaten with {timeRemaining:F1}s remaining. Earned +${bonusCashReward}, +{bonusEcoReward} EP!");
        OnSpeedChallengeWon?.Invoke(bonusCashReward, bonusEcoReward);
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

        Debug.Log($"[Speed Challenge] Time expired! Penalty of -{timePenaltySeconds}s deducted from shift clock.");
        OnSpeedChallengeExpired?.Invoke();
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
            speedTimerText.text = $"⚡ SPEED BONUS: {timeRemaining:F1}s";
            speedTimerText.color = timeRemaining <= 5f ? Color.red : Color.yellow;
        }
    }

    private void ShowSuccessFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(true);
        if (speedTimerText != null)
        {
            speedTimerText.text = $"<color=#66FF66>⚡ BEAT TIMER! +${bonusCashReward}</color>";
        }

        if (successNoticeText != null)
        {
            successNoticeText.gameObject.SetActive(true);
            successNoticeText.text = $"SPEED BONUS!\n+${bonusCashReward} | +{bonusEcoReward} EP";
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

