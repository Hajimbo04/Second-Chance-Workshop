using UnityEngine;
using UnityEngine.InputSystem;
using System; // Required for Array sorting
using System.Collections; // Required for Coroutines

public class MinigameManager : MonoBehaviour
{
    public static MinigameManager Instance { get; private set; }

    // Public getter so the PrecisionWorkbenchManager knows when to block interactions
    public bool IsInMinigame => isInMinigame;

    [Header("Cinematic Transition Settings")]
    [Tooltip("The camera Field of View when zoomed into the minigame.")]
    public float zoomedFOV = 35f;
    [Tooltip("How fast the camera zooms and the console rotates.")]
    public float transitionSpeed = 5f;
    [Tooltip("The rotation the console should snap to so it lies 'flat'. Adjust based on your model's orientation.")]
    public Vector3 flatConsoleRotation = new Vector3(0, 0, 0);

    private bool isInMinigame = false;
    private RepairMinigameTrigger activeTrigger;

    private float defaultFOV;
    private Transform activeConsole;
    private Quaternion preMinigameRotation;
    private Coroutine transitionCoroutine;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (Camera.main != null)
        {
            defaultFOV = Camera.main.fieldOfView;
        }
    }

    private void Update()
    {
        // If we are locked in a minigame, take over mouse controls
        if (isInMinigame)
        {
            // 1. Listen for the Right-Click or Esc/Tab to back out!
            if ((Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
                (Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)))
            {
                ExitMinigame();
                return;
            }

            // 2. Listen for Left-Clicks on puzzle elements
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                HandleMinigameClick();
            }
        }
    }

    /// <summary>
    /// Acts as a dedicated raycaster while the Workbench is frozen. 
    /// Bridges Li Xuan's new systems with Hazim's legacy OnMouseDown scripts.
    /// Uses a Priority Tier system to pierce through fat hitboxes!
    /// </summary>
    private void HandleMinigameClick()
    {
        if (Camera.main == null) return;

        Ray ray = Camera.main.ScreenPointToRay(Mouse.current.position.ReadValue());

        // Use RaycastAll to pierce through any "fat" transparent hitboxes left over from the console
        RaycastHit[] hits = Physics.RaycastAll(ray);

        // Sort hits by distance so if multiple Priority 1 items overlap, we hit the closest one.
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        Component priority1Target = null; // Screws, Sockets, Covers, Harvestables
        Component priority2Target = null; // Reassembly triggers
        Component priority3Target = null; // Status info / Logging

        foreach (RaycastHit hit in hits)
        {
            MonoBehaviour[] scripts = hit.collider.GetComponentsInParent<MonoBehaviour>();
            foreach (MonoBehaviour script in scripts)
            {
                // We use GetType().Name so it dynamically catches Hazim's scripts 
                // even if we don't have direct references to them all in this file.
                string scriptName = script.GetType().Name;

                // --- PRIORITY 1: Specific Sub-Components ---
                // FIX: Removed ClockBodyAssembly from here so it stops stealing clicks from the screws!
                if (scriptName == "ScrewComponent" ||
                    scriptName == "DeconstructionScrew" ||
                    scriptName == "DeviceBScrew" ||
                    scriptName == "DeviceBCover" ||
                    scriptName == "RecipientSocket" ||
                    scriptName == "HarvestablePart")
                {
                    if (priority1Target == null) priority1Target = script;
                }
                // --- PRIORITY 2: Whole Body Actions (Assembly) ---
                else if (scriptName == "ClockBodyAssembly")
                {
                    if (priority2Target == null) priority2Target = script;
                }
                // --- PRIORITY 3: Whole Body Info Logs (Inspection) ---
                else if (scriptName == "InspectableDevice")
                {
                    if (priority3Target == null) priority3Target = script;
                }
            }
        }

        // Execute the highest available priority target we found under the mouse
        if (priority1Target != null)
        {
            if (priority1Target is ScrewComponent sc) sc.InteractScrew();
            else priority1Target.gameObject.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
        }
        else if (priority2Target != null)
        {
            priority2Target.gameObject.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
        }
        else if (priority3Target != null)
        {
            priority3Target.gameObject.SendMessage("OnMouseDown", SendMessageOptions.DontRequireReceiver);
        }
    }

    public void StartMinigame(RepairMinigameTrigger trigger)
    {
        if (isInMinigame) return;

        activeTrigger = trigger;
        isInMinigame = true;

        // Turn on the 3D puzzle elements packed inside the spawned prefab
        if (activeTrigger.minigame3DGroup != null)
        {
            activeTrigger.minigame3DGroup.SetActive(true);
            Debug.Log($"[Minigame State] Activated 3D Puzzle on spawned prefab: {activeTrigger.minigameType}");
        }

        // Grab the main console chassis to animate it flat
        InspectableItem mainItem = trigger.GetComponentInParent<InspectableItem>();
        if (mainItem != null)
        {
            activeConsole = mainItem.transform;
            preMinigameRotation = activeConsole.rotation;
        }

        // Safety catch for FOV
        if (Camera.main != null && defaultFOV == 0) defaultFOV = Camera.main.fieldOfView;

        // Trigger Zoom IN
        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(AnimateTransition(true));
    }

    public void ExitMinigame()
    {
        if (!isInMinigame) return;

        // Hide the 3D puzzle elements on the prefab
        if (activeTrigger != null && activeTrigger.minigame3DGroup != null)
        {
            activeTrigger.minigame3DGroup.SetActive(false);
        }

        isInMinigame = false;
        activeTrigger = null;
        Debug.Log("[Minigame State] Exited 3D Puzzle. Returning control to Workbench.");

        // Trigger Zoom OUT
        if (transitionCoroutine != null) StopCoroutine(transitionCoroutine);
        transitionCoroutine = StartCoroutine(AnimateTransition(false));
    }

    private IEnumerator AnimateTransition(bool entering)
    {
        float targetFOV = entering ? zoomedFOV : defaultFOV;
        Quaternion targetRot = entering ? Quaternion.Euler(flatConsoleRotation) : preMinigameRotation;

        float startFOV = Camera.main != null ? Camera.main.fieldOfView : defaultFOV;
        Quaternion startRot = activeConsole != null ? activeConsole.rotation : Quaternion.identity;

        float time = 0;

        while (time < 1f)
        {
            time += Time.deltaTime * transitionSpeed;
            float curve = Mathf.SmoothStep(0f, 1f, time);

            if (Camera.main != null)
            {
                Camera.main.fieldOfView = Mathf.Lerp(startFOV, targetFOV, curve);
            }

            if (activeConsole != null)
            {
                activeConsole.rotation = Quaternion.Lerp(startRot, targetRot, curve);
            }

            yield return null;
        }
    }
}