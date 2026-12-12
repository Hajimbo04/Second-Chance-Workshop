using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;

[System.Serializable]
public class DrawerSlot
{
    public string partID;
    [Tooltip("The small 3D mesh that appears in the drawer.")]
    public GameObject miniaturePrefab;
    [Tooltip("Where inside the drawer this specific part should spawn.")]
    public Transform slotTransform;
    [HideInInspector] public GameObject currentInstance;

    [Header("Feature 27: In-World Item Count UI")]
    [Tooltip("Optional in-world TextMeshPro component for this slot (auto-created if left unassigned).")]
    public TMP_Text countLabelText;
    [Tooltip("Optional custom anchor or transform position for the count label.")]
    public Transform labelAnchor;
}

public class DiegeticInventoryDrawer : MonoBehaviour
{
    [Header("Drawer Settings")]
    public Transform drawerTransform;
    public Transform dropPoint;
    public Vector3 closedLocalPosition = new Vector3(0, -0.5f, 0);
    public Vector3 openLocalPosition = new Vector3(0, 0.1f, 0);
    public float slideSpeed = 4f;
    public float openWaitTime = 1.0f;

    [Header("Physical Inventory (F13)")]
    public List<DrawerSlot> physicalSlots = new List<DrawerSlot>();

    [Header("Feature 27: Real-world UI Settings")]
    [Tooltip("Whether to hide the count label when the slot stock is 0.")]
    public bool hideLabelWhenEmpty = true;
    [Tooltip("Offset relative to slotTransform or labelAnchor where the world-space UI spawns.")]
    public Vector3 labelLocalOffset = new Vector3(0f, 0.08f, -0.05f);
    [Tooltip("Font size for automatically created world-space TMP labels.")]
    public float autoLabelFontSize = 2.5f;
    [Tooltip("Color of the text label when stock is available.")]
    public Color inStockColor = Color.white;
    [Tooltip("Color of the text label when stock is empty (if not hidden).")]
    public Color emptyColor = new Color(0.6f, 0.6f, 0.6f, 0.5f);

    [Header("Workbench View Integration")]
    public WorkshopViewManager viewManager;

    private Coroutine activeCoroutine;
    private bool isOpen = false;
    private bool isAutoCatchRunning = false;
    private bool wasInWorkshopMode = false;

    public bool IsOpen => isOpen;

    void Start()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        // Migrate legacy Alpha7 scene/prefab overrides to Tab
        if (toggleDrawerKey == KeyCode.Alpha7)
        {
            toggleDrawerKey = KeyCode.Tab;
        }

        if (drawerTransform != null)
        {
            drawerTransform.localPosition = closedLocalPosition;
        }

