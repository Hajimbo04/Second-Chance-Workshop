using UnityEngine; 
using UnityEngine.UI;

public class ToolCursorController : MonoBehaviour 
{ 
    private Image cursorImage;

    void Awake()
    {
        cursorImage = GetComponent<Image>();
    }

    void Update()
    {
        transform.position = Input.mousePosition;
    }

    public void ShowCursor(Sprite toolSprite)
    {
        if (cursorImage == null) 
        {
            cursorImage = GetComponent<Image>();
        }
        if (cursorImage != null && toolSprite != null)
        {
            cursorImage.sprite = toolSprite;
        }
        gameObject.SetActive(true);
        Cursor.visible = false;
    }

    public void HideCursor()
    {
        gameObject.SetActive(false);
        Cursor.visible = true;
    }
}