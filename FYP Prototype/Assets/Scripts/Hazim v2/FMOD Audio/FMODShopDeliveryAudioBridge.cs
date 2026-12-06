using UnityEngine;
using FMODUnity;
using FMOD.Studio;

[RequireComponent(typeof(ShopDeliveryPoint))]
public class FMODShopDeliveryAudioBridge : MonoBehaviour
{
    [Header("FMOD Event References")]
    [Tooltip("One-shot played when a customer item is successfully delivered.")]
    public EventReference deliverEvent;

    [Tooltip("One-shot played when player attempts to deliver to wrong shop.")]
    public EventReference wrongShopEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Enable for FMOD procedural/spatialized audio. Disable for baseline test conditions.")]
    public bool useFMOD = true;

    [Header("Volume Controls")]
    [Tooltip("Volume multiplier for delivery sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float deliverVolume = 1f;

    [Tooltip("Volume multiplier for wrong shop sound (0-1). Multiplies with global SFX volume.")]
    [Range(0f, 1f)] public float wrongShopVolume = 1f;

    [Header("Unity Native Audio (Baseline Comparative)")]
    [Tooltip("AudioSource for delivery/wrong shop sounds. Auto-created if null.")]
    [SerializeField] private AudioSource unityAudioSource;

    [Tooltip("Audio clip played when delivery succeeds.")]
    public AudioClip deliverClip;

    [Tooltip("Audio clip played when player attempts wrong shop delivery.")]
    public AudioClip wrongShopClip;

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

    private ShopDeliveryPoint deliveryPoint;

    private void Awake()
    {
        deliveryPoint = GetComponent<ShopDeliveryPoint>();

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

        if (deliverClip != null && deliverClip.loadState == AudioDataLoadState.Unloaded)
        {
            deliverClip.LoadAudioData();
        }
        if (wrongShopClip != null && wrongShopClip.loadState == AudioDataLoadState.Unloaded)
        {
            wrongShopClip.LoadAudioData();
        }
    }

    private void OnEnable()
    {
        ShopDeliveryPoint.OnJobDelivered += HandleJobDelivered;
        ShopDeliveryPoint.OnWrongShopAttempt += HandleWrongShopAttempt;
    }

    private void OnDisable()
    {
        ShopDeliveryPoint.OnJobDelivered -= HandleJobDelivered;
        ShopDeliveryPoint.OnWrongShopAttempt -= HandleWrongShopAttempt;
    }

    private void HandleJobDelivered(ShopDeliveryPoint point, ItemData itemData, int cashEarned, int xpEarned, float qualityPercent)
    {
        if (point != deliveryPoint) return;
        PlayDeliverySound();
    }

    private void HandleWrongShopAttempt(ShopDeliveryPoint point, ItemData itemData)
    {
        if (point != deliveryPoint) return;
        PlayWrongShopSound();
    }

    public void PlayDeliverySound()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!deliverEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(deliverEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(deliverVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(deliverClip, pos, deliverVolume);
        }
    }

    public void PlayWrongShopSound()
    {
        Vector3 pos = transform.position;

        if (IsFMODActive)
        {
            if (!wrongShopEvent.IsNull)
            {
                var instance = RuntimeManager.CreateInstance(wrongShopEvent);
                instance.set3DAttributes(RuntimeUtils.To3DAttributes(pos));
                instance.setVolume(wrongShopVolume);
                instance.start();
                instance.release();
            }
        }
        else
        {
            PlayUnityClip(wrongShopClip, pos, wrongShopVolume);
        }
    }

    private void PlayUnityClip(AudioClip clip, Vector3 position, float volumeMultiplier = 1f)
    {
        if (clip == null) return;
        float volume = AudioManager.Instance != null ? AudioManager.Instance.SFXVolume : 1.0f;
        if (volume <= 0.001f) volume = 1.0f;

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.EnsureActiveAudioListener();
        }

        AudioSource.PlayClipAtPoint(clip, position, volume * volumeMultiplier);
    }
}