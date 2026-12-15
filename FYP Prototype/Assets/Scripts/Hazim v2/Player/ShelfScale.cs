using UnityEngine;

public class ShelfScale : MonoBehaviour
{
    [Tooltip("Multiplier applied to the item's scale while sitting on a shelf (e.g. 0.6 = 60% size).")]
    public float shelfScaleMultiplier = 0.7f;

    private Vector3 originalScale;
    private bool hasOriginal;
    private bool isApplied;

    public void ApplyShelfScale()
    {
        if (isApplied) return;
        originalScale = transform.localScale;
        hasOriginal = true;
        transform.localScale = originalScale * shelfScaleMultiplier;
        isApplied = true;
    }

    public void RestoreScale()
    {
        if (!isApplied || !hasOriginal) return;
        transform.localScale = originalScale;
        isApplied = false;
    }

    public float CurrentRatio => isApplied ? shelfScaleMultiplier : 1f;
}

