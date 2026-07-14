using UnityEngine;
using System;

public class ScrewComponent : MonoBehaviour
{
    public static event Action OnScrewRemoved;

    [Header("Screw Settings")]
    [Tooltip("How many clicks it takes to fully remove this screw.")]
    [SerializeField] private int rotationsRequired = 3;
    [SerializeField] private float rotationAmountPerClick = 45f;
    [SerializeField] private float extractDistancePerClick = 0.05f;

    private int currentClicks = 0;
    private bool isRemoved = false;

    public void InteractScrew()
    {
        if (isRemoved) return;

        currentClicks++;
        
        // Visual Juice: Rotate and back the screw out slightly per click
        transform.Rotate(Vector3.up, rotationAmountPerClick, Space.Self);
        transform.Translate(Vector3.up * extractDistancePerClick, Space.Self);

        Debug.Log($"[Unscrewing] {gameObject.name}: Click {currentClicks}/{rotationsRequired}");

        if (currentClicks >= rotationsRequired)
        {
            RemoveScrew();
        }
    }

    private void RemoveScrew()
    {
        isRemoved = true;
        Debug.Log($"[Chassis Update] {gameObject.name} fully extracted!");
        
        // Notify the system a screw is gone
        OnScrewRemoved?.Invoke();
        
        // Hide or destroy the screw placeholder
        gameObject.SetActive(false); 
    }
}