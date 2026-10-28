using UnityEngine;
using TMPro;

public class PhysicalReplacementPart : MonoBehaviour 
{ 
    [Tooltip("The ID linking this physical object to the PartsBin UI count.")]
    public string partID;

    [Tooltip("Euler rotation offset applied while this part is held by the tweezers, to correct for the model's pivot/axis orientation.")]
    public Vector3 heldRotationOffset = Vector3.zero;

    [Header("Feature 16: Multi-Buy Stack Quantity")]
    [Tooltip("How many units of this part are represented by this physical stack object (1 to 5).")]
    public int stackQuantity = 1;

    [Tooltip("World-space quantity badge text attached to this part.")]
    public TMP_Text stackBadgeText;

    void Start()
    {
        UpdateStackBadge();
    }

    public void SetStackQuantity(int qty)
    {
        stackQuantity = Mathf.Clamp(qty, 1, 5);
        UpdateStackBadge();
    }

    public void UpdateStackBadge()
    {
        if (stackQuantity <= 1)
        {
            if (stackBadgeText != null) stackBadgeText.gameObject.SetActive(false);
            return;
        }

        if (stackBadgeText == null)
        {
            GameObject badgeObj = new GameObject("StackBadge_TMP");
            badgeObj.transform.SetParent(this.transform, false);
            badgeObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            badgeObj.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);

            TextMeshPro tmp = badgeObj.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontSize = 2.5f;
            tmp.color = new Color(1f, 0.9f, 0.2f, 1f); // Vibrant gold/yellow badge
            tmp.outlineColor = Color.black;
            tmp.outlineWidth = 0.2f;
            tmp.rectTransform.sizeDelta = new Vector2(0.4f, 0.2f);
            stackBadgeText = tmp;
        }

        if (stackBadgeText != null)
        {
            stackBadgeText.text = $"x{stackQuantity}";
            stackBadgeText.gameObject.SetActive(true);
        }
    }
}
