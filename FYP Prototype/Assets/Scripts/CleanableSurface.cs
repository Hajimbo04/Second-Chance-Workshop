using UnityEngine;
using System;
public enum SurfaceMaterial
{
    Metal = 0,
    Wood = 1,
    Glass = 2
}

public class CleanableSurface : MonoBehaviour
{
    [Header("Acoustic Material Definition")]
    [Tooltip("The physical material type of this surface, sent to FMOD as Material_ID.")]
    public SurfaceMaterial surfaceMaterial = SurfaceMaterial.Metal;

    public int MaterialID => (int)surfaceMaterial;

    [Header("Dirt Settings")]

    [Tooltip("How much dirt/rust this object starts with. Higher values make it harder to clean.")]
    [Min(1f)]
    public float maxDirtAmount = 100f;

    [Tooltip("Current amount of dirt remaining. This is set automatically when the object spawns.")]
    [SerializeField]
    private float currentDirtAmount;

    [Header("Debug")]

    [Tooltip("Print cleaning progress in the Console.")]
    public bool showDebugLogs = true;

    // Other systems can subscribe to these later.
    public event Action<float> OnDirtChanged;
    public event Action OnFullyCleaned;

    // Useful values for UI/materials later.
    public float CurrentDirtAmount => currentDirtAmount;
    public float MaxDirtAmount => maxDirtAmount;

    public bool IsFullyClean =>
        currentDirtAmount <= 0f;

    // 1 = completely dirty
    // 0 = completely clean
    public float DirtPercentage
    {
        get
        {
            if (maxDirtAmount <= 0f)
                return 0f;

            return currentDirtAmount / maxDirtAmount;
        }
    }

    private void Awake()
    {
        // Every time this object spawns,
        // begin with the dirt amount configured in the Inspector.
        currentDirtAmount = maxDirtAmount;

        if (showDebugLogs)
        {
            Debug.Log(
                $"[Cleaning] {gameObject.name} spawned with " +
                $"{currentDirtAmount} dirt."
            );
        }
    }

    /// <summary>
    /// Removes dirt from this surface.
    /// </summary>
    public void ApplyCleaning(float cleaningAmount)
    {
        if (IsFullyClean)
            return;

        if (cleaningAmount <= 0f)
            return;

        float oldAmount = currentDirtAmount;

        currentDirtAmount -= cleaningAmount;

        // Never allow dirt below zero.
        currentDirtAmount =
            Mathf.Clamp(
                currentDirtAmount,
                0f,
                maxDirtAmount
            );

        if (showDebugLogs)
        {
            Debug.Log(
                $"[Cleaning] {gameObject.name}: " +
                $"{oldAmount} -> {currentDirtAmount} " +
                $"(-{cleaningAmount})"
            );
        }

        OnDirtChanged?.Invoke(currentDirtAmount);

        if (IsFullyClean)
        {
            if (showDebugLogs)
            {
                Debug.Log(
                    $"[Cleaning] {gameObject.name} is FULLY CLEAN!"
                );
            }

            OnFullyCleaned?.Invoke();
        }
    }

    /// <summary>
    /// Resets the surface back to completely dirty.
    /// Useful for testing or respawning.
    /// </summary>
    public void ResetDirt()
    {
        currentDirtAmount = maxDirtAmount;

        OnDirtChanged?.Invoke(currentDirtAmount);

        if (showDebugLogs)
        {
            Debug.Log(
                $"[Cleaning] {gameObject.name} dirt reset to " +
                $"{currentDirtAmount}."
            );
        }
    }

    /// <summary>
    /// Allows other systems to directly set the dirt amount later.
    /// </summary>
    public void SetDirtAmount(float amount)
    {
        currentDirtAmount =
            Mathf.Clamp(
                amount,
                0f,
                maxDirtAmount
            );

        OnDirtChanged?.Invoke(currentDirtAmount);
    }
}