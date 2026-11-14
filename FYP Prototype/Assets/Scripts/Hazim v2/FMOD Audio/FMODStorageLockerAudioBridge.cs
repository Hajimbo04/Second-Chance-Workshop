using UnityEngine;
using FMODUnity;

/// <summary>
/// FMOD and Unity Native comparative audio bridge for StorageLocker.
/// Implements SEC C:
/// - Locker shutter panel open and close (SHUTTER OPEN.ogg / SHUTTER CLOSE.ogg)
/// - Item spawn (ITEM SPAWN CONCEPT.ogg)
/// 
/// Attaches to StorageLocker without requiring modifications to StorageLocker.cs.
/// Automatically detects locker door movement and child items spawning inside the locker.
/// </summary>
[RequireComponent(typeof(StorageLocker))]
public class FMODStorageLockerAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References - SEC C")]
    [Tooltip("One-shot played when the locker shutter panel begins closing.")]
    [SerializeField] private EventReference shutterCloseEvent;

    [Tooltip("One-shot played when the locker shutter panel begins opening.")]
    [SerializeField] private EventReference shutterOpenEvent;

    [Tooltip("One-shot played when an item is generated/spawned in the locker.")]
    [SerializeField] private EventReference itemSpawnEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for locker shutter and item spawn audio. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when shutter panel closes (e.g. SHUTTER CLOSE.ogg).")]
    [SerializeField] private AudioClip shutterCloseClip;

    [Tooltip("Audio clip played when shutter panel opens (e.g. SHUTTER OPEN.ogg).")]
    [SerializeField] private AudioClip shutterOpenClip;

    [Tooltip("Audio clip played when an item spawns (e.g. ITEM SPAWN CONCEPT.ogg).")]
    [SerializeField] private AudioClip itemSpawnClip;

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

    private StorageLocker locker;
    private bool wasLockerOpened = false;
    private int previousChildCount = 0;

    private enum DoorMotionState { Idle, MovingDown, MovingUp }
    private DoorMotionState currentMotionState = DoorMotionState.Idle;
    private Vector3 previousDoorLocalPos;
    private Transform cachedDoorTransform;

    private void Awake()
    {
        locker = GetComponent<StorageLocker>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 1f;
                unityAudioSource.minDistance = 1f;
                unityAudioSource.maxDistance = 20f;
            }
        }

        PreloadClip(shutterCloseClip);
        PreloadClip(shutterOpenClip);
        PreloadClip(itemSpawnClip);

        FindDoorTransform();
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
        {
            clip.LoadAudioData();
        }
    }

    private void Start()
    {
        if (cachedDoorTransform != null)
        {
            previousDoorLocalPos = cachedDoorTransform.localPosition;
        }
        previousChildCount = CountAllDescendants(transform);
        if (locker != null) wasLockerOpened = locker.IsOpened();
    }

    private void Update()
    {
        MonitorDoorMotion();
        MonitorItemSpawns();
    }

    private void FindDoorTransform()
    {
        // Find door child Transform by common project naming if not assigned
        Transform door = transform.Find("LockerDoor");
        if (door == null) door = transform.Find("Door");
        if (door == null)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
            {
                if (child.name.ToLower().Contains("door") || child.name.ToLower().Contains("shutter"))
                {
                    door = child;
                    break;
                }
            }
        }
        cachedDoorTransform = door;
        if (cachedDoorTransform != null)
        {
            previousDoorLocalPos = cachedDoorTransform.localPosition;
        }
    }

    private void MonitorDoorMotion()
    {
        if (cachedDoorTransform == null) return;

        float deltaY = cachedDoorTransform.localPosition.y - previousDoorLocalPos.y;
        float threshold = 0.0001f;

        if (deltaY < -threshold)
        {
            // Door is moving downwards (closing/hiding shelf)
            if (currentMotionState != DoorMotionState.MovingDown)
            {
                currentMotionState = DoorMotionState.MovingDown;
                PlayShutterCloseAudio();
            }
        }
        else if (deltaY > threshold)
        {
            // Door is moving upwards (opening/revealing shelf)
            if (currentMotionState != DoorMotionState.MovingUp)
            {
                currentMotionState = DoorMotionState.MovingUp;
                PlayShutterOpenAudio();
            }
        }
        else
        {
            currentMotionState = DoorMotionState.Idle;
        }

        previousDoorLocalPos = cachedDoorTransform.localPosition;
    }

    private void MonitorItemSpawns()
    {
        if (locker == null) return;

        bool currentlyOpened = locker.IsOpened();
        int currentCount = CountAllDescendants(transform);

        // Transition: locker just rolled and opened, or items instantiated into hierarchy
        if ((!wasLockerOpened && currentlyOpened) || (currentCount > previousChildCount))
        {
            PlayItemSpawnAudio(transform.position);
        }

        wasLockerOpened = currentlyOpened;
        previousChildCount = currentCount;
    }

    private int CountAllDescendants(Transform root)
    {
        int count = root.childCount;
        for (int i = 0; i < root.childCount; i++)
        {
            count += CountAllDescendants(root.GetChild(i));
        }
        return count;
    }

    public void PlayShutterCloseAudio()
    {
        Vector3 pos = transform.position;
        if (IsFMODActive)
        {
            if (!shutterCloseEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(shutterCloseEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(shutterCloseClip, pos);
        }
    }

    public void PlayShutterOpenAudio()
    {
        Vector3 pos = transform.position;
        if (IsFMODActive)
        {
            if (!shutterOpenEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(shutterOpenEvent, pos);
            }
        }
        else
        {
            PlayUnityClip(shutterOpenClip, pos);
        }
    }

    public void PlayItemSpawnAudio(Vector3 spawnPosition)
    {
        if (IsFMODActive)
        {
            if (!itemSpawnEvent.IsNull)
            {
                RuntimeManager.PlayOneShot(itemSpawnEvent, spawnPosition);
            }
        }
        else
        {
            PlayUnityClip(itemSpawnClip, spawnPosition);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume);
            Debug.Log($"[Audio Bridge] StorageLocker Clip (Unity): Playing '{clip.name}' (Vol={volume}) on {gameObject.name}");
        }
    }
}
