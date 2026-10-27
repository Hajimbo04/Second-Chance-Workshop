using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(PartExtractionController))]
public class PartExtractionAudioBridge : MonoBehaviour
{
    [Header("FMOD Event Reference")]
    [Tooltip("One-shot played when pulling an extractable component out of its socket.")]
    [SerializeField] private EventReference extractionEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    private PartExtractionController extractionController;

    private void Awake()
    {
        extractionController = GetComponent<PartExtractionController>();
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
        if (!useFMOD || extractionEvent.IsNull) return;

        // Create 3D instance at the exact extraction point in world space
        FMOD.Studio.EventInstance extractInst = RuntimeManager.CreateInstance(extractionEvent);
        extractInst.set3DAttributes(RuntimeUtils.To3DAttributes(spawnPosition));

        // 1. Pass weight parameter (0.0 to 1.0 kg for heavier clunks)
        extractInst.setParameterByName("Part_Weight", Mathf.Clamp01(weightKg));

        // 2. Map material type to Material_ID (0 = Circuitry/Metal, 1 = Plastic/Wood, 2 = Glass/Ceramic)
        int matID = ParseMaterialType(materialType);
        extractInst.setParameterByName("Material_ID", matID);

        extractInst.start();
        extractInst.release();

        Debug.Log($"[Audio Bridge] Part Extracted: {partName} ({materialType}, {weightKg:F2}kg) at {spawnPosition} -> Material_ID: {matID}");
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
