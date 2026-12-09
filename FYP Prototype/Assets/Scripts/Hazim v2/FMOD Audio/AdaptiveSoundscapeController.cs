using UnityEngine;

public class AdaptiveSoundscapeController : MonoBehaviour
{
    [Header("FMOD Parameter Names")]
    [SerializeField] private string timeOfDayParam = "Time_Of_Day";
    [SerializeField] private string isOutdoorsParam = "Is_Outdoors";
    [SerializeField] private string workstationStateParam = "Workshop_State";

    [Header("References")]
    public ShiftDayNightController dayNightController;
    public WorkshopViewManager viewManager;

    [Header("Indoor/Outdoor State")]
    public bool isPlayerOutdoors = false;
    public float blendSpeed = 3f;

    [Header("Trigger Detection")]
    [SerializeField] private bool invertTriggerAsIndoors = true;

    private Transform playerTransform;
    private Collider[] workshopColliders;
    private float currentOutdoorBlend = 0f;

    [Header("Unity Native Fallback Clips")]
    [SerializeField] private AudioClip indoorDayClip;
    [SerializeField] private AudioClip indoorNightClip;
    [SerializeField] private AudioClip outdoorDayClip;
    [SerializeField] private AudioClip outdoorNightClip;

    private AudioSource ambienceSource;
    private AudioLowPassFilter lowPassFilter;
    private AudioClip currentClip;

    private void Start()
    {
        if (dayNightController == null) dayNightController = FindFirstObjectByType<ShiftDayNightController>();
        if (viewManager == null) viewManager = FindFirstObjectByType<WorkshopViewManager>();

        FirstPersonController fpc = FindFirstObjectByType<FirstPersonController>();
        if (fpc != null) playerTransform = fpc.transform;
        else if (Camera.main != null) playerTransform = Camera.main.transform;
        else
        {
            GameObject tagged = GameObject.FindWithTag("Player");
            if (tagged != null) playerTransform = tagged.transform;
        }

        workshopColliders = GetComponents<Collider>();

        ambienceSource = AudioManager.Instance != null ? AudioManager.Instance.AmbienceSource : null;
        if (ambienceSource != null)
            lowPassFilter = ambienceSource.GetComponent<AudioLowPassFilter>();
        if (lowPassFilter == null && ambienceSource != null)
            lowPassFilter = ambienceSource.gameObject.AddComponent<AudioLowPassFilter>();
    }

    public void SetOutdoors(bool outdoors)
    {
        isPlayerOutdoors = outdoors;
    }

    private void Update()
    {
        bool isInsideAnyCollider = false;
        if (playerTransform != null && workshopColliders != null)
        {
            Vector3 checkPos = playerTransform.position + Vector3.up * 0.5f;
            foreach (Collider col in workshopColliders)
            {
                if (col == null) continue;
                if (col.ClosestPoint(checkPos) == checkPos)
                {
                    isInsideAnyCollider = true;
                    break;
                }
            }
        }
        isPlayerOutdoors = invertTriggerAsIndoors ? !isInsideAnyCollider : isInsideAnyCollider;

        currentOutdoorBlend = Mathf.MoveTowards(currentOutdoorBlend, isPlayerOutdoors ? 1f : 0f, blendSpeed * Time.deltaTime);

        float targetWorkstationState = 0f;
        if (viewManager != null)
        {
            if (viewManager.IsInWorkshopMode) targetWorkstationState = 1f;
            else if (viewManager.IsInComputerMode) targetWorkstationState = 2f;
        }

        float timeOfDay = dayNightController != null ? dayNightController.CurrentShiftProgress : 0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.SetAmbienceParameter(timeOfDayParam, timeOfDay);
            AudioManager.Instance.SetAmbienceParameter(isOutdoorsParam, currentOutdoorBlend);
            AudioManager.Instance.SetAmbienceParameter(workstationStateParam, targetWorkstationState);

            if (AudioManager.Instance.CurrentBackend == AudioBackend.UnityNative)
                HandleUnityNativeFallback(targetWorkstationState, dayNightController != null && dayNightController.IsDaytime);
        }
    }

    private void HandleUnityNativeFallback(float targetWorkstationState, bool isDaytime)
    {
        if (ambienceSource == null) return;

        AudioClip desiredClip = null;
        if (isPlayerOutdoors)
            desiredClip = isDaytime ? outdoorDayClip : outdoorNightClip;
        else
            desiredClip = isDaytime ? indoorDayClip : indoorNightClip;

        if (desiredClip != null && desiredClip != currentClip)
        {
            currentClip = desiredClip;
            ambienceSource.clip = desiredClip;
            if (!ambienceSource.isPlaying) ambienceSource.Play();
        }

        if (lowPassFilter != null)
        {
            lowPassFilter.cutoffFrequency = (targetWorkstationState != 0f) ? 950f : 22000f;
        }
    }
}
