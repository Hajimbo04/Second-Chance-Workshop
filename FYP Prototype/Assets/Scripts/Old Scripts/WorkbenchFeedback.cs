using UnityEngine;

public class WorkbenchFeedback : MonoBehaviour
{
    [Header("Click Visual Feedback")]
    [Tooltip("Particle effect spawned wherever the player clicks.")]
    public ParticleSystem clickParticlePrefab;

    [Tooltip("Moves the particle slightly away from the surface to prevent clipping.")]
    public float clickParticleSurfaceOffset = 0.01f;

    /// <summary>
    /// Spawns the click particle at the raycast hit position.
    /// The particle is rotated so its forward direction follows
    /// the surface normal.
    /// </summary>
    public void SpawnClickParticle(RaycastHit hit)
    {
        if (clickParticlePrefab == null)
            return;

        Vector3 spawnPosition =
            hit.point +
            hit.normal * clickParticleSurfaceOffset;

        Quaternion spawnRotation =
            Quaternion.LookRotation(hit.normal);

        ParticleSystem particle =
            Instantiate(
                clickParticlePrefab,
                spawnPosition,
                spawnRotation
            );

        particle.Play();

        ParticleSystem.MainModule main =
            particle.main;

        float destroyDelay =
            main.duration +
            main.startLifetime.constantMax +
            0.1f;

        Destroy(
            particle.gameObject,
            destroyDelay
        );
    }
}