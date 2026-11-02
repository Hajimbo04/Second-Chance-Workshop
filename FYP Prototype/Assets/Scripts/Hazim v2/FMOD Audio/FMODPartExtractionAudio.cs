using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(PartExtractionController))]
public class PartExtractionAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when pulling an extractable component out of its socket.")]
    [SerializeField] private EventReference extractionEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Uncheck to force Unity Native Audio on this object. Check to follow the global Audio Manager.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource component on this object. Auto-assigned or added if unassigned.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Default one-shot played when extracting a component.")]
    [SerializeField] private AudioClip extractionClip;

    [Tooltip("Material-specific extraction clips (0 = Metal/Circuitry, 1 = Plastic/Wood, 2 = Glass/Ceramic, or random pool).")]
    [SerializeField] private AudioClip[] materialExtractionClips;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
            {
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            }
            return useFMOD;
        }
    }

    private PartExtractionController extractionController;

    private void Awake()
    {
        extractionController = GetComponent<PartExtractionController>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
            }
        }
        // Set to 0 for 2D crisp clarity at workbench, avoiding 3D distance dropoff
        unityAudioSource.spatialBlend = 0f;
        unityAudioSource.volume = 1f;

        PreloadClip(extractionClip);
        if (materialExtractionClips != null)
        {
            foreach (var clip in materialExtractionClips) PreloadClip(clip);
        }
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void OnEnable()
    {
        if (extractionController != null)
        {
            extractionController.OnPartExtractedAtPosition += HandlePartExtractedAtPosition;
            extractionController.OnBrokenPartExtracted += HandlePartExtractedFallback;
        }
    }

    private void OnDisable()
    {
        if (extractionController != null)
        {
            extractionController.OnPartExtractedAtPosition -= HandlePartExtractedAtPosition;
            extractionController.OnBrokenPartExtracted -= HandlePartExtractedFallback;
        }
    }

    private int lastHandledFrame = -1;

    private void HandlePartExtractedAtPosition(string partName, float weightKg, string materialType, Vector3 worldPosition)
    {
        lastHandledFrame = Time.frameCount;
        TriggerExtractionAudio(partName, weightKg, materialType, worldPosition);
    }

    private void HandlePartExtractedFallback(string partName, float weightKg, string materialType)
    {
        // Avoid duplicate triggers if OnPartExtractedAtPosition already ran this frame
        if (lastHandledFrame == Time.frameCount) return;
        TriggerExtractionAudio(partName, weightKg, materialType, transform.position);
    }

    private void TriggerExtractionAudio(string partName, float weightKg, string materialType, Vector3 spawnPosition)
    {
        int matID = ParseMaterialType(materialType);

        if (IsFMODActive)
        {
            if (extractionEvent.IsNull) return;

            // Create 3D instance at the exact extraction point in world space
            FMOD.Studio.EventInstance extractInst = RuntimeManager.CreateInstance(extractionEvent);
            extractInst.set3DAttributes(RuntimeUtils.To3DAttributes(spawnPosition));

            // 1. Pass weight parameter (0.0 to 1.0 kg for heavier clunks)
            extractInst.setParameterByName("Part_Weight", Mathf.Clamp01(weightKg));

            // 2. Map material type to Material_ID (0 = Circuitry/Metal, 1 = Plastic/Wood, 2 = Glass/Ceramic)
            extractInst.setParameterByName("Material_ID", matID);

            extractInst.start();
            extractInst.release();

            Debug.Log($"[Audio Bridge] Part Extracted (FMOD): {partName} ({materialType}, {weightKg:F2}kg) -> Material_ID: {matID}");
        }
        else
        {
            AudioClip clipToPlay = extractionClip;

            // Use material match or fallback to random pool
            if (materialExtractionClips != null && materialExtractionClips.Length > 0)
            {
                if (matID >= 0 && matID < materialExtractionClips.Length && materialExtractionClips[matID] != null)
                {
                    clipToPlay = materialExtractionClips[matID];
                }
                else
                {
                    int randomIndex = Random.Range(0, materialExtractionClips.Length);
                    clipToPlay = materialExtractionClips[randomIndex];
                }
            }

            if (clipToPlay != null)
            {
                if (unityAudioSource == null)
                {
                    unityAudioSource = GetComponent<AudioSource>();
                    if (unityAudioSource == null)
                    {
                        unityAudioSource = gameObject.AddComponent<AudioSource>();
                        unityAudioSource.playOnAwake = false;
                    }
                }

                // Force 2D spatial blend, unmute, full volume property for PlayOneShot
                unityAudioSource.spatialBlend = 0f;
                unityAudioSource.mute = false;
                unityAudioSource.volume = 1f;

                // Ensure AudioListener is active
                if (AudioManager.Instance != null)
                {
                    AudioManager.Instance.EnsureActiveAudioListener();
                }

                if (clipToPlay.loadState == AudioDataLoadState.Unloaded)
                {
                    clipToPlay.LoadAudioData();
                }

                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f; // Guard against 0 volume in PlayerPrefs

                unityAudioSource.pitch = Random.Range(0.95f, 1.05f);
                unityAudioSource.PlayOneShot(clipToPlay, volume);
                Debug.Log($"[Audio Bridge] Part Extracted (Unity): {partName} -> Playing '{clipToPlay.name}' on {unityAudioSource.gameObject.name} (Vol={volume})");
            }
            else
            {
                Debug.LogWarning($"[Audio Bridge] Part Extracted (Unity): {partName} but no extractionClip or materialExtractionClips assigned!");
            }
        }
    }

    private int ParseMaterialType(string materialType)
    {
        string mat = materialType.ToLower().Trim();
        if (mat.Contains("circuit") || mat.Contains("metal")) return 0;
        if (mat.Contains("plastic") || mat.Contains("wood")) return 1;
        if (mat.Contains("glass") || mat.Contains("ceramic")) return 2;
        return 0; // Default
    }
}
