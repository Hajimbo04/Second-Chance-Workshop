using System;
using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// Manages pre-placed toggleable low-poly workshop decor props unlocked by spending Eco-Points.
/// Persists unlocked and enabled decor IDs in SaveManager.
/// </summary>
public class WorkshopCustomizationManager : MonoBehaviour
{
    [System.Serializable]
    public struct WorkshopDecorItem
    {
        public string decorId;
        public string displayName;
        [Min(0)] public int ecoPointCost;
        [Tooltip("Pre-placed low-poly 3D GameObject in your workshop scene (starts hidden until unlocked).")]
        public GameObject propObject;
        [Tooltip("Optional preview image displayed on the Computer OS Workshop Decor app.")]
        public Sprite previewIcon;
    }

    [Header("References")]
    public SaveManager saveManager;

    [Header("Workshop Decor Catalog")]
    public List<WorkshopDecorItem> decorCatalog = new List<WorkshopDecorItem>();

    [Header("Pop-In Animation")]
    public float popInDuration = 0.35f;

    public static event Action OnCustomizationChanged;

    private Vector3[] originalScales;

    private void Awake()
    {
        CacheInitialScales();
    }

    private void Start()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        CacheInitialScales();
        ApplySavedDecorStates();
    }

    private void CacheInitialScales()
    {
        int count = decorCatalog != null ? decorCatalog.Count : 0;
        if (originalScales != null && originalScales.Length == count) return;

        originalScales = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            originalScales[i] = decorCatalog[i].propObject != null
                ? decorCatalog[i].propObject.transform.localScale
                : Vector3.one;
        }
    }

    public int GetAvailableEcoPoints()
    {
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        return (saveManager != null && saveManager.currentData != null) ? saveManager.currentData.totalEcoPoints : 0;
    }

    public bool IsUnlocked(string decorId)
    {
        if (string.IsNullOrEmpty(decorId)) return false;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null || saveManager.currentData.unlockedDecorIds == null)
            return false;

        return saveManager.currentData.unlockedDecorIds.Contains(decorId);
    }

    public bool IsEnabled(string decorId)
    {
        if (string.IsNullOrEmpty(decorId)) return false;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null || saveManager.currentData.enabledDecorIds == null)
            return false;

        return saveManager.currentData.enabledDecorIds.Contains(decorId);
    }

    public bool TryUnlockDecor(string decorId)
    {
        if (string.IsNullOrEmpty(decorId) || IsUnlocked(decorId)) return false;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null) return false;

        int index = decorCatalog.FindIndex(d => d.decorId == decorId);
        if (index < 0) return false;

        WorkshopDecorItem item = decorCatalog[index];
        if (!saveManager.TrySpendEcoPoints(item.ecoPointCost))
        {
            Debug.LogWarning($"[Workshop Customization] Not enough Eco-Points for '{item.displayName}' (Need {item.ecoPointCost} EP).");
            return false;
        }

        if (saveManager.currentData.unlockedDecorIds == null)
            saveManager.currentData.unlockedDecorIds = new List<string>();
        if (saveManager.currentData.enabledDecorIds == null)
            saveManager.currentData.enabledDecorIds = new List<string>();

        if (!saveManager.currentData.unlockedDecorIds.Contains(decorId))
            saveManager.currentData.unlockedDecorIds.Add(decorId);
        if (!saveManager.currentData.enabledDecorIds.Contains(decorId))
            saveManager.currentData.enabledDecorIds.Add(decorId);

        saveManager.SaveGame();
        SetPropVisible(index, true, animate: true);
        OnCustomizationChanged?.Invoke();

        Debug.Log($"[Workshop Customization] Unlocked '{item.displayName}' for {item.ecoPointCost} EP!");
        return true;
    }

    public bool ToggleDecor(string decorId)
    {
        if (!IsUnlocked(decorId)) return false;
        if (saveManager == null) saveManager = FindFirstObjectByType<SaveManager>();
        if (saveManager == null || saveManager.currentData == null) return false;

        int index = decorCatalog.FindIndex(d => d.decorId == decorId);
        if (index < 0) return false;

        if (saveManager.currentData.enabledDecorIds == null)
            saveManager.currentData.enabledDecorIds = new List<string>();

        bool currentlyEnabled = saveManager.currentData.enabledDecorIds.Contains(decorId);
        bool nextState = !currentlyEnabled;

        if (nextState)
        {
            saveManager.currentData.enabledDecorIds.Add(decorId);
        }
        else
        {
            saveManager.currentData.enabledDecorIds.Remove(decorId);
        }

        saveManager.SaveGame();
        SetPropVisible(index, nextState, animate: nextState);
        OnCustomizationChanged?.Invoke();
        return true;
    }

    public void ApplySavedDecorStates()
    {
        CacheInitialScales();
        if (decorCatalog == null) return;

        for (int i = 0; i < decorCatalog.Count; i++)
        {
            bool visible = IsUnlocked(decorCatalog[i].decorId) && IsEnabled(decorCatalog[i].decorId);
            SetPropVisible(i, visible, animate: false);
        }
    }

    private void SetPropVisible(int index, bool visible, bool animate)
    {
        if (decorCatalog == null || index < 0 || index >= decorCatalog.Count) return;
        GameObject prop = decorCatalog[index].propObject;
        if (prop == null) return;

        prop.SetActive(visible);
        if (visible)
        {
            Transform t = prop.transform;
            t.DOKill();
            Vector3 targetScale = (originalScales != null && index < originalScales.Length) ? originalScales[index] : Vector3.one;
            if (animate && popInDuration > 0f)
            {
                t.localScale = Vector3.zero;
                t.DOScale(targetScale, popInDuration)
                    .SetEase(Ease.OutBack)
                    .SetUpdate(true);
            }
            else
            {
                t.localScale = targetScale;
            }
        }
    }
}
