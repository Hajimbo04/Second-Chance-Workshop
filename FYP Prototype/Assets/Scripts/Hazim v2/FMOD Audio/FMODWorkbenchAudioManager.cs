using UnityEngine;
using FMODUnity;

public class FMODWorkbenchAudioManager : MonoBehaviour
{
    [Header("Workbench Link")]
    public PrecisionWorkbenchManager workbench;
    public SimpleSnapMechanic simpleSnap;

    [Header("FMOD Event References")]
    public EventReference foleyEvent;
    public EventReference snapEvent;
    public EventReference detachEvent;

    [Header("A/B Comparative Toggle")]
    [Tooltip("Check this to route through FMOD. Uncheck to leave audio silent here (so ContextAudioManager can play).")]
    public bool useFMOD = true;

    public bool IsFMODActive => AudioManager.Instance != null
        ? (AudioManager.Instance.CurrentBackend == AudioBackend.FMOD)
        : useFMOD;

    private void OnEnable()
    {
        if (workbench != null)
        {
            workbench.OnFoleyEvent += PlayFoley;
            workbench.OnSnapEvent += PlaySnap;
            workbench.OnDetachEvent += PlayDetach;
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent += PlaySnap;
        }
    }

    private void OnDisable()
    {
        if (workbench != null)
        {
            workbench.OnFoleyEvent -= PlayFoley;
            workbench.OnSnapEvent -= PlaySnap;
            workbench.OnDetachEvent -= PlayDetach;
        }

        if (simpleSnap != null)
        {
            simpleSnap.OnSnapEvent -= PlaySnap;
        }
    }

    private void PlayFoley()
    {
        if (!IsFMODActive || foleyEvent.IsNull) return;
        RuntimeManager.PlayOneShot(foleyEvent, transform.position);
    }

    private void PlaySnap()
    {
        if (!IsFMODActive || snapEvent.IsNull) return;
        RuntimeManager.PlayOneShot(snapEvent, transform.position);
    }

    private void PlayDetach()
    {
        if (!IsFMODActive || detachEvent.IsNull) return;
        RuntimeManager.PlayOneShot(detachEvent, transform.position);
    }
}
