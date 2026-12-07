using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;

/// <summary>
/// Lightweight gameplay analytics logger for FYP Phase 2 evaluation (Research Objective 3).
/// 1. Writes detailed per-event rows to a local CSV in Application.persistentDataPath/Analytics/.
/// 2. Optionally posts a shift/session summary to a Google Form (formResponse URL) via UnityWebRequest
///    so remote .exe playtesters automatically populate a central Google Sheet.
/// </summary>
public class AnalyticsLogger : MonoBehaviour
{
    public static AnalyticsLogger Instance { get; private set; }

    [Header("Local CSV Backup")]
    [SerializeField] private bool enableLocalCsv = true;
    [SerializeField] private bool verboseLogs = true;

    [Header("Remote Google Form Auto-POST (Optional)")]
    [Tooltip("Enable to silently send shift/session summaries to your Google Form.")]
    [SerializeField] private bool enableRemoteUpload = true;
    [Tooltip("Google Form submission URL ending in /formResponse")]
    [SerializeField] private string googleFormUrl = "";

    [Header("Google Form Entry IDs (e.g. entry.123456789)")]
    [SerializeField] private string entrySessionId = "";
    [SerializeField] private string entryDay = "";
    [SerializeField] private string entryShiftResult = "";
    [SerializeField] private string entryDurationSec = "";
    [SerializeField] private string entryJobsDelivered = "";
    [SerializeField] private string entryAvgQuality = "";
    [SerializeField] private string entryWrongShopCount = "";
    [SerializeField] private string entryEcoDetailsOpened = "";
    [SerializeField] private string entryUpgradesBought = "";
    [SerializeField] private string entryLevelAndCash = "";
    [SerializeField] private string entryEcoSummary = "";
    [SerializeField] private string entryBestDay = "";

    private string sessionId;
    private float sessionStartRealtime;
    private float shiftStartRealtime;
    private float currentJobStartRealtime = -1f;
    private string csvFilePath;

    // Per-shift summary counters for Google Form upload
    private int shiftJobsDelivered;
    private float shiftQualitySum;
    private int shiftWrongShopCount;
    private int shiftEcoDetailsOpened;
    private int shiftUpgradesBought;
    private bool hasUnsentEvents;

    private static AnalyticsLogger pendingConfigSource;

