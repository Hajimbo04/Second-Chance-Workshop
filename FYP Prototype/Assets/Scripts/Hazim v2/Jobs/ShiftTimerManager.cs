using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
#if FMOD_UNITY
using FMODUnity;
#endif

/// <summary>
/// Controls the global shift countdown timer, day progression (Days 1 to 3+),
/// rent evaluation, and coordinates Win/Lose evaluation popups.
/// </summary>
[DefaultExecutionOrder(100)]
public class ShiftTimerManager : MonoBehaviour
{
    public static ShiftTimerManager Instance { get; private set; }

    public enum ShiftState
    {
        NotStarted,
        Active,
        Paused,
        DayWon,
        DayLostEviction
    }

    [System.Serializable]
    public class DayConfig
    {
        public int dayNumber = 1;
        public string dayTitle = "Grandpa's Legacy";
        [TextArea(2, 3)]
        public string targetAppliance = "Vintage Radio (Analog circuitry)";
        [Tooltip("Shift duration in seconds (e.g. 180s = 3 minutes).")]
        public float shiftDurationSeconds = 180f;
        [Tooltip("Target daily rent needed to avoid eviction.")]
        public int dailyRentTarget = 50;
    }

    [Header("Day Shift Configurations")]
    public List<DayConfig> dayConfigs = new List<DayConfig>()
    {
        new DayConfig { dayNumber = 1, dayTitle = "Grandpa's Legacy", targetAppliance = "Vintage Radio (Analog circuitry)", shiftDurationSeconds = 180f, dailyRentTarget = 50 },
        new DayConfig { dayNumber = 2, dayTitle = "The Portable Craze", targetAppliance = "Cassette Walkman (Miniature audio)", shiftDurationSeconds = 150f, dailyRentTarget = 90 },
        new DayConfig { dayNumber = 3, dayTitle = "High-Heat Hazard", targetAppliance = "Pop-up Toaster (Mains AC thermal)", shiftDurationSeconds = 120f, dailyRentTarget = 140 }
    };

    [Header("Difficulty Scaling (V2-L14 / V2-L18)")]
    [Tooltip("Optional DifficultyConfig ScriptableObject. If empty, uses the built-in Level 2 curve (240s, -10s/day, floor 90s).")]
    public DifficultyConfig difficultyConfig;
    [Tooltip("When enabled, Day 2+ uses the shorter-shift curve (240s -> -10s/day -> floor 90s) and rent-based win evaluation.")]
    public bool useShorterShiftCurve = true;
    [Tooltip("When enabled, non-tutorial shifts win by meeting dailyRentTarget instead of legacy tool-sorting + delivery-tray rules.")]
    public bool useRentQuotaWinRule = true;
    [Tooltip("Extra shift duration in seconds (e.g., +15s from Deadline Extender upgrade).")]
    public float bonusShiftDurationSeconds = 0f;

    [Header("Tutorial PC Victory")]
    [Tooltip("When this day has a PC assembly, require sorting, electric-box repair, PC repair and walking out through the tutorial exit.")]
    public bool winTutorialAfterPCRepair = true;
    [Tooltip("Only treat Day 1 as the PC tutorial inside tutorialSceneName so Level 2 scenes (e.g. Proto_v4 1 / Level_2) never misfire tutorial logic.")]
    public bool restrictTutorialToScene = true;
    public string tutorialSceneName = "Proto_v4";
    [Tooltip("Starting day number when entering a non-tutorial scene with a fresh Day 1 save.")]
    [Min(1)] public int defaultStartingDayOutsideTutorial = 2;
    [Min(1)] public int tutorialDayNumber = 1;
    [Tooltip("Assign the tutorial Full PC assembly. Auto-found if empty.")]
    public PCAssemblyController tutorialPC;
    public ElectricBoxAssemblyController tutorialElectricBox;
    [Tooltip("Assign the workshop EXIT door, not the tool-spawn door.")]
    public DoorToggleController tutorialExitDoor;
    [SerializeField] private bool tutorialPlayerEntered;
    [SerializeField] private bool tutorialSortingCompleted;
    [SerializeField] private bool tutorialReadyToExit;
    public bool TutorialReadyToExit => tutorialReadyToExit;

    private bool IsTutorialScene()
    {
        if (!restrictTutorialToScene || string.IsNullOrEmpty(tutorialSceneName))
            return true;
        return SceneManager.GetActiveScene().name == tutorialSceneName;
    }

