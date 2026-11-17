using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public class ElectricBoxAssemblyController : MonoBehaviour
{
    [Serializable]
    public class RequiredPart
    {
        public string partId;
        public GameObject installedModel;
        public ElectricBoxSocket socket;
        public ElectricBoxPartPickup pickupPrefab;
        [NonSerialized] public bool installed;
    }
    public List<RequiredPart> requiredParts = new List<RequiredPart>();
    public UnityEvent onPowerRestored = new UnityEvent();
    public bool IsRepaired { get; private set; }
    public bool IsReady { get; private set; }
    public int InstalledCount { get; private set; }

    private void Awake() { InitializeAssembly(); }

    public void InitializeAssembly()
    {
        if (IsReady) return;
        if (requiredParts == null || requiredParts.Count == 0) { Error("Add required parts first."); return; }
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var models = new HashSet<GameObject>();
        var sockets = new HashSet<ElectricBoxSocket>();
        foreach (RequiredPart part in requiredParts)
        {
            if (part == null || string.IsNullOrWhiteSpace(part.partId) || part.installedModel == null ||
                part.socket == null || !ids.Add(part.partId) || !models.Add(part.installedModel) || !sockets.Add(part.socket))
            { Error("Each entry needs a unique Part ID, installed model and socket."); return; }
            if (part.installedModel == gameObject || transform.IsChildOf(part.installedModel.transform) ||
                part.socket.transform.IsChildOf(part.installedModel.transform) ||
                part.installedModel.transform.IsChildOf(part.socket.transform))
            { Error($"{part.partId}: installed models and sockets must be separate siblings, not ancestors of each other or the controller."); return; }
        }
        // Validate everything before hiding any of the real parts.
        foreach (RequiredPart part in requiredParts)
        {
            part.installed = false;
            part.installedModel.SetActive(false);
            part.socket.Bind(this, part.partId);
        }
        InstalledCount = 0;
        IsRepaired = false;
        IsReady = true;
    }
    public bool CanInstall(ElectricBoxSocket socket, string id)
    {
        if (!isActiveAndEnabled || !IsReady || IsRepaired || socket == null || socket.Assembly != this || socket.IsInstalled) return false;
        foreach (RequiredPart part in requiredParts)
            if (part.socket == socket) return !part.installed && string.Equals(part.partId, id, StringComparison.Ordinal);
        return false;
    }
    public bool TryInstall(ElectricBoxSocket socket, string id)
    {
        if (!CanInstall(socket, id)) return false;
        foreach (RequiredPart part in requiredParts)
        {
            if (part.socket != socket) continue;
            part.installed = true;
            part.installedModel.SetActive(true);
            socket.MarkInstalled();
            InstalledCount++;
            Debug.Log($"[Electric Box] Installed {id}: {InstalledCount}/{requiredParts.Count}.", this);
            if (InstalledCount == requiredParts.Count)
            {
                IsRepaired = true;
                Debug.Log("[Electric Box] All parts installed. Power restored!", this);
                onPowerRestored?.Invoke();
            }
            return true;
        }
        return false;
    }
    private void Error(string message) { Debug.LogError($"[Electric Box] {message}", this); }
}