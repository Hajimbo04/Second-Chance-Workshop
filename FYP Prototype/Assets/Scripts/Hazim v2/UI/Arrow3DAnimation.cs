using System.Collections.Generic;
using UnityEngine;
using DG.Tweening;

/// <summary>
/// Animates a 3D arrow (or any GameObject) by bobbing up/down and spinning on a single axis using DOTween.
/// </summary>
public class Arrow3DAnimation : MonoBehaviour
{
    public enum SpinAxis
    {
        X,
        Y,
        Z
    }

    [Header("Up & Down Bobbing")]
    [SerializeField] private bool enableBobbing = true;
    [Tooltip("Distance in meters to move up and down from the starting local position.")]
    [SerializeField] private float bobHeight = 0.25f;
    [Tooltip("Duration in seconds for one half-cycle (bottom to top).")]
    [Min(0.05f)]
    [SerializeField] private float bobDuration = 0.8f;
    [SerializeField] private Ease bobEase = Ease.InOutSine;
    [Tooltip("Local direction for bobbing (default is up: 0, 1, 0).")]
    [SerializeField] private Vector3 bobDirection = Vector3.up;

    [Header("Single-Axis Spin")]
    [SerializeField] private bool enableSpin = true;
    [SerializeField] private SpinAxis spinAxis = SpinAxis.Y;
    [Tooltip("Seconds per full 360-degree rotation.")]
    [Min(0.05f)]
    [SerializeField] private float spinDuration = 2f;
    [SerializeField] private bool reverseSpin = false;
    [SerializeField] private Ease spinEase = Ease.Linear;

    [Header("Playback")]
    [SerializeField] private bool playOnEnable = true;
    [SerializeField] private bool ignoreTimeScale = false;
    [Tooltip("Optional random start delay (0 = start immediately).")]
    [Min(0f)]
    [SerializeField] private float maxRandomStartDelay = 0f;

    [Header("Ignored Objects")]
    [Tooltip("GameObjects (such as child objects or this object itself) that will ignore all animation.")]
    [SerializeField] private List<GameObject> ignoredObjects = new List<GameObject>();

    private struct IgnoredPose
    {
        public Transform target;
        public Vector3 position;
        public Quaternion rotation;
    }

    private Vector3 initialLocalPosition;
    private Quaternion initialLocalRotation;
    private bool hasCachedInitialTransform;
    private readonly List<IgnoredPose> cachedIgnoredPoses = new List<IgnoredPose>();
    private Tween bobTween;
    private Tween spinTween;

    private void Awake()
    {
        CacheInitialTransform();
    }

    private void OnEnable()
    {
        CacheInitialTransform();
        if (playOnEnable)
        {
            PlayAnimation();
        }
    }

    private void OnDisable()
    {
        StopAnimation(resetTransform: true);
    }

    private void OnDestroy()
    {
        StopAnimation(resetTransform: false);
    }

    private void CacheInitialTransform()
    {
        if (hasCachedInitialTransform) return;
        initialLocalPosition = transform.localPosition;
        initialLocalRotation = transform.localRotation;

        cachedIgnoredPoses.Clear();
        Transform spaceParent = transform.parent;
        for (int i = 0; i < ignoredObjects.Count; i++)
        {
            GameObject obj = ignoredObjects[i];
            if (obj == null || obj == gameObject) continue;
            Transform t = obj.transform;
            if (!t.IsChildOf(transform)) continue;

            cachedIgnoredPoses.Add(new IgnoredPose
            {
                target = t,
                position = spaceParent != null ? spaceParent.InverseTransformPoint(t.position) : t.position,
                rotation = spaceParent != null ? Quaternion.Inverse(spaceParent.rotation) * t.rotation : t.rotation
            });
        }

        hasCachedInitialTransform = true;
    }

    private bool IsSelfIgnored()
    {
        for (int i = 0; i < ignoredObjects.Count; i++)
        {
            if (ignoredObjects[i] == gameObject) return true;
        }
        return false;
    }

    public void PlayAnimation()
    {
        StopAnimation(resetTransform: true);

        if (IsSelfIgnored()) return;

        float delay = maxRandomStartDelay > 0f ? Random.Range(0f, maxRandomStartDelay) : 0f;

        if (enableBobbing && bobHeight != 0f)
        {
            Vector3 dir = bobDirection.sqrMagnitude > 0.0001f ? bobDirection.normalized : Vector3.up;
            Vector3 targetLocalPos = initialLocalPosition + dir * bobHeight;

            bobTween = transform.DOLocalMove(targetLocalPos, bobDuration)
                .SetEase(bobEase)
                .SetLoops(-1, LoopType.Yoyo)
                .SetDelay(delay)
                .SetUpdate(ignoreTimeScale);
        }

        if (enableSpin)
        {
            Vector3 rotationDelta = GetSpinVector() * (reverseSpin ? -360f : 360f);

            spinTween = transform.DOLocalRotate(rotationDelta, spinDuration, RotateMode.LocalAxisAdd)
                .SetEase(spinEase)
                .SetLoops(-1, LoopType.Restart)
                .SetDelay(delay)
                .SetUpdate(ignoreTimeScale);
        }
    }

    public void StopAnimation(bool resetTransform = true)
    {
        if (bobTween != null)
        {
            bobTween.Kill();
            bobTween = null;
        }

        if (spinTween != null)
        {
            spinTween.Kill();
            spinTween = null;
        }

        if (resetTransform && hasCachedInitialTransform)
        {
            transform.localPosition = initialLocalPosition;
            transform.localRotation = initialLocalRotation;
            RestoreIgnoredObjects();
        }
    }

    private void LateUpdate()
    {
        if (bobTween != null || spinTween != null)
        {
            RestoreIgnoredObjects();
        }
    }

    private void RestoreIgnoredObjects()
    {
        if (cachedIgnoredPoses.Count == 0) return;

        Transform spaceParent = transform.parent;
        for (int i = 0; i < cachedIgnoredPoses.Count; i++)
        {
            IgnoredPose pose = cachedIgnoredPoses[i];
            if (pose.target == null) continue;

            if (spaceParent != null)
            {
                pose.target.SetPositionAndRotation(
                    spaceParent.TransformPoint(pose.position),
                    spaceParent.rotation * pose.rotation);
            }
            else
            {
                pose.target.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }
    }

    private Vector3 GetSpinVector()
    {
        switch (spinAxis)
        {
            case SpinAxis.X: return Vector3.right;
            case SpinAxis.Z: return Vector3.forward;
            default: return Vector3.up;
        }
    }
}