    public bool IsPCTutorial => winTutorialAfterPCRepair &&
        IsTutorialScene() &&
        currentDayConfig != null && currentDayConfig.dayNumber == tutorialDayNumber;

    [Header("Timer State")]
    [SerializeField] private ShiftState currentState = ShiftState.NotStarted;
    public ShiftState CurrentState => currentState;

    [Header("Shift Start")]
    [Tooltip("Start the initial shift from the Start Day UI button. Ignores Auto Start Shift and disables legacy door-trigger startup.")]
    public bool startFromDayButton = true;

    [Tooltip("Legacy automatic startup. Ignored when Start From Day Button is enabled.")]
    public bool autoStartShift = false;

    [Tooltip("Threshold in seconds where low-time visual warnings and audio ticking start.")]
    public float lowTimeThreshold = 30f;

    [Header("System References (Auto-located if null)")]
    public ToolSortingManager toolSortingManager;
    public RepairSummaryUIController repairSummaryUI;
    public SaveManager saveManager;
    public EcoLedgerManager ecoLedger;
    public JobManager jobManager;
    public WorkshopViewManager viewManager;
    public WinPopupUI winPopupUI;
    public LosePopupUI losePopupUI;
    [Tooltip("Optional loss Timeline. The lose panel is shown after this sequence completes.")]
    public LoseCutsceneController loseCutsceneController;

    [Header("Audio SFX Hooks (Unity Audio / Low Yong Seng)")]
    public AudioSource audioSource;
    public AudioClip lowTimeTickClip;
    public AudioClip winFanfareClip;
    public AudioClip loseBuzzerClip;

    [Header("FMOD Event Hooks (Optional)")]
    [Tooltip("Optional FMOD event path for clock ticking, e.g. 'event:/SFX/ClockTick'")]
    public string fmodClockTickEvent = "";
    [Tooltip("Optional FMOD event path for shift win fanfare")]
    public string fmodWinFanfareEvent = "";
    [Tooltip("Optional FMOD event path for eviction buzzer")]
    public string fmodLoseBuzzerEvent = "";

    // Runtime state
    private bool retryInProgress;
    private DayConfig currentDayConfig;
    private float timeRemaining = 0f;
    private float totalShiftDuration = 180f;
    private int lastTickedSecond = -1;

    // Day Start Snapshots (for Eco-Ledger delta & Day Retry rollback)
    private int dayStartCash = 0;
    private float dayStartEWaste = 0f;
    private float dayStartCarbon = 0f;
    private float dayStartLifespan = 0f;
    private int dayStartPartsReused = 0;
    private int dayStartPartsTrashed = 0;
    public int TodayJobsDelivered { get; private set; } = 0;
    public int TodayXPEarned { get; private set; } = 0;
    public int TodayCashEarned => (saveManager != null && saveManager.currentData != null)
        ? Mathf.Max(0, saveManager.currentData.playerCash - dayStartCash)
        : 0;

    // Public properties
    public float TimeRemaining => Mathf.Max(0f, timeRemaining);
    public float TotalDuration => totalShiftDuration;
    public float NormalizedProgress => totalShiftDuration > 0f ? Mathf.Clamp01(timeRemaining / totalShiftDuration) : 0f;
    public bool IsLowTime => currentState == ShiftState.Active && timeRemaining <= lowTimeThreshold;
    public DayConfig CurrentConfig => currentDayConfig;
    public int DayStartCash => dayStartCash;

    // Environmental metrics earned during today's shift
    public float TodayEWaste => ecoLedger != null ? Mathf.Max(0f, ecoLedger.totalEWastePreventedKg - dayStartEWaste) : 0f;
    public float TodayCarbon => ecoLedger != null ? Mathf.Max(0f, ecoLedger.totalCarbonSavedKg - dayStartCarbon) : 0f;
    public float TodayLifespanYears => ecoLedger != null ? Mathf.Max(0f, ecoLedger.totalLifespanAddedYears - dayStartLifespan) : 0f;
    public int TodayPartsReused => ecoLedger != null ? Mathf.Max(0, ecoLedger.partsReusedCount - dayStartPartsReused) : 0;
    public int TodayPartsTrashed => ecoLedger != null ? Mathf.Max(0, ecoLedger.partsTrashedCount - dayStartPartsTrashed) : 0;

