using System;
using UnityEngine;
using UnityEngine.UI;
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
    public float secondsPerBolt = 5.0f;
    [Tooltip("Base extra seconds allowed for stripping the panel once bolts are loose.")]
    public float panelStripGraceSeconds = 4f;

    [Header("Rewards & Penalties")]
    public int bonusCashReward = 25;
    public int bonusEcoReward = 30;
    [Tooltip("Seconds deducted from the shift timer if the player fails this speed challenge.")]
    public float timePenaltySeconds = 0f;

    [Header("UI Feedback (Workbench CRT Style)")]
    [Tooltip("Optional container GameObject for the speed challenge badge.")]
    public GameObject badgeRoot;
    [Tooltip("Optional header label (e.g. '▸ DISASSEMBLY SPEED BONUS').")]
    public TMP_Text titleLabelText;
    [Tooltip("Text component displaying the countdown timer.")]
    public TMP_Text speedTimerText;
    [Tooltip("Optional horizontal filled Image acting as the draining phosphor progress bar.")]
    public Image timerFillBar;
    [Tooltip("Optional border/outline Image tinted green -> amber -> red based on urgency.")]
    public Image badgeBorderImage;
    [Tooltip("Text component flashing '+$25 | +30 EP' upon success.")]
    public TMP_Text successNoticeText;

    private static readonly Color ColPhosphor = new Color(0.3608f, 1f, 0.5412f, 1f);   // #5CFF8A
    private static readonly Color ColAmber    = new Color(1f, 0.7216f, 0.302f, 1f);    // #FFB84D
    private static readonly Color ColCrimson  = new Color(1f, 0.302f, 0.3529f, 1f);    // #FF4D5A
    private static readonly Color ColText     = new Color(0.9098f, 1f, 0.9412f, 1f);   // #E8FFF0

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
        else if (activeDisassembly != null)
        {
            UnbindCurrent();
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
            if (titleLabelText != null)
            {
                titleLabelText.text = "▸ DISASSEMBLY SPEED BONUS";
                titleLabelText.color = ColPhosphor;
            }
            if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);
            UpdateBadgeUI();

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
        float clamped = Mathf.Max(0f, timeRemaining);
        float norm = totalTargetDuration > 0.01f ? Mathf.Clamp01(clamped / totalTargetDuration) : 0f;
        Color accent = clamped <= 5f ? ColCrimson : (clamped <= 8f ? ColAmber : ColPhosphor);

        if (speedTimerText != null)
        {
            speedTimerText.text = titleLabelText != null
                ? $"{clamped:F1}s"
                : $"<color=#5CFF8A><b>▸ DISASSEMBLY</b></color>   {clamped:F1}s";
            speedTimerText.color = clamped <= 5f ? ColCrimson : (clamped <= 8f ? ColAmber : ColText);
        }

        if (titleLabelText != null) titleLabelText.color = accent;
        if (badgeBorderImage != null) badgeBorderImage.color = accent;
        if (timerFillBar != null)
        {
            timerFillBar.fillAmount = norm;
            timerFillBar.color = accent;
        }
    }

    private void ShowSuccessFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(true);
        if (titleLabelText != null)
        {
            titleLabelText.text = "✓ DISASSEMBLY BONUS";
            titleLabelText.color = ColPhosphor;
        }
        if (badgeBorderImage != null) badgeBorderImage.color = ColPhosphor;
        if (timerFillBar != null)
        {
            timerFillBar.fillAmount = 1f;
            timerFillBar.color = ColPhosphor;
        }
        if (speedTimerText != null)
        {
            speedTimerText.text = $"<color=#5CFF8A><b>+${bonusCashReward}  ·  +{bonusEcoReward} EP</b></color>";
            speedTimerText.color = ColPhosphor;
        }

        if (successNoticeText != null)
        {
            successNoticeText.gameObject.SetActive(true);
            successNoticeText.text = $"SPEED BONUS! +${bonusCashReward} · +{bonusEcoReward} EP";
            successNoticeText.color = ColPhosphor;
        }

        // Fade after 3 seconds
        CancelInvoke(nameof(HideFeedback));
        Invoke(nameof(HideFeedback), 3f);
    }

    private void ShowPenaltyFeedback()
    {
        if (badgeRoot != null) badgeRoot.SetActive(true);
        if (titleLabelText != null)
        {
            titleLabelText.text = "✕ TIME EXPIRED";
            titleLabelText.color = ColCrimson;
        }
        if (badgeBorderImage != null) badgeBorderImage.color = ColCrimson;
        if (timerFillBar != null)
        {
            timerFillBar.fillAmount = 0f;
            timerFillBar.color = ColCrimson;
        }
        if (speedTimerText != null)
        {
            speedTimerText.text = $"<color=#FF4D5A><b>-{timePenaltySeconds:F0}s SHIFT TIME</b></color>";
            speedTimerText.color = ColCrimson;
        }

        if (successNoticeText != null)
        {
            successNoticeText.gameObject.SetActive(true);
            successNoticeText.text = $"<color=#FF4D5A>-{timePenaltySeconds:F0}s SHIFT PENALTY</color>";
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

