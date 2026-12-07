using UnityEngine;
using UnityEngine.EventSystems;
using System;

public class SurfacePainting : MonoBehaviour
{
    [Header("Component References")]
    public ToolManager toolManager;
    public ItemStateManager stateManager;
    public DisassemblyController disassemblyController;
    private Renderer itemRenderer;
    private DirtyObject dirtyObject;

    [Header("Legacy Materials (items without DirtyObject)")]
    public Material matPrimed;
    public Material matGlossy;

    [Header("Painting Settings")]
    [Tooltip("Coverage deposited per second under the spray.")]
    [Min(0.01f)] public float paintSpeed = 0.5f;
    [Tooltip("Spray strength multiplier. Default 4 makes the existing 0.5 speed fill a patch in about half a second.")]
    [Min(0.01f)] public float sprayStrengthMultiplier = 4f;
    [ColorUsage(false)] public Color paintColor = new Color(0.1f, 0.55f, 0.65f, 1f);
    [Tooltip("Spray radius in world metres.")]
    [Min(0.001f)] public float brushRadius = 0.05f;
    [Tooltip("Upgrade multiplier. 2 doubles radius, approximately quadrupling area.")]
    [Min(0.01f)] public float brushSizeMultiplier = 1f;
    [Min(0.0001f)] public float brushDepth = 0.008f;
    [Tooltip("0.9 means 90% coverage. Completion fills the small remaining area.")]
    [Range(0.01f,1f)] public float completionThreshold = 0.9f;
    public float EffectiveBrushRadius => Mathf.Max(.001f,brushRadius)*Mathf.Max(.01f,brushSizeMultiplier);
    public bool HasReachedPaintingThreshold => paintProgress >= Mathf.Clamp(completionThreshold,.01f,1f);

    [Header("State Tracking")]
    [Range(0f,1f)] public float paintProgress;
    public bool isPainted;
    [HideInInspector] public bool hasSprayedColor;
    [HideInInspector] public Color lastSprayedColor = Color.white;

    public float CurrentSprayVelocity { get; private set; }

