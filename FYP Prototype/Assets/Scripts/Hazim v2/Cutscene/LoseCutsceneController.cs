using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;

[DisallowMultipleComponent]
public class LoseCutsceneController : MonoBehaviour
{
    [Header("Timeline")]
    public PlayableDirector director;
    [Tooltip("Actual Camera with Cinemachine Brain. Keep this separate from the manager.")]
    public Camera cutsceneOutputCamera;
    [Tooltip("Assign player, workshop and computer Camera components. Their enabled states are restored on retry.")]
    public Camera[] gameplayCameras;
    [Tooltip("Movement, interaction and camera-controller scripts to lock. Exclude this component, the Director and Cinemachine Brain.")]
    public Behaviour[] gameplayControls;
    [Tooltip("Player GameObjects to deactivate during the cutscene and restore on retry.")]
    public GameObject[] playerObjects;

    public UnityEvent onCutsceneStarted = new UnityEvent();
    public UnityEvent onCutsceneFinished = new UnityEvent();
    public bool IsPlaying { get; private set; }
    public static event Action<bool> PlaybackStateChanged;

    private void SetPlaying(bool playing)
    {
        if (IsPlaying == playing) return;
        IsPlaying = playing;
        PlaybackStateChanged?.Invoke(playing);
    }

    private Action completion;
    private bool hasPlayed;
    private bool locked;
    private bool[] cameraStates;
    private bool[] controlStates;
    private bool[] objectStates;
    private bool outputWasActive;

    private void Awake()
    {
        if (director != null) director.playOnAwake = false;
        if (cutsceneOutputCamera != null) cutsceneOutputCamera.enabled = false;
    }

    public void PlayCutscene() { Play(null); }

    public void Play(Action showLosePanel)
    {
        if (hasPlayed || IsPlaying) return;
        if (!isActiveAndEnabled || director == null || director.playableAsset == null || !director.isActiveAndEnabled || cutsceneOutputCamera == null)
        {
            Debug.LogWarning("[LoseCutsceneController] Assign an active Director with a Timeline and a Cutscene Output Camera.", this);
            showLosePanel?.Invoke();
            return;
        }
        hasPlayed = true;
        completion = showLosePanel;
        cameraStates = new bool[gameplayCameras != null ? gameplayCameras.Length : 0];
        controlStates = new bool[gameplayControls != null ? gameplayControls.Length : 0];
        objectStates = new bool[playerObjects != null ? playerObjects.Length : 0];
        for (int i = 0; i < cameraStates.Length; i++)
            if (gameplayCameras[i] != null) cameraStates[i] = gameplayCameras[i].enabled;
        for (int i = 0; i < controlStates.Length; i++)
            if (gameplayControls[i] != null) controlStates[i] = gameplayControls[i].enabled;
        for (int i = 0; i < objectStates.Length; i++)
            if (playerObjects[i] != null) objectStates[i] = playerObjects[i].activeSelf;
        locked = true;
        for (int i = 0; i < controlStates.Length; i++)
            if (CanLock(gameplayControls[i])) gameplayControls[i].enabled = false;
        for (int i = 0; i < objectStates.Length; i++)
            if (playerObjects[i] != null && playerObjects[i] != gameObject) playerObjects[i].SetActive(false);
        for (int i = 0; i < cameraStates.Length; i++)
            if (gameplayCameras[i] != null && gameplayCameras[i] != cutsceneOutputCamera) gameplayCameras[i].enabled = false;
        if (cutsceneOutputCamera != null)
        {
            outputWasActive = cutsceneOutputCamera.gameObject.activeSelf;
            cutsceneOutputCamera.gameObject.SetActive(true);
            cutsceneOutputCamera.enabled = true;
        }
        SetPlaying(true);
        director.timeUpdateMode = DirectorUpdateMode.UnscaledGameTime;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.time = 0;
        onCutsceneStarted?.Invoke();
        if (IsPlaying && isActiveAndEnabled) director.Play();
    }

    private bool CanLock(Behaviour control)
    {
        return control != null && control != this && control != director;
    }

    private void Update()
    {
        if (!IsPlaying || director == null) return;
        double duration = director.duration;
        if (double.IsNaN(duration) || double.IsInfinity(duration) || director.time < duration - 0.001) return;
        SetPlaying(false);
        Action callback = completion;
        completion = null;
        onCutsceneFinished?.Invoke();
        callback?.Invoke();
    }

    public void RestoreGameplay()
    {
        SetPlaying(false);
        hasPlayed = false;
        completion = null;
        if (!locked) return;
        if (director != null) director.Stop();
        if (cutsceneOutputCamera != null)
        {
            cutsceneOutputCamera.enabled = false;
            if (cutsceneOutputCamera.gameObject != gameObject)
                cutsceneOutputCamera.gameObject.SetActive(outputWasActive);
        }
        for (int i = 0; i < cameraStates.Length && gameplayCameras != null && i < gameplayCameras.Length; i++)
            if (gameplayCameras[i] != null && gameplayCameras[i] != cutsceneOutputCamera) gameplayCameras[i].enabled = cameraStates[i];
        for (int i = 0; i < controlStates.Length && gameplayControls != null && i < gameplayControls.Length; i++)
            if (CanLock(gameplayControls[i])) gameplayControls[i].enabled = controlStates[i];
        for (int i = 0; i < objectStates.Length && playerObjects != null && i < playerObjects.Length; i++)
            if (playerObjects[i] != null && playerObjects[i] != gameObject) playerObjects[i].SetActive(objectStates[i]);
        locked = false;
    }

    private void OnDisable() { RestoreGameplay(); }
}