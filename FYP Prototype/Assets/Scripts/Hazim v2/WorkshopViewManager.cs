using UnityEngine;

public class WorkshopViewManager : MonoBehaviour
{
    [Header("Component References")]
    public FirstPersonController fpc;
    public Camera playerCamera;
    public Camera workbenchCamera;
    public GameObject interactPromptUI;

    [Header("Phase 2 State Check")]
    public bool isItemOnTable = true; 
    public bool IsInWorkshopMode { get; private set; }
    private bool isLookingAtWorkbench = false;

    void Start()
    {
        IsInWorkshopMode = false;
        workbenchCamera.gameObject.SetActive(false);
        interactPromptUI.SetActive(false);
    }

    public void SetLookingAtWorkbench(bool isLooking)
    {
        if (isLookingAtWorkbench != isLooking)
        {
            isLookingAtWorkbench = isLooking;
            if (!IsInWorkshopMode)
            {
                interactPromptUI.SetActive(isLookingAtWorkbench);
            }
        }
    }

    void Update()
    {
        if (isLookingAtWorkbench && !IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            EnterWorkshopMode();
        }
        else if (IsInWorkshopMode && Input.GetKeyDown(KeyCode.E))
        {
            if (isItemOnTable)
            {
                ExitWorkshopMode();
            }
            else
            {
                Debug.Log("Cannot exit: Put the item back on the table first");
            }
        }
    }

    private void EnterWorkshopMode()
    {
        IsInWorkshopMode = true;
        interactPromptUI.SetActive(false);
        fpc.canMove = false;
        fpc.LockCursor(false);
        playerCamera.gameObject.SetActive(false);
        workbenchCamera.gameObject.SetActive(true);
        Debug.Log("Entered Workshop Mode. FPC Locked. Cursor Freed.");
    }

    private void ExitWorkshopMode()
    {
        IsInWorkshopMode = false;
        fpc.canMove = true;
        fpc.LockCursor(true);
        workbenchCamera.gameObject.SetActive(false);
        playerCamera.gameObject.SetActive(true);
        interactPromptUI.SetActive(isLookingAtWorkbench);
        Debug.Log("Exited Workshop Mode. FPC Restored.");
    }
}