using UnityEngine;
using FMODUnity;

[RequireComponent(typeof(CharacterController))]
public class PlayerFootstepAudio : MonoBehaviour
{
    [Header("FMOD Event Configuration")]
    [Tooltip("Select your FMOD footstep event here (e.g. event:/SFX_Footstep).")]
    public EventReference footstepEvent;

    [Header("Step Timing")]
    [Tooltip("Distance in world meters the player must walk before triggering a footstep.")]
    public float stepDistance = 2.0f;

    [Header("Ground Detection")]
    [Tooltip("Layer mask containing the floor colliders.")]
    public LayerMask groundLayers = ~0;
    [Tooltip("Distance below feet to probe for floor material.")]
    public float groundCheckDistance = 1.2f;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Allows instant toggling between FMOD procedural/material audio and silent/baseline.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for footsteps. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;
    [Tooltip("Clips for Metal / Concrete / Default surfaces (Material_ID = 0).")]
    [SerializeField] private AudioClip[] metalFootstepClips;
    [Tooltip("Clips for Wood surfaces (Material_ID = 1).")]
    [SerializeField] private AudioClip[] woodFootstepClips;
    [Tooltip("Clips for Glass / Tile surfaces (Material_ID = 2).")]
    [SerializeField] private AudioClip[] glassTileFootstepClips;
    [Tooltip("Fallback footstep clips if material-specific array is empty.")]
    [SerializeField] private AudioClip[] defaultFootstepClips;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private CharacterController controller;
    private float distanceTraveled = 0f;
    private Vector3 previousPosition;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        previousPosition = transform.position;

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
            }
        }
    }

    void Update()
    {
        if (controller == null) return;


        Vector3 horizontalMove = transform.position - previousPosition;
        horizontalMove.y = 0f; 

        if (controller.isGrounded && horizontalMove.magnitude > 0.001f)
        {
            distanceTraveled += horizontalMove.magnitude;

            if (distanceTraveled >= stepDistance)
            {
                PlayFootstep();
                distanceTraveled = 0f;
            }
        }
        else
        {

            if (!controller.isGrounded)
            {
                distanceTraveled = 0f;
            }
        }

        previousPosition = transform.position;
    }

    private void PlayFootstep()
    {
        int materialID = DetectFloorMaterial();

        if (IsFMODActive)
        {
            if (footstepEvent.IsNull) return;


            FMOD.Studio.EventInstance stepInstance = RuntimeManager.CreateInstance(footstepEvent);
            stepInstance.set3DAttributes(RuntimeUtils.To3DAttributes(transform.position));


            stepInstance.setParameterByName("Material_ID", materialID);

            stepInstance.start();
            stepInstance.release();
        }
        else
        {
            PlayUnityFootstep(materialID);
        }
    }

    private void PlayUnityFootstep(int materialID)
    {
        AudioClip[] targetArray = defaultFootstepClips;

        switch (materialID)
        {
            case 0:
                if (metalFootstepClips != null && metalFootstepClips.Length > 0) targetArray = metalFootstepClips;
                break;
            case 1:
                if (woodFootstepClips != null && woodFootstepClips.Length > 0) targetArray = woodFootstepClips;
                break;
            case 2:
                if (glassTileFootstepClips != null && glassTileFootstepClips.Length > 0) targetArray = glassTileFootstepClips;
                break;
        }

        if (targetArray == null || targetArray.Length == 0)
        {
            targetArray = defaultFootstepClips;
        }

        if (targetArray != null && targetArray.Length > 0)
        {
            AudioClip clip = targetArray[Random.Range(0, targetArray.Length)];
            if (clip != null && unityAudioSource != null)
            {
                unityAudioSource.pitch = Random.Range(0.92f, 1.08f);
                float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
                if (volume <= 0.001f) volume = 1.0f;
                unityAudioSource.PlayOneShot(clip, volume);
            }
        }
    }

    private int DetectFloorMaterial()
    {
        Ray ray = new Ray(transform.position + Vector3.up * 0.1f, Vector3.down);

        if (Physics.Raycast(ray, out RaycastHit hit, groundCheckDistance, groundLayers))
        {

            CleanableSurface surface = hit.collider.GetComponentInParent<CleanableSurface>();
            if (surface != null)
            {
                return surface.MaterialID;
            }

            string hitTag = hit.collider.tag.ToLower();
            if (hitTag.Contains("wood")) return 1;
            if (hitTag.Contains("glass") || hitTag.Contains("tile")) return 2;
            if (hitTag.Contains("metal")) return 0;
        }

        return 0;
    }
}
