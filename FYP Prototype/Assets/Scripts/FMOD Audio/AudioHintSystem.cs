using UnityEngine;
using UnityEngine.InputSystem;

public class AudioHintSystem : MonoBehaviour
{
    public AudioSource proximityLoopSource;
    public Camera mainCamera;
    public float hintActivationRadius = 1.0f;

    [HideInInspector] public bool isTemporarilyMuted = false;

    void Start()
    {
        if (mainCamera == null)
        {
            GameObject inspectCam = GameObject.Find("Inspect_Camera");

            if (inspectCam != null)
            {
                mainCamera = inspectCam.GetComponent<Camera>();
            }
            else
            {
                mainCamera = Camera.main; // Failsafe
            }
        }

        if (proximityLoopSource && !proximityLoopSource.isPlaying)
        {
            proximityLoopSource.loop = true;
            proximityLoopSource.Play();
        }
    }

    void Update()
    {
        if (Mouse.current == null || mainCamera == null) return;

        // NEW: If muted (being dragged), kill the volume and skip the math
        if (isTemporarilyMuted)
        {
            proximityLoopSource.volume = 0f;
            return;
        }

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Ray cursorRay = mainCamera.ScreenPointToRay(mousePos);
        Vector3 pointToRayOrigin = transform.position - cursorRay.origin;
        float distanceToCursorRay = Vector3.Cross(cursorRay.direction, pointToRayOrigin).magnitude;

        if (distanceToCursorRay <= hintActivationRadius)
        {
            proximityLoopSource.volume = Mathf.Clamp01(1.0f - (distanceToCursorRay / hintActivationRadius));
        }
        else
        {
            proximityLoopSource.volume = 0f;
        }
    }
}