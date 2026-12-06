using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(DiegeticInventoryDrawer))]
public class FMODDiegeticInventoryDrawerAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [SerializeField] private EventReference openEvent;
    [SerializeField] private EventReference closeEvent;

    [Header("A/B Comparative Toggle")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Range(0f, 1f)] public float drawerVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [SerializeField] private AudioSource unityAudioSource;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;

    public bool IsFMODActive
    {
        get
        {
            if (!useFMOD) return false;
            if (AudioManager.Instance != null)
                return AudioManager.Instance.CurrentBackend == AudioBackend.FMOD;
            return useFMOD;
        }
    }

    private DiegeticInventoryDrawer drawer;
    private bool lastRecordedIsOpen;
    private bool isInitialized = false;

    private void Awake()
    {
        drawer = GetComponent<DiegeticInventoryDrawer>();

        if (unityAudioSource == null)
        {
            unityAudioSource = GetComponent<AudioSource>();
            if (unityAudioSource == null)
            {
                unityAudioSource = gameObject.AddComponent<AudioSource>();
                unityAudioSource.playOnAwake = false;
                unityAudioSource.spatialBlend = 0f;
            }
        }

        PreloadClip(openClip);
        PreloadClip(closeClip);
    }

    private void Start()
    {
        if (drawer != null)
        {
            lastRecordedIsOpen = drawer.IsOpen;
            isInitialized = true;
        }
    }

    private void Update()
    {
        if (drawer == null) return;

        bool currentlyOpen = drawer.IsOpen;
        if (!isInitialized)
        {
            lastRecordedIsOpen = currentlyOpen;
            isInitialized = true;
            return;
        }

        if (currentlyOpen != lastRecordedIsOpen)
        {
            HandleStateChanged(currentlyOpen);
            lastRecordedIsOpen = currentlyOpen;
        }
    }

    private void PreloadClip(AudioClip clip)
    {
        if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
            clip.LoadAudioData();
    }

    private void HandleStateChanged(bool isOpen)
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            EventReference targetEvent = isOpen ? openEvent : closeEvent;
            if (!targetEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(targetEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(drawerVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            AudioClip targetClip = isOpen ? openClip : closeClip;
            PlayUnityClip(targetClip, pos);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
            AudioManager.Instance.EnsureActiveAudioListener();

        if (unityAudioSource != null)
        {
            unityAudioSource.PlayOneShot(clip, volume * drawerVolume);
        }
    }
}
