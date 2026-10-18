using UnityEngine;
using UnityEngine.UI;

public class ToolCursorController : MonoBehaviour
{
    private Image cursorImage;

    void Awake()
    {
        // Grab the Image component on this GameObject
        cursorImage = GetComponent<Image>();
        
        // Ensure the fake cursor starts hidden and the real cursor is visible
        HideCursor();
    }

    void Update()
    {
        // For Screen Space - Overlay Canvases, this perfectly snaps the UI 
        // element to the exact pixel coordinates of the hardware mouse.
        transform.position = Input.mousePosition;
    }

    /// <summary>
    /// Swaps the image, activates the UI overlay, and hides the Windows cursor.
    /// </summary>
    public void ShowCursor(Sprite toolSprite)
    {
        if (cursorImage != null && toolSprite != null)
        {
            cursorImage.sprite = toolSprite;
        }
        
        gameObject.SetActive(true);
        Cursor.visible = false;
    }

    /// <summary>
    /// Deactivates the UI overlay and brings the Windows cursor back.
    /// </summary>
    public void HideCursor()
    {
        gameObject.SetActive(false);
        Cursor.visible = true;
    }
}