    [Header("Paint Diagnostics")]
    public bool logPaintDiagnostics = true;
    [SerializeField] private string paintingStatus = "Not initialized";
    private string lastReportedStatus;
    private float lastProgressReport = -1;
    private float nextStatusLog;
    private int lastLoggedProgress = -1;
    private void ReportStatus(string status, bool log = false)
    {
        paintingStatus=status;
        if(!logPaintDiagnostics || !log || Time.unscaledTime<nextStatusLog || status==lastReportedStatus)return;
        lastReportedStatus=status;nextStatusLog=Time.unscaledTime+1;
        Debug.Log("[Painting] "+name+": "+status,this);
    }
    private string BlockingUIName()
    {
        var hits=new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=Input.mousePosition},hits);
        return hits.Count>0 ? hits[0].gameObject.name : "UI";
    }
    private bool isCurrentlySpraying;
    private bool hasPreviousStroke;
    private Vector2 previousMouse;
    public static event Action OnSprayStart;
    public static event Action OnSprayStop;
    public static Color? GlobalPaintColor;

    // Color changes affect future strokes; existing painted colors are retained.
    public void SetPaintColor(Color color) { paintColor=color; paintColor.a=1; GlobalPaintColor=paintColor; }
    public void SetBrushRadius(float radius)
    { if(!float.IsNaN(radius) && !float.IsInfinity(radius))brushRadius=Mathf.Max(.001f,radius); }
    public void SetBrushSizeMultiplier(float multiplier)
    { if(!float.IsNaN(multiplier) && !float.IsInfinity(multiplier))brushSizeMultiplier=Mathf.Max(.01f,multiplier); }
    private Color WorkingPaintColor => QualitySettings.activeColorSpace==ColorSpace.Linear ? paintColor.linear : paintColor;

    void Start()
    {
        if(GlobalPaintColor.HasValue) paintColor=GlobalPaintColor.Value;
        itemRenderer=GetComponent<Renderer>();
        dirtyObject=GetComponent<DirtyObject>();
        if(dirtyObject!=null)dirtyObject.Initialize();
        if(toolManager==null)toolManager=FindFirstObjectByType<ToolManager>();
        if(stateManager==null)stateManager=GetComponent<ItemStateManager>();
        if(stateManager==null)stateManager=FindFirstObjectByType<ItemStateManager>();
        if(disassemblyController==null)disassemblyController=GetComponent<DisassemblyController>();
        if((dirtyObject==null || !dirtyObject.IsReady) && matPrimed!=null && itemRenderer!=null && GetComponent<SurfaceCleaning>()==null)
            itemRenderer.material=matPrimed;
    }

    void Update()
    {
        // Only the item held by the tool system may process spray input or completion.
        if(toolManager==null || toolManager.itemController==null || !toolManager.itemController.isPickedUp
            || toolManager.itemController.GetComponent<SurfacePainting>()!=this)
        { ReportStatus("Inactive: this is not the held item");StopSpraying();return; }
        if(!isPainted && HasReachedPaintingThreshold) { CompletePainting();return; }
        if(isPainted) { ReportStatus("Already painted");StopSpraying();return; }
        if(toolManager==null) { ReportStatus("No ToolManager assigned",Input.GetMouseButton(0));StopSpraying();return; }
        if(toolManager.activeToolID!=2) { ReportStatus("Spray tool not selected");StopSpraying();return; }
        if(PaintColorWheelUI.Instance!=null && (PaintColorWheelUI.Instance.IsOpen || PaintColorWheelUI.Instance.LastCloseFrame==Time.frameCount)) { ReportStatus("Color picker active");StopSpraying();return; }
        if(!Input.GetMouseButton(0)) { ReportStatus("Spray equipped: hold LEFT mouse button");StopSpraying();return; }
        if(Camera.main==null) { ReportStatus("No enabled MainCamera",true);StopSpraying();return; }
        if(EventSystem.current!=null && EventSystem.current.IsPointerOverGameObject())
        { ReportStatus("Blocked by UI: "+BlockingUIName(),true);StopSpraying();return; }
        Vector2 mouse=Input.mousePosition;
        if(!hasPreviousStroke)previousMouse=mouse;

        float sprayVelocity = (mouse - previousMouse).magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
        CurrentSprayVelocity = sprayVelocity;

        Camera camera=Camera.main;
        Vector3 centre=camera.WorldToScreenPoint(transform.position);
        Vector3 edge=camera.WorldToScreenPoint(transform.position+camera.transform.right*EffectiveBrushRadius);
        float spacing=Mathf.Max(2f,Vector2.Distance(new Vector2(centre.x,centre.y),new Vector2(edge.x,edge.y))*.5f);
        int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(previousMouse,mouse)/spacing),1,32);
        bool local=dirtyObject!=null && dirtyObject.IsReady;
        if(local)dirtyObject.BeginSprayStroke();
        bool sprayed=false;
        for(int step=1;step<=steps;step++)
        {
            Ray ray=Camera.main.ScreenPointToRay(Vector2.Lerp(previousMouse,mouse,(float)step/steps));
            if(!Physics.Raycast(ray,out RaycastHit hit,Mathf.Infinity,~0,QueryTriggerInteraction.Ignore)) { ReportStatus("Camera ray misses all solid colliders",true);continue; }
            if(hit.collider.gameObject!=gameObject && !hit.collider.transform.IsChildOf(transform)) { ReportStatus("Camera ray hits another object: "+hit.collider.name,true);continue; }
            float deposit=Mathf.Max(0,paintSpeed)*Mathf.Max(.01f,sprayStrengthMultiplier)*Time.deltaTime;
            // Local samples cover a continuous stroke; overlapping stamps use the maximum
            // deposit for this frame, so movement does not dilute or multiply the coat.
            if(!local)deposit/=steps;
            if(dirtyObject!=null && dirtyObject.IsReady)
            {
                bool hitMesh=dirtyObject.Spray(ray,EffectiveBrushRadius,brushDepth,deposit,WorkingPaintColor);
                sprayed |= hitMesh;
                if(!hitMesh)ReportStatus("Collider hit, but no paintable mesh hit. Check DirtyObject Target Renderers and mesh Read/Write.",true);
            }
            else
            {
                paintProgress=Mathf.Clamp01(paintProgress+deposit);
                UpdateLegacyAppearance();
                sprayed=true;
            }
        }
        if(local)dirtyObject.EndSprayStroke();
        if(!sprayed) { StopSpraying();return; }
        hasSprayedColor = true;
        lastSprayedColor = paintColor;
        previousMouse=mouse;hasPreviousStroke=true;
        if(!isCurrentlySpraying)
        { isCurrentlySpraying=true;OnSprayStart?.Invoke(); }
        if(dirtyObject!=null && dirtyObject.IsReady)paintProgress=dirtyObject.LocalPaintFraction;
        int percent=Mathf.FloorToInt(paintProgress*100);
        if(percent!=lastLoggedProgress)
        { lastLoggedProgress=percent;Debug.Log($"Painting Progress: {percent}%"); }
        ReportStatus($"Spraying: {paintProgress*100f:F2}% coverage; radius {EffectiveBrushRadius:F3} m");
        if(logPaintDiagnostics && Time.unscaledTime>=nextStatusLog && Mathf.Abs(paintProgress-lastProgressReport)>=0.001f)
        {
            lastProgressReport=paintProgress;
            nextStatusLog=Time.unscaledTime+0.5f;
            Debug.Log($"[Painting] {name}: coverage {paintProgress*100f:F2}%",this);
        }
        if(HasReachedPaintingThreshold)CompletePainting();
    }

    private void UpdateLegacyAppearance()
    {
        if(itemRenderer==null)return;
        Material m=itemRenderer.material;
        if(matPrimed!=null && matGlossy!=null)m.Lerp(matPrimed,matGlossy,paintProgress);
        Color start=matPrimed!=null ? matPrimed.color : Color.white;
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.Lerp(start,paintColor,paintProgress));
        else if(m.HasProperty("_Color"))m.SetColor("_Color",Color.Lerp(start,paintColor,paintProgress));
    }

    private void CompletePainting()
    {
        if(isPainted)return;
        paintProgress=1f;isPainted=true;
        if(dirtyObject!=null && dirtyObject.IsReady)dirtyObject.FinishLocalPainting(WorkingPaintColor);
        else UpdateLegacyAppearance();
        StopSpraying();
        lastLoggedProgress=100;
        Debug.Log("Painting Progress: 100%");
        Debug.Log("Surface Painting Complete!");
        if(toolManager!=null && toolManager.activeToolID==2)toolManager.UnequipTool();
        if(stateManager==null)stateManager=GetComponent<ItemStateManager>();
        if(disassemblyController==null)disassemblyController=GetComponent<DisassemblyController>();
        if(stateManager!=null)
        {
            stateManager.EvaluateOverallItemState();
        }
    }
    private void StopSpraying()
    {
        hasPreviousStroke=false;
        CurrentSprayVelocity = 0f;
        if(!isCurrentlySpraying)return;
        isCurrentlySpraying=false;OnSprayStop?.Invoke();
    }
    void OnDisable() { StopSpraying(); }
}
