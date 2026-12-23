using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(WorkshopDropZone))]
public class JobInboxSparkle : MonoBehaviour
{
    [Tooltip("Looping sparkle effect positioned above the customer inbox tray.")]
    [SerializeField] private ParticleSystem sparkle;

    private WorkshopDropZone inbox;
    private bool isShowing;

    private void Awake()
    {
        inbox = GetComponent<WorkshopDropZone>();
        if (sparkle != null)
            sparkle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void LateUpdate()
    {
        bool shouldShow = inbox.isInboxTray && inbox.IsOccupied &&
            inbox.currentItem != null && inbox.currentItem.isCustomerItem;

        if (sparkle == null || shouldShow == isShowing) return;

        isShowing = shouldShow;
        if (isShowing)
            sparkle.Play(true);
        else
            sparkle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void OnDisable()
    {
        isShowing = false;
        if (sparkle != null)
            sparkle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
