using UnityEngine;
using System.Collections;
using System.Collections.Generic;

[System.Serializable]
public class DrawerSlot
{
    public string partID;
    [Tooltip("The small 3D mesh that appears in the drawer.")]
    public GameObject miniaturePrefab;
    [Tooltip("Where inside the drawer this specific part should spawn.")]
    public Transform slotTransform;
    [HideInInspector] public GameObject currentInstance;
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

    private Coroutine activeCoroutine;
    private bool isOpen = false;

    void Start()
    {
        if (drawerTransform != null)
        {
            drawerTransform.localPosition = closedLocalPosition;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha5))
        {
            ToggleDrawer();
        }
    }

    public void ToggleDrawer()
    {
        isOpen = !isOpen;
        if (isOpen) SyncPhysicalInventory(); // F13: Spawn parts when opened!
        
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
        isOpen = true;
        SyncPhysicalInventory(); // F13: Spawn parts when catching a new one
        yield return StartCoroutine(SlideDrawer(openLocalPosition));
        yield return new WaitForSeconds(openWaitTime);
        isOpen = false;
        yield return StartCoroutine(SlideDrawer(closedLocalPosition));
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

    // A21: Destroys a part taken from the drawer and clears its slot reference immediately,
    // so the re-sync respawns it right away (Destroy() alone leaves a stale reference this frame).
    public void ReleaseAndResync(GameObject part)
    {
        foreach (DrawerSlot slot in physicalSlots)
        {
            if (slot.currentInstance == part) slot.currentInstance = null;
        }
        if (part != null) Destroy(part);
        SyncPhysicalInventory();
    }

    public void SyncPhysicalInventory()
    {
        PartsBinUIController partsBin = FindFirstObjectByType<PartsBinUIController>();
        if (partsBin == null) return;

        foreach (DrawerSlot slot in physicalSlots)
        {
            int count = 0;
            if (partsBin.inventoryCounts.TryGetValue(slot.partID, out count) && count > 0)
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
                    
                    // Add collider so 3D tweezers can click it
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