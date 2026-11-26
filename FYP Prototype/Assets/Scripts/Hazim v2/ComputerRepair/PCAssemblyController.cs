using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>PC assembly with automatic case opening and closing.</summary>
public class PCAssemblyController : ElectricBoxAssemblyController
{
    [Header("Optional Repair Power Requirement")]
    public ElectricBoxAssemblyController requiredPowerAssembly;

    public override string GetInstallBlockReason(ElectricBoxSocket socket, string id, int carriedCount)
    {
        if (requiredPowerAssembly != null && !requiredPowerAssembly.IsRepaired)
            return "Repair the electric box to unlock the locker and PC repair first.";
        if (string.Equals(id, "RAM", System.StringComparison.Ordinal) && carriedCount < 2)
            return "You need two RAM sticks before installing RAM.";
        return base.GetInstallBlockReason(socket, id, carriedCount);
    }

    [Header("PC Case Cover")]
    [Tooltip("Assign the cover mesh, or a hinge parent for a swinging panel. Keep outside InstalledParts and Sockets.")]
    public Transform caseCover;
    [Tooltip("Hide the cover during repair instead of rotating it. Useful for removable PC side panels.")]
    public bool hideCoverDuringRepair = true;
    [Tooltip("Local rotation offset from its initial CLOSED pose. Used when Hide Cover During Repair is disabled.")]
    public Vector3 openRotationOffset = new Vector3(0f, 110f, 0f);
    [Min(0f)] public float closeDuration = 0.5f;
    public UnityEvent onComputerRepaired = new UnityEvent();
    public bool IsCaseClosed { get; private set; }
    private Quaternion closedRotation;
    private Coroutine closing;

    protected override void Awake()
    {
        assemblyLabel = "PC Repair";
        completionMessage = "All required components installed. Computer repaired!";
        if (caseCover != null) closedRotation = caseCover.localRotation;
        onPowerRestored.AddListener(NotifyComputerRepaired);
        base.Awake();
        if (IsReady) OpenCaseForRepair();
    }
    protected override void PrepareInstalledModel(GameObject model)
    {
        // Installed models stay in their authored socket poses. Loose pickup prefabs
        // remain separate objects and retain their normal gravity settings.
        foreach (var body in model.GetComponentsInChildren<Rigidbody>(true))
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.useGravity = false;
            body.isKinematic = true;
        }
    }

    protected override void OnPartRemoved()
    {
        if (closing != null) { StopCoroutine(closing); closing = null; }
        OpenCaseForRepair();
    }
    private void OpenCaseForRepair()
    {
        IsCaseClosed = false;
        if (caseCover == null) return;
        if (caseCover == transform || transform.IsChildOf(caseCover))
        {
            Debug.LogError("[PC Repair] Case Cover must be the panel or its hinge, not the PC/controller root.", this);
            caseCover = null;
            return;
        }
        if (hideCoverDuringRepair) caseCover.gameObject.SetActive(false);
        else
        {
            caseCover.gameObject.SetActive(true);
            caseCover.localRotation = closedRotation * Quaternion.Euler(openRotationOffset);
        }
    }
    private void NotifyComputerRepaired()
    {
        if (caseCover == null || hideCoverDuringRepair || closeDuration <= 0f)
        { FinishClosing(); return; }
        closing = StartCoroutine(CloseCase());
    }
    private IEnumerator CloseCase()
    {
        Quaternion start = caseCover.localRotation;
        float duration = Mathf.Max(0.01f, closeDuration);
        float elapsed = 0f;
        while (elapsed < duration && caseCover != null)
        {
            elapsed += Time.deltaTime;
            caseCover.localRotation = Quaternion.Slerp(start, closedRotation,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration)));
            yield return null;
        }
        closing = null;
        FinishClosing();
    }
    private void FinishClosing()
    {
        if (caseCover != null)
        {
            caseCover.localRotation = closedRotation;
            caseCover.gameObject.SetActive(true);
        }
        IsCaseClosed = true;
        onComputerRepaired?.Invoke();
    }
    private void OnDisable()
    {
        if (closing == null) return;
        StopCoroutine(closing);
        closing = null;
        // Do not leave a repaired machine with a half-open case if the component is disabled.
        FinishClosing();
    }
}