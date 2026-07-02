using UnityEngine;

public class AudioHintSystem : MonoBehaviour
{
    public AudioSource proximityLoopSource;
    public Transform playerCamera;
    public float hintActivationRadius = 4f;

    void Start()
    {
        if (proximityLoopSource && !proximityLoopSource.isPlaying)
        {
            proximityLoopSource.loop = true;
            proximityLoopSource.Play();
        }
    }

    void Update()
    {
        // Simple raycast or distance check between camera/cursor projection and the item
        float distance = Vector3.Distance(transform.position, playerCamera.position);

        if (distance <= hintActivationRadius)
        {
            // Dynamic modulation: hum intensifies/sharpens as you get intimately close
            proximityLoopSource.volume = Mathf.Clamp01(1.0f - (distance / hintActivationRadius));
        }
        else
        {
            proximityLoopSource.volume = 0f;
        }
    }
}