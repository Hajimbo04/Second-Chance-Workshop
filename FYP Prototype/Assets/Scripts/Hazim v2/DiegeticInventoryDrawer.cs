using UnityEngine;
using System.Collections;

public class DiegeticInventoryDrawer : MonoBehaviour
{
    [Header("Drawer Settings")]
    [Tooltip("The 3D mesh or Canvas that will slide up and down.")]
    public Transform drawerTransform;
    [Tooltip("The exact spot the flying part should target.")]
    public Transform dropPoint;
    
    [Tooltip("The local position when the drawer is hidden below the table.")]
    public Vector3 closedLocalPosition = new Vector3(0, -0.5f, 0);
    [Tooltip("The local position when the drawer is open and visible.")]
    public Vector3 openLocalPosition = new Vector3(0, 0.1f, 0);
    
    [Tooltip("How fast the drawer moves in and out.")]
    public float slideSpeed = 4f;
    [Tooltip("How long the drawer stays open after catching a part.")]
    public float openWaitTime = 1.0f;

    private Coroutine activeCoroutine;
    private bool isOpen = false;

    void Start()
    {
        if (drawerTransform != null)
        {
            drawerTransform.localPosition = closedLocalPosition;
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha5))
        {
            ToggleDrawer();
        }
    }

    public void ToggleDrawer()
    {
        isOpen = !isOpen;
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(SlideDrawer(isOpen ? openLocalPosition : closedLocalPosition));
    }

    public void OpenDrawer()
    {
        if (activeCoroutine != null) StopCoroutine(activeCoroutine);
        activeCoroutine = StartCoroutine(AutoCatchSequence());
    }

    private IEnumerator AutoCatchSequence()
    {
        isOpen = true;
        yield return StartCoroutine(SlideDrawer(openLocalPosition));
        yield return new WaitForSeconds(openWaitTime);
        isOpen = false;
        yield return StartCoroutine(SlideDrawer(closedLocalPosition));
    }

    private IEnumerator SlideDrawer(Vector3 targetPos)
    {
        if (drawerTransform == null) yield break;
        Vector3 startPos = drawerTransform.localPosition;
        float t = 0;
        while (t < 1f)
        {
            t += Time.deltaTime * slideSpeed;
            drawerTransform.localPosition = Vector3.Lerp(startPos, targetPos, Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        drawerTransform.localPosition = targetPos;
    }
}