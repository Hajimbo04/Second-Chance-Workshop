using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

[DisallowMultipleComponent]
[RequireComponent(typeof(StorageLocker))]
public sealed class LockerSpawnCountCollector : MonoBehaviour
{
    [Serializable]
    private class CountField
    {
        public GameObject prefab;
        public string entryId;
    }

    [SerializeField] private string googleFormUrl;
    [SerializeField] private List<CountField> countFields = new List<CountField>();

    private readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private readonly Dictionary<string, int> sessionTotals = new Dictionary<string, int>(StringComparer.Ordinal);
    private bool sending;
    private bool submissionRequested;

    private void OnEnable()
    {
        ShiftTimerManager.OnShiftWon += HandleShiftEnded;
        ShiftTimerManager.OnShiftLost += HandleShiftEnded;
    }

    private void OnDisable()
    {
        ShiftTimerManager.OnShiftWon -= HandleShiftEnded;
        ShiftTimerManager.OnShiftLost -= HandleShiftEnded;
    }

    private void HandleShiftEnded(ShiftTimerManager.DayConfig config)
    {
        SubmitSpawnCounts();
    }

    private void OnDestroy()
    {
        SubmitSpawnCounts();
    }

    private void OnApplicationQuit()
    {
        SubmitSpawnCounts();
    }

    public void RecordSpawn(GameObject prefab)
    {
        counts.TryGetValue(prefab.name, out int count);
        counts[prefab.name] = count + 1;
        sessionTotals.TryGetValue(prefab.name, out int total);
        sessionTotals[prefab.name] = total + 1;
    }

    [ContextMenu("Show Spawn Counts")]
    public void ShowSpawnCounts()
    {
        var summary = new System.Text.StringBuilder("Locker spawn counts");
        foreach (CountField field in countFields)
        {
            if (field == null || field.prefab == null) continue;
            counts.TryGetValue(field.prefab.name, out int count);
            sessionTotals.TryGetValue(field.prefab.name, out int total);
            summary.AppendLine().Append(field.prefab.name).Append(": ").Append(total)
                .Append(" total, ").Append(count).Append(" pending upload");
        }
        Debug.Log(summary.ToString(), this);
    }

    [ContextMenu("Submit Spawn Counts")]
    public void SubmitSpawnCounts()
    {
        if (!Application.isPlaying || counts.Count == 0) return;
        if (sending)
        {
            submissionRequested = true;
            return;
        }

        if (!Uri.TryCreate((googleFormUrl ?? string.Empty).Trim(), UriKind.Absolute, out Uri url) ||
            url.Scheme != Uri.UriSchemeHttps || url.Host != "docs.google.com" ||
            !url.AbsolutePath.StartsWith("/forms/") || !url.AbsolutePath.EndsWith("/formResponse"))
        {
            Debug.LogWarning("[Locker Spawn Counts] Enter a Google Forms formResponse URL.", this);
            return;
        }

        var form = new WWWForm();
        var snapshot = new Dictionary<string, int>();
        var entries = new HashSet<string>();
        foreach (CountField field in countFields)
        {
            string entry = field?.entryId?.Trim();
            if (field == null || field.prefab == null || string.IsNullOrEmpty(entry) ||
                !entry.StartsWith("entry.") || !entries.Add(entry) || snapshot.ContainsKey(field.prefab.name))
            {
                Debug.LogWarning("[Locker Spawn Counts] Map each prefab to a unique entry ID.", this);
                return;
            }

            counts.TryGetValue(field.prefab.name, out int count);
            form.AddField(entry, count);
            snapshot.Add(field.prefab.name, count);
        }

        foreach (string prefabName in counts.Keys)
        {
            if (snapshot.ContainsKey(prefabName)) continue;
            Debug.LogWarning($"[Locker Spawn Counts] No form field mapped for {prefabName}.", this);
            return;
        }

        PostCounts(url.AbsoluteUri, form, snapshot);
    }

    private void PostCounts(string url, WWWForm form, Dictionary<string, int> snapshot)
    {
        var request = UnityWebRequest.Post(url, form);
        request.timeout = 15;
        sending = true;
        try
        {
            // The callback can finish after the locker scene has unloaded.
            request.SendWebRequest().completed += _ => CompleteSubmission(request, snapshot);
        }
        catch (Exception error)
        {
            request.Dispose();
            sending = false;
            Debug.LogWarning($"[Locker Spawn Counts] Could not start submission: {error.Message}");
        }
    }

    private void CompleteSubmission(UnityWebRequest request, Dictionary<string, int> snapshot)
    {
        bool success;
        using (request)
        {
            success = request.result == UnityWebRequest.Result.Success;
            if (success)
            {
                foreach (var pair in snapshot)
                {
                    if (pair.Value == 0) continue;
                    int remaining = counts[pair.Key] - pair.Value;
                    if (remaining == 0) counts.Remove(pair.Key);
                    else counts[pair.Key] = remaining;
                }
                Debug.Log("[Locker Spawn Counts] Submitted. Check the form's Responses tab.");
            }
            else
            {
                Debug.LogWarning($"[Locker Spawn Counts] Submission failed: {request.error}");
            }
        }

        sending = false;
        bool sendRemaining = submissionRequested;
        submissionRequested = false;
        if (success && sendRemaining) SubmitSpawnCounts();
    }
}