    public bool IsCurrentShiftQuotaMet()
    {
        if (currentDayConfig == null) return false;
        int cash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        return cash >= currentDayConfig.dailyRentTarget;
    }

    public void RecordJobDelivered()
    {
        TodayJobsDelivered++;
    }

    // Static events
    public static event Action<float, float> OnTimeUpdated; // (timeRemaining, totalDuration)
    public static event Action<float> OnTimePenaltyApplied; // (penaltySeconds)
    public static event Action<int> OnLowTimeTick;          // (remainingSeconds)
    public static event Action<DayConfig> OnShiftStarted;
    public static event Action<DayConfig> OnShiftWon;
    public static event Action<DayConfig> OnShiftLost;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (audioSource == null) audioSource = GetComponent<AudioSource>();
    }

    private void OnEnable()
    {
        SaveManager.OnXPAdded += HandleXPAdded;
    }

    private void OnDisable()
    {
        SaveManager.OnXPAdded -= HandleXPAdded;
    }

    private void HandleXPAdded(int xp)
    {
        if (currentState == ShiftState.Active && xp > 0)
        {
            TodayXPEarned += xp;
        }
    }

    private void Start()
    {
        // A UI event may have already initialized and started the timer.
        if (currentDayConfig == null)
        {
            LocateDependencies();
            InitializeCurrentDay();
        }

        if (autoStartShift && !startFromDayButton)
        {
            StartShift();
        }
    }

    private void LocateDependencies()
    {
        if (tutorialPC == null) tutorialPC = FindFirstObjectByType<PCAssemblyController>();
        if (tutorialPC != null && tutorialElectricBox != null) tutorialPC.requiredPowerAssembly = tutorialElectricBox;
        if (toolSortingManager == null) toolSortingManager = ToolSortingManager.Instance != null ? ToolSortingManager.Instance : FindFirstObjectByType<ToolSortingManager>();
        if (repairSummaryUI == null) repairSummaryUI = FindFirstObjectByType<RepairSummaryUIController>();
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (ecoLedger == null) ecoLedger = FindFirstObjectByType<EcoLedgerManager>();
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();
        if (winPopupUI == null) winPopupUI = FindFirstObjectByType<WinPopupUI>();
        if (losePopupUI == null) losePopupUI = FindFirstObjectByType<LosePopupUI>();
    }

    /// <summary>
    /// Loads the configuration for the player's saved current day and takes an initial state snapshot.
    /// </summary>
    public void InitializeCurrentDay()
    {
        currentState = ShiftState.NotStarted;
        int dayNum = (saveManager != null) ? saveManager.CurrentDay : 1;
        if (winTutorialAfterPCRepair && restrictTutorialToScene && IsTutorialScene())
        {
            // Always run Proto_v4 as the Day 1 tutorial even if the player's save is already on Day 2+ from Level 2
            dayNum = tutorialDayNumber;
        }
        else if (!IsTutorialScene() && dayNum < defaultStartingDayOutsideTutorial)
        {
            dayNum = defaultStartingDayOutsideTutorial;
            if (saveManager != null && saveManager.currentData != null)
            {
                saveManager.currentData.currentDay = dayNum;
            }
        }

        currentDayConfig = GetConfigForDay(dayNum);
        totalShiftDuration = currentDayConfig.shiftDurationSeconds;
        timeRemaining = totalShiftDuration;
        lastTickedSecond = Mathf.CeilToInt(timeRemaining);
        TodayJobsDelivered = 0;
        TodayXPEarned = 0;

        tutorialPlayerEntered = false;
        tutorialSortingCompleted = false;
        tutorialReadyToExit = false;
        if (tutorialExitDoor != null)
        {
            tutorialExitDoor.SetLocked(false);
            // The physical button opens the entrance; entry then locks it until completion.
            if (IsPCTutorial) tutorialExitDoor.CloseDoor();
        }
        RecordDaySnapshot();
    }

    public DayConfig PreviewNextDayConfig()
    {
        int nextDay = currentDayConfig != null ? currentDayConfig.dayNumber + 1 : 2;
        return GetConfigForDay(nextDay);
    }

    private DayConfig GetConfigForDay(int day)
    {
        float upgradeBonus = UpgradeManager.Instance != null ? UpgradeManager.Instance.GetBonusShiftSeconds() : 0f;
        float totalBonusSeconds = Mathf.Max(0f, bonusShiftDurationSeconds) + Mathf.Max(0f, upgradeBonus);

        if (difficultyConfig != null)
        {
            return difficultyConfig.BuildDayConfig(day, totalBonusSeconds);
        }

        if (useShorterShiftCurve && day >= 2)
        {
            int daysPastDay2 = Mathf.Max(0, day - 2);
            float duration = Mathf.Max(90f, 240f - (daysPastDay2 * 10f)) + totalBonusSeconds;
            int rent = day == 2 ? 90 : (day == 3 ? 140 : 140 + ((day - 3) * 40));

            return new DayConfig
            {
                dayNumber = day,
                dayTitle = $"Workshop Shift - Day {day}",
                targetAppliance = "Endless Repair Orders",
                shiftDurationSeconds = duration,
                dailyRentTarget = rent
            };
        }

        if (dayConfigs != null && dayConfigs.Count > 0)
        {
            DayConfig found = dayConfigs.Find(c => c.dayNumber == day);
            if (found != null)
            {
                return new DayConfig
                {
                    dayNumber = found.dayNumber,
                    dayTitle = found.dayTitle,
                    targetAppliance = found.targetAppliance,
                    shiftDurationSeconds = found.shiftDurationSeconds + totalBonusSeconds,
                    dailyRentTarget = found.dailyRentTarget
                };
            }

            DayConfig last = dayConfigs[dayConfigs.Count - 1];
            int rentScale = last.dailyRentTarget + ((day - last.dayNumber) * 40);
            return new DayConfig
            {
                dayNumber = day,
                dayTitle = $"Shift Day {day}",
                targetAppliance = "Advanced Circular Restorations",
                shiftDurationSeconds = 120f + totalBonusSeconds,
                dailyRentTarget = rentScale
            };
        }

        return new DayConfig { dayNumber = day, dayTitle = $"Day {day}", shiftDurationSeconds = 180f + totalBonusSeconds, dailyRentTarget = 50 };
    }

    /// <summary>
    /// Records a snapshot of player assets at morning start to calculate daily deltas and support clean day retries.
    /// </summary>
    public void RecordDaySnapshot()
    {
        if (saveManager != null && saveManager.currentData != null)
        {
            dayStartCash = saveManager.currentData.playerCash;
            saveManager.RecordDayStartSnapshot();
        }
        else
        {
            dayStartCash = 0;
        }

        if (ecoLedger != null)
        {
            dayStartEWaste = ecoLedger.totalEWastePreventedKg;
            dayStartCarbon = ecoLedger.totalCarbonSavedKg;
            dayStartLifespan = ecoLedger.totalLifespanAddedYears;
            dayStartPartsReused = ecoLedger.partsReusedCount;
            dayStartPartsTrashed = ecoLedger.partsTrashedCount;
        }
    }

    /// <summary>Connect the Start Day button's On Click event to this method.</summary>
    public void StartShiftFromButton()
    {
        StartShift();
    }

    public void StartShift()
    {
        // Reserve the state before publishing events: repeated or recursive calls
        // must never reset the countdown or emit OnShiftStarted twice.
        if (currentState != ShiftState.NotStarted) return;
        if (currentDayConfig == null)
        {
            LocateDependencies();
            InitializeCurrentDay();
        }
        if (loseCutsceneController != null) loseCutsceneController.RestoreGameplay();
        currentState = ShiftState.Active;
        timeRemaining = totalShiftDuration;
        lastTickedSecond = Mathf.CeilToInt(timeRemaining);

        Debug.Log($"[Shift Timer] Shift Started: Day {currentDayConfig.dayNumber} ('{currentDayConfig.dayTitle}'). Duration: {totalShiftDuration}s | Rent Target: ${currentDayConfig.dailyRentTarget}");
        OnShiftStarted?.Invoke(currentDayConfig);
        OnTimeUpdated?.Invoke(timeRemaining, totalShiftDuration);
    }

    public void PauseShift(bool paused)
    {
        if (currentState == ShiftState.Active && paused)
        {
            currentState = ShiftState.Paused;
        }
        else if (currentState == ShiftState.Paused && !paused)
        {
            currentState = ShiftState.Active;
        }
    }

    /// <summary>
    /// Deducts a specified amount of penalty seconds from the remaining shift countdown timer.
    /// Can be triggered by failing speed challenges, breaking parts, or errors.
    /// </summary>
    public void ApplyTimePenalty(float penaltySeconds)
    {
        if (currentState != ShiftState.Active || penaltySeconds <= 0f) return;

        timeRemaining = Mathf.Max(0f, timeRemaining - penaltySeconds);
        lastTickedSecond = Mathf.CeilToInt(timeRemaining);

        Debug.Log($"[Shift Timer] TIME PENALTY APPLIED: -{penaltySeconds:F1}s! Remaining time: {timeRemaining:F1}s.");

        OnTimePenaltyApplied?.Invoke(penaltySeconds);
        OnTimeUpdated?.Invoke(timeRemaining, totalShiftDuration);

        if (timeRemaining <= 0f)
        {
            EvaluateShiftEnd();
        }
    }

    private void Update()
    {
        if (currentState != ShiftState.Active) return;

        RefreshTutorialObjectives();
        timeRemaining -= Time.deltaTime;
        OnTimeUpdated?.Invoke(timeRemaining, totalShiftDuration);

        // Final seconds countdown tick
        if (timeRemaining <= lowTimeThreshold && timeRemaining > 0f)
        {
            int currentSecond = Mathf.CeilToInt(timeRemaining);
            if (currentSecond != lastTickedSecond)
            {
                lastTickedSecond = currentSecond;
                PlayClockTickAudio(currentSecond);
                OnLowTimeTick?.Invoke(currentSecond);
            }
        }

        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            OnTimeUpdated?.Invoke(0f, totalShiftDuration);
            EvaluateShiftEnd();
        }
    }

    /// <summary>
    /// Evaluates workshop status when the shift countdown reaches 0:
    /// - WIN: All tools placed in zones AND job item delivered on tray with passing grade (!= F).
    ///        Shows WinPopupUI and opens RepairSummaryUI panel!
    /// - LOSE: Tools left unsorted OR job not placed on delivery tray OR job received Grade F.
    ///        Shows LosePopupUI with specific failure explanation.
    /// </summary>
    public void EvaluateShiftEnd()
    {
        if (currentState == ShiftState.DayWon || currentState == ShiftState.DayLostEviction) return;

        int playerCash = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerCash : 0;
        int rentTarget = currentDayConfig != null ? currentDayConfig.dailyRentTarget : 0;

        if (IsPCTutorial)
        {
            TriggerLose(playerCash, rentTarget,
                "Time expired! Sort the tools, restore electric-box power, repair the PC and leave the workshop before the shift ends.");
            return;
        }

        if (useRentQuotaWinRule)
        {
            // Decision §8.8: Clear any unfinished customer job item left over at day end
            ClearUnfinishedCustomerJob();

            Debug.Log($"[Shift Timer] Evaluating Level 2 Shift End (Day {currentDayConfig.dayNumber}). Cash: ${playerCash} / Rent: ${rentTarget} | Jobs Delivered: {TodayJobsDelivered}");

            if (playerCash >= rentTarget)
            {
                string summaryNote = $"Rent quota met! Delivered {TodayJobsDelivered} job(s) today.";
                TriggerWin(playerCash, rentTarget, 0, summaryNote);
            }
            else
            {
                TriggerLose(playerCash, rentTarget, "");
            }
            return;
        }

        if (toolSortingManager == null)
        {
            toolSortingManager = ToolSortingManager.Instance != null ? ToolSortingManager.Instance : FindFirstObjectByType<ToolSortingManager>();
        }

        if (repairSummaryUI == null)
        {
            repairSummaryUI = FindFirstObjectByType<RepairSummaryUIController>();
        }

        // Legacy fallback evaluation (only used if useRentQuotaWinRule is disabled)
        int unsortedCount = 0;
        int totalToolsCount = 0;
        bool allToolsSorted = true;

        if (toolSortingManager != null)
        {
            allToolsSorted = toolSortingManager.AreAllToolsSorted(out unsortedCount, out totalToolsCount);
        }
        else
        {
            SortableTool[] tools = FindObjectsByType<SortableTool>(FindObjectsSortMode.None);
            totalToolsCount = tools.Length;
            foreach (SortableTool tool in tools)
            {
                if (tool != null && !tool.IsPlacedInZone) unsortedCount++;
            }
            allToolsSorted = (totalToolsCount > 0 && unsortedCount == 0);
        }

        bool jobDelivered = (repairSummaryUI != null && repairSummaryUI.HasDeliveredJobOnTray);
        bool jobFailedGradeF = (repairSummaryUI != null && repairSummaryUI.IsGradeF);

        if (!jobDelivered)
        {
            WorkshopDropZone[] zones = FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None);
            foreach (WorkshopDropZone zone in zones)
            {
                if (zone != null && zone.isDeliveryTray && zone.IsOccupied && zone.currentItem != null && zone.currentItem.isCustomerItem)
                {
                    jobDelivered = true;
                    if (repairSummaryUI != null)
                    {
                        repairSummaryUI.TriggerPhysicalDelivery(zone.currentItem.gameObject);
                        jobFailedGradeF = repairSummaryUI.IsGradeF;
                    }
                    break;
                }
            }
        }

        if (!allToolsSorted)
        {
            string reason = $"Time expired! You left {unsortedCount} tool(s) scattered or unorganized. All tools must be in racks before shift end.";
            TriggerLose(playerCash, rentTarget, reason);
        }
        else if (!jobDelivered)
        {
            string reason = "Shift ended! You did not place the customer's appliance onto the Delivery Tray.";
            TriggerLose(playerCash, rentTarget, reason);
        }
        else if (jobFailedGradeF)
        {
            string gradeDetail = repairSummaryUI != null ? repairSummaryUI.RecordedGrade : "Grade F (Incomplete Restoration)";
            string reason = $"Customer rejected the repair! {gradeDetail}.\nEnsure internal components, back cover, and screws are all secured.";
            TriggerLose(playerCash, rentTarget, reason);
        }
        else
        {
            TriggerWin(playerCash, rentTarget, totalToolsCount);
        }
    }

    private void ClearUnfinishedCustomerJob()
    {
        if (jobManager == null) jobManager = FindFirstObjectByType<JobManager>();

        PlayerCarryController carry = FindFirstObjectByType<PlayerCarryController>();
        if (carry != null && carry.isCarrying && carry.HeldItem != null && carry.HeldItem.isCustomerItem)
        {
            carry.ForceClearHeldItem(destroyItem: true);
        }

        if (jobManager != null && jobManager.currentActiveItem != null)
        {
            GameObject item = jobManager.currentActiveItem;
            DisassemblyController disasm = item.GetComponent<DisassemblyController>();
            if (disasm != null) disasm.SweepDetachedParts();

            ItemPickupController pickup = item.GetComponent<ItemPickupController>();
            foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
            {
                if (pickup != null && (zone.currentItem == pickup || zone.customerItem == pickup))
                {
                    zone.ClearOccupancy(pickup);
                }
            }

            Destroy(item);
            jobManager.ClearActiveJob();
        }
    }

    /// <summary>Called by the trigger positioned fully inside the workshop.</summary>
    public void RegisterTutorialWorkshopEntry()
    {
        if (currentDayConfig == null || tutorialPlayerEntered ||
            currentState == ShiftState.DayWon || currentState == ShiftState.DayLostEviction) return;

        if (!IsPCTutorial)
        {
            // In Level 2 (Proto_v4 1), still close the Start-Day entrance door behind the player once they walk in
            tutorialPlayerEntered = true;
            if (tutorialExitDoor != null) tutorialExitDoor.CloseDoor();
            return;
        }

        tutorialPlayerEntered = true;
        if (tutorialExitDoor != null) tutorialExitDoor.SetLocked(true);
        RefreshTutorialObjectives();
        Debug.Log("[Tutorial] Player entered. Exit locked until sorting, electric-box repair and PC repair are complete.", this);
    }

    private void RefreshTutorialObjectives()
    {
        if (!IsPCTutorial || currentState != ShiftState.Active) return;
        if (toolSortingManager != null && toolSortingManager.HasCompletedSorting)
            tutorialSortingCompleted = true;
        bool ready = tutorialPlayerEntered && tutorialSortingCompleted && tutorialElectricBox != null && tutorialElectricBox.IsRepaired &&
            tutorialPC != null && tutorialPC.IsReady && tutorialPC.IsRepaired && tutorialPC.IsCaseClosed;
        if (ready == tutorialReadyToExit) return;
        tutorialReadyToExit = ready;
        if (tutorialExitDoor != null)
        {
            tutorialExitDoor.SetLocked(!ready);
            if (ready) tutorialExitDoor.OpenDoor();
        }
        Debug.Log(ready ? "[Tutorial] All three tasks complete. Leave the workshop to win." :
            "[Tutorial] Repair incomplete. Exit locked again.", this);
    }

    public bool TryWinFromWorkshopExit()
    {
        if (!IsPCTutorial || currentState != ShiftState.Active || timeRemaining <= 0f) return false;
        RefreshTutorialObjectives();
        if (!tutorialReadyToExit || tutorialExitDoor == null || !tutorialExitDoor.IsOpen) return false;
        if (viewManager != null && (viewManager.IsInComputerMode || viewManager.IsInWorkshopMode || viewManager.IsTransitioning)) return false;
        foreach (var view in FindObjectsByType<ElectricBoxCloseupView>(FindObjectsSortMode.None))
            if (view.IsActive || view.IsTransitioning) return false;
        int cash = saveManager != null && saveManager.currentData != null ? saveManager.currentData.playerCash : 0;
        TriggerWin(cash, currentDayConfig.dailyRentTarget, toolSortingManager != null ? toolSortingManager.ToolsSorted : 0,
            "Tutorial complete! Tools sorted, power restored, PC repaired and workshop exited.");
        return true;
    }
    private void TriggerWin(int playerCash, int rentTarget, int totalToolsSorted = 0, string customWinMessage = null)
    {
        currentState = ShiftState.DayWon;

        if (saveManager != null)
        {
            if (IsPCTutorial)
            {
                saveManager.MarkLevel1Complete();
            }
            else if (currentDayConfig != null)
            {
                saveManager.RecordBestDay(currentDayConfig.dayNumber);
                saveManager.SaveGame();
            }
        }

        PlayWinAudio();
        OnShiftWon?.Invoke(currentDayConfig);

        // 1. Show Repair Summary Panel (legacy tray flow only)
        if (!useRentQuotaWinRule && repairSummaryUI != null && customWinMessage == null)
        {
            repairSummaryUI.OpenSummaryPanel();
        }

        // 2. Show Win Popup UI
        if (winPopupUI != null)
        {
            string gradeInfo = repairSummaryUI != null ? $"Job Grade: {repairSummaryUI.RecordedGrade}" : "Job Successfully Delivered!";
            string winMsg = customWinMessage ?? $"{gradeInfo}\nAll {totalToolsSorted} tools neatly sorted in placement zones!";
            int currentLvl = (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.playerLevel : 1;
            string tier = saveManager != null ? saveManager.CurrentTierName : SaveManager.GetAccreditationTierName(currentLvl);
            DayConfig nextPreview = PreviewNextDayConfig();

            winPopupUI.ShowWinPopup(
                currentDayConfig,
                playerCash,
                rentTarget,
                TodayEWaste,
                TodayCarbon,
                TodayPartsReused,
                TodayPartsTrashed,
                winMsg,
                TodayLifespanYears,
                TodayXPEarned,
                currentLvl,
                tier,
                nextPreview,
                IsPCTutorial);
        }
        else
        {
            Debug.LogWarning("[Shift Timer] WinPopupUI reference not found! Shift Won.");
        }

        if (viewManager != null) viewManager.RefreshCursorState();
    }

    private void TriggerLose(int playerCash, int rentTarget, string reason = "")
    {
        currentState = ShiftState.DayLostEviction;
        PlayLoseAudio();
        OnShiftLost?.Invoke(currentDayConfig);

        int deficit = Mathf.Max(0, rentTarget - playerCash);
        DayConfig failedDay = currentDayConfig;
        if (loseCutsceneController == null)
            loseCutsceneController = FindFirstObjectByType<LoseCutsceneController>();

        Action showLosePanel = () =>
        {
            // Ignore callbacks from a sequence cancelled by a retry or day change.
            if (this == null || currentState != ShiftState.DayLostEviction || currentDayConfig != failedDay) return;
            if (losePopupUI != null)
                losePopupUI.ShowLosePopup(failedDay, playerCash, rentTarget, deficit, reason);
            else
                Debug.LogWarning($"[Shift Timer] LosePopupUI reference not found! Shift Failed: {reason}");
            if (viewManager != null) viewManager.RefreshCursorState();
        };

        if (loseCutsceneController != null)
            loseCutsceneController.Play(showLosePanel);
        else
            showLosePanel();
    }
    /// <summary>
    /// Pays rent, advances day, saves game progress, and reloads the scene so the player
    /// respawns at the spawn point with the black-screen fade transition.
    /// </summary>
    public void AdvanceToNextDay()
    {
        if (retryInProgress) return;

        ClearUnfinishedCustomerJob();

        // Clean leftover loose items in inbox/delivery trays for a tidy start to the new day
        foreach (WorkshopDropZone zone in FindObjectsByType<WorkshopDropZone>(FindObjectsSortMode.None))
        {
            if (zone == null) continue;
            if ((zone.isInboxTray || zone.isDeliveryTray) && zone.currentItem != null)
            {
                GameObject leftover = zone.currentItem.gameObject;
                zone.ClearOccupancy(zone.currentItem);
                Destroy(leftover);
            }
        }

        int rent = currentDayConfig != null ? currentDayConfig.dailyRentTarget : 0;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager != null && saveManager.currentData != null)
        {
            saveManager.currentData.playerCash = Mathf.Max(0, saveManager.currentData.playerCash - rent);
            int nextDay = (currentDayConfig != null ? currentDayConfig.dayNumber : saveManager.CurrentDay) + 1;
            saveManager.RecordBestDay(nextDay - 1);
            saveManager.AdvanceDay(nextDay);
        }

        Scene scene = gameObject.scene;
        if (string.IsNullOrEmpty(scene.path))
        {
            scene = SceneManager.GetActiveScene();
        }
        if (!string.IsNullOrEmpty(scene.path) && Application.CanStreamedLevelBeLoaded(scene.path))
        {
            retryInProgress = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            if (AudioManager.Instance != null) AudioManager.Instance.PrepareForSceneRetry();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            ScreenFadeTransition fade = ScreenFadeTransition.Instance != null
                ? ScreenFadeTransition.Instance
                : FindFirstObjectByType<ScreenFadeTransition>();

            if (fade != null && fade.isActiveAndEnabled)
            {
                fade.FadeOutAndLoadScene(scene.path);
            }
            else
            {
                SceneManager.LoadScene(scene.path, LoadSceneMode.Single);
            }
            return;
        }

        Debug.LogWarning("[Shift Timer] Scene not in Build Settings; falling back to in-place day advance.", this);

        if (jobManager != null)
        {
            jobManager.GenerateNewJobs();
        }

        InitializeCurrentDay();
        StartShift();

        if (viewManager != null) viewManager.RefreshCursorState();
    }

    /// <summary>
    /// Reloads the gameplay scene and restores the full day-start save snapshot.
    /// </summary>
    public void RetryCurrentDay()
    {
        if (retryInProgress) return;
        Scene scene = gameObject.scene;
        if (string.IsNullOrEmpty(scene.path))
        {
            scene = SceneManager.GetActiveScene();
        }
        if (string.IsNullOrEmpty(scene.path) || !Application.CanStreamedLevelBeLoaded(scene.path))
        {
            Debug.LogError("[Shift Timer] Add this gameplay scene to the active Build Profile scene list before retrying.", this);
            return;
        }
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || !saveManager.PrepareDayStartSceneRetry()) return;
        retryInProgress = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (loseCutsceneController != null) loseCutsceneController.RestoreGameplay();
        if (AudioManager.Instance != null) AudioManager.Instance.PrepareForSceneRetry();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SceneManager.LoadScene(scene.path, LoadSceneMode.Single);
    }
    // --- Audio Feedback Integrations ---
    private void PlayClockTickAudio(int second)
    {
        if (audioSource != null && lowTimeTickClip != null)
        {
            audioSource.PlayOneShot(lowTimeTickClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodClockTickEvent))
        {
            RuntimeManager.PlayOneShot(fmodClockTickEvent);
        }
#endif
    }

    private void PlayWinAudio()
    {
        if (audioSource != null && winFanfareClip != null)
        {
            audioSource.PlayOneShot(winFanfareClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodWinFanfareEvent))
        {
            RuntimeManager.PlayOneShot(fmodWinFanfareEvent);
        }
#endif
    }

    private void PlayLoseAudio()
    {
        if (audioSource != null && loseBuzzerClip != null)
        {
            audioSource.PlayOneShot(loseBuzzerClip);
        }

#if FMOD_UNITY
        if (!string.IsNullOrEmpty(fmodLoseBuzzerEvent))
        {
            RuntimeManager.PlayOneShot(fmodLoseBuzzerEvent);
        }
#endif
    }
}

