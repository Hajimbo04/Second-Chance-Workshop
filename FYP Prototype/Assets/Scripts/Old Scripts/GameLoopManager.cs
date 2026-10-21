using UnityEngine;

public class GameLoopManager : MonoBehaviour
{
    // The Singleton bridge
    public static GameLoopManager Instance;

    [Header("UI")]
    public GameObject interactionCrosshair;

    [Header("State 1: Warehouse (Li Xuan)")]
    public GameObject playerCamera;
    public PlayerMovement playerMovement;
    public MouseLook mouseLook;
    public FirstPersonInteractor interactor;

    [Header("State 2: Workbench (Yong Seng)")]
    public GameObject workbenchCamera;
    public PrecisionWorkbenchManager workbenchManager;

    private void Awake()
    {
        // Set up the global bridge
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    void Start()
    {
        // FIXED: Call the exit method so the game safely boots up in the warehouse state
        ExitWorkbenchState();
    }

    public void EnterWorkbenchState()
    {
        Debug.Log("[GameLoop] ENTER WORKBENCH STATE CALLED");

        playerCamera.SetActive(false);
        playerMovement.enabled = false;
        mouseLook.enabled = false;
        interactor.enabled = false;

        if (interactionCrosshair != null)
        {
            Debug.Log($"[GameLoop] Disabling crosshair: {interactionCrosshair.name}");
            interactionCrosshair.SetActive(false);
        }
        else
        {
            Debug.LogError("[GameLoop] Interaction Crosshair is NULL!");
        }

        Cursor.lockState = CursorLockMode.None;

        workbenchCamera.SetActive(true);
        workbenchManager.enabled = true;
    }
    public void ExitWorkbenchState()
    {
        workbenchCamera.SetActive(false);
        workbenchManager.enabled = false;

        playerCamera.SetActive(true);
        playerMovement.enabled = true;
        mouseLook.enabled = true;
        interactor.enabled = true;

        if (interactionCrosshair != null)
        {
            interactionCrosshair.SetActive(true);
        }


        // Lock the mouse back to the center crosshair
        Cursor.lockState = CursorLockMode.Locked;
    }
}