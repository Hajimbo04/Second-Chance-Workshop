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
        [Tooltip("Accepted pickup type. Multiple slots may share this ID (for example two PC_RAM slots). Each slot must have its own socket and installed model.")]
        public string partId;
        public GameObject installedModel;
        public ElectricBoxSocket socket;
        public ElectricBoxPartPickup pickupPrefab;
        [NonSerialized] public bool installed;
    }
    public List<RequiredPart> requiredParts = new List<RequiredPart>();
    public UnityEvent onPowerRestored = new UnityEvent();
    public event Action<ElectricBoxAssemblyController> OnAssemblyChanged;
    public string assemblyLabel = "Electric Box";
    public string completionMessage = "All parts installed. Power restored!";
    public bool IsRepaired { get; private set; }
    public bool IsReady { get; private set; }
    public int InstalledCount { get; private set; }

    protected virtual void Awake() { InitializeAssembly(); }

    public void InitializeAssembly()
    {
        if (IsReady) return;
        if (requiredParts == null || requiredParts.Count == 0) { Error("Add required parts first."); return; }
        var models = new HashSet<GameObject>();
        var sockets = new HashSet<ElectricBoxSocket>();
        foreach (RequiredPart part in requiredParts)
        {
            if (part == null || string.IsNullOrWhiteSpace(part.partId) || part.installedModel == null ||
                part.socket == null || !models.Add(part.installedModel) || !sockets.Add(part.socket))
            { Error("Each entry needs a Part ID and its own unique installed model and socket. Part IDs may repeat."); return; }
            if (part.installedModel == gameObject || transform.IsChildOf(part.installedModel.transform) ||
                part.socket.transform.IsChildOf(part.installedModel.transform) ||
                part.installedModel.transform.IsChildOf(part.socket.transform))
            { Error($"{part.partId}: installed models and sockets must be separate siblings, not ancestors of each other or the controller."); return; }
        }
        // Validate everything before hiding any of the real parts.
        foreach (RequiredPart part in requiredParts)
        {
            InstalledAssemblyPart link = part.installedModel.GetComponent<InstalledAssemblyPart>();
            if (link == null) link = part.installedModel.AddComponent<InstalledAssemblyPart>();
            link.Configure(this, part.socket, part.partId);
            PrepareInstalledModel(part.installedModel);
            part.installed = false;
            part.installedModel.SetActive(false);
            part.socket.Bind(this, part.partId);
        }
        InstalledCount = 0;
        IsRepaired = false;
        IsReady = true;
        OnAssemblyChanged?.Invoke(this);
    }
    public bool CanInstall(ElectricBoxSocket socket, string id)
    {
        if (!isActiveAndEnabled || !IsReady || IsRepaired || socket == null || socket.Assembly != this || socket.IsInstalled) return false;
        foreach (RequiredPart part in requiredParts)
            if (part.socket == socket) return !part.installed && string.Equals(part.partId, id, StringComparison.Ordinal);
        return false;
    }
    public bool TryInstall(ElectricBoxSocket socket, string id, int carriedCount = 1)
    {
        string blocked = GetInstallBlockReason(socket, id, carriedCount);
        if (blocked != null) { Debug.Log($"[{assemblyLabel}] {blocked}", this); return false; }
        foreach (RequiredPart part in requiredParts)
        {
            if (part.socket != socket) continue;
            part.installed = true;
            PrepareInstalledModel(part.installedModel);
            part.installedModel.SetActive(true);
            socket.MarkInstalled();
            InstalledCount++;
            Debug.Log($"[{assemblyLabel}] Installed {id}: {InstalledCount}/{requiredParts.Count}.", this);
            if (InstalledCount == requiredParts.Count)
            {
                IsRepaired = true;
                Debug.Log($"[{assemblyLabel}] {completionMessage}", this);
                onPowerRestored?.Invoke();
            }
            OnAssemblyChanged?.Invoke(this);
            return true;
        }
        return false;
    }
    public int CountInstalled(string id)
    {
        int count = 0;
        foreach (RequiredPart part in requiredParts)
            if (part.installed && string.Equals(part.partId, id, StringComparison.Ordinal)) count++;
        return count;
    }
    public virtual string GetInstallBlockReason(ElectricBoxSocket socket, string id, int carriedCount)
    {
        return CanInstall(socket, id) ? null : $"Socket needs {socket.PartId}, holding {id}. Check its assembly references and Part ID.";
    }
    protected virtual void PrepareInstalledModel(GameObject model) { }
    protected virtual void OnPartRemoved() { }

    public bool TryRemoveInstalledPart(ElectricBoxSocket socket, out ElectricBoxPartPickup pickup)
    {
        pickup = null;
        if (!isActiveAndEnabled || !IsReady || socket == null || socket.Assembly != this) return false;
        foreach (RequiredPart part in requiredParts)
        {
            if (part.socket != socket || !part.installed) continue;
            if (part.pickupPrefab == null)
            {
                Debug.LogWarning($"[{assemblyLabel}] Cannot remove {part.partId}: assign its Pickup Prefab in Required Parts first.", this);
                return false;
            }
            // Create a separate collectible; never move or detach the installed model.
            pickup = Instantiate(part.pickupPrefab, part.installedModel.transform.position, part.installedModel.transform.rotation);
            pickup.partId = part.partId;
            pickup.gameObject.SetActive(true);
            part.installedModel.SetActive(false);
            part.installed = false;
            InstalledCount = Mathf.Max(0, InstalledCount - 1);
            IsRepaired = false;
            socket.Bind(this, part.partId);
            OnPartRemoved();
            OnAssemblyChanged?.Invoke(this);
            Debug.Log($"[{assemblyLabel}] Removed {part.partId}; slot reopened ({InstalledCount}/{requiredParts.Count}).", this);
            return true;
        }
        return false;
    }
    private void Error(string message) { Debug.LogError($"[{assemblyLabel}] {message}", this); }
}