        InitializeSlotLabels();
        SyncPhysicalInventory();
    }

    [Tooltip("Drawer shortcut while in Workbench View (outside Workbench View, TAB opens DiegeticTabUI).")]
    public KeyCode toggleDrawerKey = KeyCode.Tab;

    void Update()
    {
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        bool inWorkshop = viewManager != null && viewManager.IsInWorkshopMode && !viewManager.IsTransitioning;
        if (!inWorkshop)
        {
            if (wasInWorkshopMode && isOpen)
            {
                CloseDrawer();
            }
            wasInWorkshopMode = false;
            return;
        }
        if (!wasInWorkshopMode)
        {
            wasInWorkshopMode = true;
            SyncPhysicalInventory();
            if (isAutoCatchRunning)
            {
                if (activeCoroutine != null) StopCoroutine(activeCoroutine);
                isAutoCatchRunning = false;
                isOpen = true;
                activeCoroutine = StartCoroutine(SlideDrawer(openLocalPosition));
            }
        }

        if (Time.timeScale <= 0f) return;
        if (WorkbenchTutorialDevice.Instance != null && WorkbenchTutorialDevice.Instance.IsOpenOrTransitioning) return;

        if (Input.GetKeyDown(toggleDrawerKey))
        {
            ToggleDrawer();
        }
    }

    public void CloseDrawer()
    {
        if (!isOpen) return;
        isOpen = false;
        isAutoCatchRunning = false;
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(SlideDrawer(closedLocalPosition));
    }

    public void ToggleDrawer()
    {
        isOpen = !isOpen;
        isAutoCatchRunning = false;
        if (isOpen) SyncPhysicalInventory();
        
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(SlideDrawer(isOpen ? openLocalPosition : closedLocalPosition));
    }

    public void OpenDrawer()
    {
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(AutoCatchSequence());
    }

    private IEnumerator AutoCatchSequence()
    {
        isAutoCatchRunning = true;
        isOpen = true;
        SyncPhysicalInventory();
        yield return StartCoroutine(SlideDrawer(openLocalPosition));
        yield return new WaitForSeconds(openWaitTime);
        isOpen = false;
        yield return StartCoroutine(SlideDrawer(closedLocalPosition));
        isAutoCatchRunning = false;
    }

    private IEnumerator SlideDrawer(Vector3 targetPos)
    {
        if (drawerTransform == null) yield break;
        Vector3 startPos = drawerTransform.localPosition;
        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime * slideSpeed;
            drawerTransform.localPosition = Vector3.Lerp(startPos, targetPos, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        drawerTransform.localPosition = targetPos;
    }

    public void ReleaseAndResync(GameObject part)
    {
        foreach (DrawerSlot slot in physicalSlots)
        {
            if (slot.currentInstance == part) slot.currentInstance = null;
        }
        if (part != null) Destroy(part);
        SyncPhysicalInventory();
    }

    private void InitializeSlotLabels()
    {
        foreach (DrawerSlot slot in physicalSlots)
        {
            if (slot == null) continue;

            Transform anchor = slot.labelAnchor != null ? slot.labelAnchor : slot.slotTransform;
            if (anchor == null) continue;

            // If not assigned in inspector, attempt to find an existing TMP_Text child
            if (slot.countLabelText == null)
            {
                slot.countLabelText = anchor.GetComponentInChildren<TMP_Text>(true);
            }

            // If still null, dynamically spawn a clean World-Space TMP_Text object attached to the drawer
            if (slot.countLabelText == null)
            {
                GameObject labelObj = new GameObject($"WorldCount_{slot.partID}");
                labelObj.transform.SetParent(anchor, false);
                labelObj.transform.localPosition = labelLocalOffset;
                // Face slightly tilted upwards so player standing or inspecting table sees it clearly
                labelObj.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);

                TMP_Text tmp = labelObj.AddComponent<TextMeshPro>();
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = autoLabelFontSize;
                tmp.color = inStockColor;
                tmp.text = "";
                tmp.rectTransform.sizeDelta = new Vector2(0.4f, 0.2f);

                slot.countLabelText = tmp;
            }
        }
    }

    public void SyncPhysicalInventory()
    {
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();

        foreach (DrawerSlot slot in physicalSlots)
        {
            if (slot == null) continue;

            int count = 0;
            if (partsBin != null && partsBin.inventoryCounts.TryGetValue(slot.partID, out count))
            {
                // count loaded
            }

            // Feature 27: Update real-world UI label
            if (slot.countLabelText != null)
            {
                if (count > 0)
                {
                    slot.countLabelText.text = $"x{count}";
                    slot.countLabelText.color = inStockColor;
                    slot.countLabelText.gameObject.SetActive(true);
                }
                else
                {
                    if (hideLabelWhenEmpty)
                    {
                        slot.countLabelText.gameObject.SetActive(false);
                    }
                    else
                    {
                        slot.countLabelText.text = "0";
                        slot.countLabelText.color = emptyColor;
                        slot.countLabelText.gameObject.SetActive(true);
                    }
                }
            }

            // Sync miniature 3D model
            if (count > 0)
            {
                if (slot.currentInstance == null && (slot.miniaturePrefab == null || slot.slotTransform == null))
                    Debug.LogWarning($"[Drawer] Slot '{slot.partID}' has stock ({count}) but is missing its Miniature Prefab or Slot Transform!");
                if (slot.currentInstance == null && slot.miniaturePrefab != null && slot.slotTransform != null)
                {
                    slot.currentInstance = Instantiate(slot.miniaturePrefab, slot.slotTransform);
                    slot.currentInstance.transform.localPosition = Vector3.zero;
                    slot.currentInstance.transform.localRotation = Quaternion.identity;
                    
                    PhysicalReplacementPart p = slot.currentInstance.GetComponent<PhysicalReplacementPart>();
                    if (p == null) p = slot.currentInstance.AddComponent<PhysicalReplacementPart>();
                    p.partID = slot.partID;
                    
                    Collider col = slot.currentInstance.GetComponent<Collider>();
                    if (col == null)
                    {
                        BoxCollider box = slot.currentInstance.AddComponent<BoxCollider>();
                        box.size = new Vector3(0.15f, 0.15f, 0.15f);
                    }
                }
            }
            else
            {
                if (slot.currentInstance != null)
                {
                    Destroy(slot.currentInstance);
                    slot.currentInstance = null;
                }
            }
        }
    }
}