    private void Awake()
    {
        bool isSharedGameObject = GetComponents<MonoBehaviour>().Length > 1 || transform.parent != null;

        if (Instance != null && Instance != this)
        {
            if (isSharedGameObject)
            {
                enabled = false;
                Destroy(this);
            }
            else
            {
                Destroy(gameObject);
            }
            return;
        }

        if (pendingConfigSource != null)
        {
            CopyConfigFrom(pendingConfigSource);
            pendingConfigSource = null;
        }
        else if (isSharedGameObject)
        {
            // Never call DontDestroyOnLoad on a shared scene manager GameObject —
            // that moves scene-bound managers (like ShiftTimerManager) into the
            // DontDestroyOnLoad scene and breaks scene reload / retry checks.
            pendingConfigSource = this;
            GameObject host = new GameObject("AnalyticsLogger");
            host.AddComponent<AnalyticsLogger>();
            enabled = false;
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        sessionId = Guid.NewGuid().ToString("N").Substring(0, 8);
        sessionStartRealtime = Time.realtimeSinceStartup;
        shiftStartRealtime = sessionStartRealtime;

        InitializeLocalCsv();
        LogEvent("SessionStart", SceneManager.GetActiveScene().name, 0f, 0f, 0, 0, "Logger initialized");
    }

    private void CopyConfigFrom(AnalyticsLogger source)
    {
        enableLocalCsv = source.enableLocalCsv;
        verboseLogs = source.verboseLogs;
        enableRemoteUpload = source.enableRemoteUpload;
        googleFormUrl = source.googleFormUrl;
        entrySessionId = source.entrySessionId;
        entryDay = source.entryDay;
        entryShiftResult = source.entryShiftResult;
        entryDurationSec = source.entryDurationSec;
        entryJobsDelivered = source.entryJobsDelivered;
        entryAvgQuality = source.entryAvgQuality;
        entryWrongShopCount = source.entryWrongShopCount;
        entryEcoDetailsOpened = source.entryEcoDetailsOpened;
        entryUpgradesBought = source.entryUpgradesBought;
        entryLevelAndCash = source.entryLevelAndCash;
        entryEcoSummary = source.entryEcoSummary;
        entryBestDay = source.entryBestDay;
    }

    private void OnEnable()
    {
        JobManager.OnJobAccepted += HandleJobAccepted;
        ShopDeliveryPoint.OnJobDelivered += HandleJobDelivered;
        ShopDeliveryPoint.OnWrongShopAttempt += HandleWrongShopAttempt;
        ShopDeliveryPopupUI.OnEcoDetailsOpened += HandleEcoDetailsOpened;
        UpgradeManager.OnUpgradePurchased += HandleUpgradePurchased;
        SaveManager.OnWorkshopLevelUp += HandleLevelUp;
        ShiftTimerManager.OnShiftWon += HandleShiftWon;
        ShiftTimerManager.OnShiftLost += HandleShiftLost;
    }

    private void OnDisable()
    {
        JobManager.OnJobAccepted -= HandleJobAccepted;
        ShopDeliveryPoint.OnJobDelivered -= HandleJobDelivered;
        ShopDeliveryPoint.OnWrongShopAttempt -= HandleWrongShopAttempt;
        ShopDeliveryPopupUI.OnEcoDetailsOpened -= HandleEcoDetailsOpened;
        UpgradeManager.OnUpgradePurchased -= HandleUpgradePurchased;
        SaveManager.OnWorkshopLevelUp -= HandleLevelUp;
        ShiftTimerManager.OnShiftWon -= HandleShiftWon;
        ShiftTimerManager.OnShiftLost -= HandleShiftLost;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void OnApplicationQuit()
    {
        float totalDuration = Time.realtimeSinceStartup - sessionStartRealtime;
        LogEvent("SessionEnd", SceneManager.GetActiveScene().name, totalDuration, 0f, 0, 0, "ApplicationQuit");

        if (hasUnsentEvents)
        {
            SendGoogleFormSummary("Quit", null);
        }
    }

    // -------------------------------------------------------------------------
    // Event Handlers
    // -------------------------------------------------------------------------

    private void HandleJobAccepted(ItemData itemData)
    {
        currentJobStartRealtime = Time.realtimeSinceStartup;
        hasUnsentEvents = true;
        string itemName = itemData != null ? itemData.itemName : "Unknown";
        LogEvent("JobAccepted", itemName, 0f, 0f, 0, 0, "");
    }

    private void HandleJobDelivered(ShopDeliveryPoint point, ItemData itemData, int cashEarned, int xpEarned, float qualityPercent)
    {
        float repairDuration = currentJobStartRealtime > 0f
            ? Mathf.Max(0f, Time.realtimeSinceStartup - currentJobStartRealtime)
            : 0f;
        currentJobStartRealtime = -1f;

        shiftJobsDelivered++;
        shiftQualitySum += qualityPercent;
        hasUnsentEvents = true;

        string itemName = itemData != null ? itemData.itemName : "Unknown";
        string shopName = point != null ? point.GetDisplayName() : "Shop";
        LogEvent("JobDelivered", itemName, repairDuration, qualityPercent, cashEarned, xpEarned, $"Shop={shopName}");
    }

    private void HandleWrongShopAttempt(ShopDeliveryPoint point, ItemData itemData)
    {
        shiftWrongShopCount++;
        hasUnsentEvents = true;

        string itemName = itemData != null ? itemData.itemName : "Unknown";
        string shopName = point != null ? point.GetDisplayName() : "Shop";
        LogEvent("WrongShopAttempt", itemName, 0f, 0f, 0, 0, $"AttemptedShop={shopName}");
    }

    private void HandleEcoDetailsOpened(ItemData itemData)
    {
        shiftEcoDetailsOpened++;
        hasUnsentEvents = true;

        string itemName = itemData != null ? itemData.itemName : "Unknown";
        LogEvent("EcoDetailsOpened", itemName, 0f, 0f, 0, 0, "OptInLearnMore");
    }

    private void HandleUpgradePurchased(UpgradeData upgrade)
    {
        shiftUpgradesBought++;
        hasUnsentEvents = true;

        string upgradeName = upgrade != null ? upgrade.displayName : "Unknown";
        int cost = upgrade != null ? -upgrade.cashCost : 0;
        LogEvent("UpgradePurchased", upgradeName, 0f, 0f, cost, 0, upgrade != null ? upgrade.upgradeType.ToString() : "");
    }

    private void HandleLevelUp(int newLevel, string tierName)
    {
        hasUnsentEvents = true;
        LogEvent("LevelUp", tierName ?? $"Level {newLevel}", 0f, 0f, 0, 0, $"NewLevel={newLevel}");
    }

    private void HandleShiftWon(ShiftTimerManager.DayConfig config)
    {
        float shiftDuration = Time.realtimeSinceStartup - shiftStartRealtime;
        string notes = config != null ? $"RentTarget={config.dailyRentTarget}" : "";
        LogEvent("ShiftWon", config != null ? config.dayTitle : "Day", shiftDuration, 0f, 0, 0, notes);
        SendGoogleFormSummary("Win", config);
        ResetShiftCounters();
    }

    private void HandleShiftLost(ShiftTimerManager.DayConfig config)
    {
        float shiftDuration = Time.realtimeSinceStartup - shiftStartRealtime;
        string notes = config != null ? $"RentTarget={config.dailyRentTarget}" : "";
        LogEvent("ShiftLost", config != null ? config.dayTitle : "Day", shiftDuration, 0f, 0, 0, notes);
        SendGoogleFormSummary("Lose", config);
        ResetShiftCounters();
    }

    private void ResetShiftCounters()
    {
        shiftStartRealtime = Time.realtimeSinceStartup;
        shiftJobsDelivered = 0;
        shiftQualitySum = 0f;
        shiftWrongShopCount = 0;
        shiftEcoDetailsOpened = 0;
        shiftUpgradesBought = 0;
        hasUnsentEvents = false;
    }

    // -------------------------------------------------------------------------
    // Local CSV Writing
    // -------------------------------------------------------------------------

    private void InitializeLocalCsv()
    {
        if (!enableLocalCsv) return;

        try
        {
            string dir = Path.Combine(Application.persistentDataPath, "Analytics");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            csvFilePath = Path.Combine(dir, $"session_{stamp}_{sessionId}.csv");

            string header = "Timestamp,SessionId,SessionElapsedSec,SceneName,Day,BestDay,EventType,ItemOrTarget,DurationSec,QualityPercent,CashDelta,XPDelta,TotalCash,WorkshopLevel,TotalEWasteKg,TotalCarbonKg,Notes";
            File.WriteAllText(csvFilePath, header + Environment.NewLine);

            if (verboseLogs)
            {
                Debug.Log($"[AnalyticsLogger] Local CSV initialized at: {csvFilePath}");
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AnalyticsLogger] Failed to initialize CSV: {ex.Message}");
            enableLocalCsv = false;
        }
    }

    private void LogEvent(string eventType, string itemOrTarget, float durationSec, float qualityPercent, int cashDelta, int xpDelta, string notes)
    {
        if (!enableLocalCsv || string.IsNullOrEmpty(csvFilePath)) return;

        try
        {
            SaveManager save = FindFirstObjectByType<SaveManager>();
            EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();

            int day = (save != null && save.currentData != null) ? save.currentData.currentDay : 1;
            int bestDay = (save != null && save.currentData != null) ? save.currentData.bestDay : 0;
            int totalCash = (save != null && save.currentData != null) ? save.currentData.playerCash : 0;
            int level = (save != null && save.currentData != null) ? save.currentData.playerLevel : 1;
            float eWaste = eco != null ? eco.totalEWastePreventedKg : 0f;
            float carbon = eco != null ? eco.totalCarbonSavedKg : 0f;
            float elapsed = Time.realtimeSinceStartup - sessionStartRealtime;

            string line = string.Join(",",
                EscapeCsv(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                EscapeCsv(sessionId),
                elapsed.ToString("F2", CultureInfo.InvariantCulture),
                EscapeCsv(SceneManager.GetActiveScene().name),
                day.ToString(CultureInfo.InvariantCulture),
                bestDay.ToString(CultureInfo.InvariantCulture),
                EscapeCsv(eventType),
                EscapeCsv(itemOrTarget),
                durationSec.ToString("F2", CultureInfo.InvariantCulture),
                qualityPercent.ToString("F1", CultureInfo.InvariantCulture),
                cashDelta.ToString(CultureInfo.InvariantCulture),
                xpDelta.ToString(CultureInfo.InvariantCulture),
                totalCash.ToString(CultureInfo.InvariantCulture),
                level.ToString(CultureInfo.InvariantCulture),
                eWaste.ToString("F2", CultureInfo.InvariantCulture),
                carbon.ToString("F2", CultureInfo.InvariantCulture),
                EscapeCsv(notes));

            File.AppendAllText(csvFilePath, line + Environment.NewLine);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AnalyticsLogger] CSV write failed: {ex.Message}");
        }
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        if (value.Contains(",") || value.Contains("\"") || value.Contains("\n") || value.Contains("\r"))
        {
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
        return value;
    }

    // -------------------------------------------------------------------------
    // Remote Google Form Auto-POST
    // -------------------------------------------------------------------------

    private void SendGoogleFormSummary(string shiftResult, ShiftTimerManager.DayConfig config)
    {
        if (!enableRemoteUpload || string.IsNullOrWhiteSpace(googleFormUrl)) return;

        try
        {
            SaveManager save = FindFirstObjectByType<SaveManager>();
            EcoLedgerManager eco = FindFirstObjectByType<EcoLedgerManager>();

            int day = config != null
                ? config.dayNumber
                : ((save != null && save.currentData != null) ? save.currentData.currentDay : 1);
            int bestDay = (save != null && save.currentData != null) ? save.currentData.bestDay : 0;
            int totalCash = (save != null && save.currentData != null) ? save.currentData.playerCash : 0;
            int level = (save != null && save.currentData != null) ? save.currentData.playerLevel : 1;
            float eWaste = eco != null ? eco.totalEWastePreventedKg : 0f;
            float carbon = eco != null ? eco.totalCarbonSavedKg : 0f;
            float lifespan = eco != null ? eco.totalLifespanAddedYears : 0f;

            float durationSec = Time.realtimeSinceStartup - shiftStartRealtime;
            float avgQuality = shiftJobsDelivered > 0 ? (shiftQualitySum / shiftJobsDelivered) : 0f;

            WWWForm form = new WWWForm();
            AddFormField(form, entrySessionId, sessionId);
            AddFormField(form, entryDay, $"{SceneManager.GetActiveScene().name} | Day {day}");
            AddFormField(form, entryShiftResult, shiftResult);
            AddFormField(form, entryDurationSec, durationSec.ToString("F1", CultureInfo.InvariantCulture));
            AddFormField(form, entryJobsDelivered, shiftJobsDelivered.ToString(CultureInfo.InvariantCulture));
            AddFormField(form, entryAvgQuality, avgQuality.ToString("F1", CultureInfo.InvariantCulture));
            AddFormField(form, entryWrongShopCount, shiftWrongShopCount.ToString(CultureInfo.InvariantCulture));
            AddFormField(form, entryEcoDetailsOpened, shiftEcoDetailsOpened.ToString(CultureInfo.InvariantCulture));
            AddFormField(form, entryUpgradesBought, shiftUpgradesBought.ToString(CultureInfo.InvariantCulture));
            AddFormField(form, entryLevelAndCash, $"Lvl {level} | ${totalCash}");
            AddFormField(form, entryEcoSummary,
                $"EWaste:{eWaste.ToString("F2", CultureInfo.InvariantCulture)}kg | " +
                $"CO2:{carbon.ToString("F2", CultureInfo.InvariantCulture)}kg | " +
                $"Life:+{lifespan.ToString("F1", CultureInfo.InvariantCulture)}y");
            AddFormField(form, entryBestDay, bestDay.ToString(CultureInfo.InvariantCulture));

            if (gameObject.activeInHierarchy)
            {
                StartCoroutine(PostFormCoroutine(googleFormUrl, form, shiftResult));
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[AnalyticsLogger] Remote upload prep failed: {ex.Message}");
        }
    }

    private static void AddFormField(WWWForm form, string entryId, string value)
    {
        if (!string.IsNullOrWhiteSpace(entryId))
        {
            form.AddField(entryId.Trim(), value ?? "");
        }
    }

    private IEnumerator PostFormCoroutine(string url, WWWForm form, string shiftResult)
    {
        using (UnityWebRequest request = UnityWebRequest.Post(url, form))
        {
            request.timeout = 8;
            yield return request.SendWebRequest();

            if (verboseLogs)
            {
                if (request.result == UnityWebRequest.Result.Success)
                {
                    Debug.Log($"[AnalyticsLogger] Uploaded '{shiftResult}' summary to Google Form.");
                }
                else
                {
                    Debug.LogWarning($"[AnalyticsLogger] Google Form upload skipped/failed ({request.error}). Local CSV backup is intact.");
                }
            }
        }
    }
}
