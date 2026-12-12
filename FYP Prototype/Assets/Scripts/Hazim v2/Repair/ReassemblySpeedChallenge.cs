using System;
using UnityEngine;
using UnityEngine.UI;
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
    public float timePenaltySeconds = 0f;

    [Header("UI Feedback (Workbench CRT Style)")]
    [Tooltip("Optional container GameObject for the speed challenge badge.")]
    public GameObject badgeRoot;
    [Tooltip("Optional header label (e.g. '▸ REASSEMBLY SPEED BONUS').")]
    public TMP_Text titleLabelText;
    [Tooltip("Text component displaying the countdown timer.")]
    public TMP_Text speedTimerText;
    [Tooltip("Optional horizontal filled Image acting as the draining phosphor progress bar.")]
    public Image timerFillBar;
    [Tooltip("Optional border/outline Image tinted green -> amber -> red based on urgency.")]
    public Image badgeBorderImage;
    [Tooltip("Text component flashing '+$30 | +35 EP' upon success.")]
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
        else if (activeReassembly != null || activeDisassembly != null)
        {
            UnbindCurrent();
        }
    }

    public void BindControllers(ReassemblyController reasm, DisassemblyController disasm)
    {
        UnbindCurrent();

        activeReassembly = reasm;
        activeDisassembly = disasm;
        isChallengeCompleted = false;
        isChallengeActive = false;

        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltTurned += HandleBoltTurned;
            activeDisassembly.OnBoltTightened += HandleBoltTightened;
            activeDisassembly.OnAllBoltsTightened += HandleAllBoltsTightened;
        }
    }

    private void UnbindCurrent()
    {
        activeReassembly = null;

        if (activeDisassembly != null)
        {
            activeDisassembly.OnBoltTurned -= HandleBoltTurned;
            activeDisassembly.OnBoltTightened -= HandleBoltTightened;
            activeDisassembly.OnAllBoltsTightened -= HandleAllBoltsTightened;
            activeDisassembly = null;
        }
    }

    private void HandleBoltTurned()
    {
        // Only start the reassembly speed challenge once the player actually starts screwing bolts back in
        if (activeDisassembly != null && activeDisassembly.isReassemblingBolts)
        {
            TryStartChallenge();
        }
    }

    private void HandleBoltTightened()
    {
        // Fallback: if a bolt finishes tightening before OnBoltTurned triggered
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
            if (titleLabelText != null)
            {
                titleLabelText.text = "▸ REASSEMBLY SPEED BONUS";
                titleLabelText.color = ColPhosphor;
            }
            if (successNoticeText != null) successNoticeText.gameObject.SetActive(false);
            UpdateBadgeUI();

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
        float clamped = Mathf.Max(0f, timeRemaining);
        float norm = totalTargetDuration > 0.01f ? Mathf.Clamp01(clamped / totalTargetDuration) : 0f;
        Color accent = clamped <= 5f ? ColCrimson : (clamped <= 8f ? ColAmber : ColPhosphor);

        if (speedTimerText != null)
        {
            speedTimerText.text = titleLabelText != null
                ? $"{clamped:F1}s"
                : $"<color=#5CFF8A><b>▸ REASSEMBLY</b></color>   {clamped:F1}s";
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
            titleLabelText.text = "✓ REASSEMBLY BONUS";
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
            successNoticeText.text = $"REASSEMBLY BONUS! +${bonusCashReward} · +{bonusEcoReward} EP";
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

