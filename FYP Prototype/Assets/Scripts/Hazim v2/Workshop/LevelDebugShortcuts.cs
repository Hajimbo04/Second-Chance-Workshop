using UnityEngine;

/// <summary>Temporary workshop level controls for the Editor and Development Builds.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(SaveManager))]
public class LevelDebugShortcuts : MonoBehaviour
{
    public bool enableShortcuts = true;
    public KeyCode increaseLevelKey = KeyCode.PageUp;
    public KeyCode decreaseLevelKey = KeyCode.PageDown;
    [Tooltip("Uses the existing SaveManager, not a separate debug level.")]
    public SaveManager saveManager;

    private void Awake()
    {
        if (saveManager == null) saveManager = GetComponent<SaveManager>();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void Update()
    {
        if (!enableShortcuts) return;
        if (Input.GetKeyDown(increaseLevelKey)) IncreaseLevel();
        else if (Input.GetKeyDown(decreaseLevelKey)) DecreaseLevel();
    }
#endif

    [ContextMenu("Debug/Increase Workshop Level")]
    public void IncreaseLevel() { ChangeLevel(1); }

    [ContextMenu("Debug/Decrease Workshop Level")]
    public void DecreaseLevel() { ChangeLevel(-1); }

    private void ChangeLevel(int change)
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!Application.isPlaying || !enableShortcuts) return;
        if (saveManager == null) saveManager = GetComponent<SaveManager>();
        if (saveManager == null || saveManager.currentData == null) return;
        int previous = saveManager.currentData.playerLevel;
        saveManager.currentData.playerLevel = (int)System.Math.Max(1L,
            System.Math.Min(int.MaxValue, (long)previous + change));
        saveManager.currentData.currentXP = 0;
        // Reuses existing tool-unlock and HUD updates without awarding XP.
        saveManager.AddXP(0);
        Debug.Log($"[LevelDebugShortcuts] Workshop Level: {previous} -> {saveManager.currentData.playerLevel}. XP reset to 0. Normal saving can persist this test level.", this);
#endif
    }
}