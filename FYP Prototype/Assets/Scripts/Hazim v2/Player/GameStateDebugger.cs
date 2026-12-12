// using UnityEngine;

// public class GameStateDebugger : MonoBehaviour
// {
//     private WorkshopViewManager viewManager;
//     private ItemPickupController pickupController;
//     private ToolManager toolManager;
//     private DisassemblyController disassemblyController;

//     void Start()
//     {
//         viewManager = FindFirstObjectByType<WorkshopViewManager>();
//         pickupController = FindFirstObjectByType<ItemPickupController>();
//         toolManager = FindFirstObjectByType<ToolManager>();
//         disassemblyController = FindFirstObjectByType<DisassemblyController>();
//     }

//     void OnGUI()
//     {
//         GUIStyle headerStyle = new GUIStyle();
//         headerStyle.fontSize = 22;
//         headerStyle.fontStyle = FontStyle.Bold;
//         headerStyle.normal.textColor = Color.yellow;
//         GUIStyle normalStyle = new GUIStyle();
//         normalStyle.fontSize = 18;
//         normalStyle.fontStyle = FontStyle.Bold;
//         normalStyle.normal.textColor = Color.white;
//         int xPos = 20;
//         int yPos = 20;
//         int lineHeight = 30;
//         GUI.Label(new Rect(xPos, yPos, 400, 30), "--- GAME STATE ---", headerStyle);
//         yPos += lineHeight;
//         if (viewManager != null)
//         {
//             GUI.Label(new Rect(xPos, yPos, 400, 30), $"Workshop Mode: {viewManager.IsInWorkshopMode}", normalStyle);
//             yPos += lineHeight;
//         }
//         if (pickupController != null)
//         {
//             GUI.Label(new Rect(xPos, yPos, 400, 30), $"Item Picked Up: {pickupController.isPickedUp}", normalStyle);
//             yPos += lineHeight;
//         }
//         if (toolManager != null)
//         {
//             string toolName = toolManager.activeToolID == 1 ? "Cleaning Sponge [1]" : "None";
//             GUI.Label(new Rect(xPos, yPos, 400, 30), $"Active Tool: {toolName}", normalStyle);
//             yPos += lineHeight;
//         }
//         if (disassemblyController != null)
//         {
//             GUI.Label(new Rect(xPos, yPos, 400, 30), $"Bolts Remaining: {disassemblyController.remainingParts}", normalStyle);
//             yPos += lineHeight;
//         }
//     }
// }