using UnityEngine;

public enum ItemState
{
    Inspection,
    Disassembly,
    InternalRepair,
    SurfacePrep,
    Finishing,
    Reassembly,
    Completed
}

public class ItemStateManager : MonoBehaviour
{
    [Header("Current Phase")]
    public ItemState currentState = ItemState.Disassembly;

    [HideInInspector]
    public bool usedSalvagedDonorPart = false;

    public void ChangeState(ItemState newState)
    {
        if (currentState == newState) return;
        currentState = newState;
        Debug.Log($"[State Manager] Game Phase updated to: {currentState}");
    }

    public bool IsInState(ItemState stateToCheck)
    {
        return currentState == stateToCheck;
    }

    public bool IsCoverAttached()
    {
        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis == null) return true;
        if (dis.accessCoverMesh == null) return !dis.HasCoverBeenDetached;
        return dis.accessCoverMesh.activeInHierarchy && dis.accessCoverMesh.transform.IsChildOf(this.transform);
    }

    public bool IsMidRepair()
    {
        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis == null) return false;
        if (dis.isPanelFlying) return true;
        if (!IsCoverAttached()) return true;
        if (!AreAllBoltsSecured()) return true;
        return false;
    }

    public bool AreAllBoltsSecured()
    {
        DisassemblyController dis = GetComponent<DisassemblyController>();
        if (dis == null) return true;
        return !dis.isReassemblingBolts && dis.remainingParts >= dis.totalBolts;
    }

    public bool AreAllInternalPartsInstalled()
    {
        PartInstallationController[] installers = GetComponentsInChildren<PartInstallationController>(true);
        foreach (var installer in installers)
        {
            if (installer != null && !installer.AreAllPartsInstalled())
            {
                return false;
            }
        }
        return true;
    }

    public bool IsSurfaceCleaned()
    {
        SurfaceCleaning clean = GetComponent<SurfaceCleaning>();
        return clean == null || clean.isClean;
    }

    public bool IsSurfacePainted()
    {
        SurfacePainting paint = GetComponent<SurfacePainting>();
        return paint != null && paint.isPainted;
    }

    public bool IsPhysicallyAssembled()
    {
        return AreAllInternalPartsInstalled() && IsCoverAttached() && AreAllBoltsSecured();
    }

    public bool IsReadyForDelivery()
    {
        return IsPhysicallyAssembled() || currentState == ItemState.Completed;
    }

    public void EvaluateOverallItemState()
    {
        bool partsDone = AreAllInternalPartsInstalled();
        bool coverOn = IsCoverAttached();
        bool boltsSecured = AreAllBoltsSecured();
        bool cleaned = IsSurfaceCleaned();
        bool painted = IsSurfacePainted();

        if (partsDone && coverOn && boltsSecured)
        {
            ChangeState(ItemState.Completed);
            if (cleaned)
            {
                string finishNote = painted ? " (with Custom Paint Bonus!)" : "";
                Debug.Log($"[State Manager] All repair, cleaning, and reassembly tasks complete! Item is 100% Completed!{finishNote}");
            }
            else
            {
                Debug.Log("[State Manager] Item is physically assembled and ready for delivery! (Surface cleaning incomplete).");
            }
            return;
        }

        if (!coverOn)
        {
            ChangeState(partsDone ? ItemState.Reassembly : ItemState.InternalRepair);
            return;
        }

        if (!boltsSecured)
        {
            DisassemblyController dis = GetComponent<DisassemblyController>();
            if (dis != null && dis.isReassemblingBolts)
            {
                ChangeState(ItemState.Reassembly);
            }
            else
            {
                ChangeState(ItemState.Disassembly);
            }
            return;
        }

        ChangeState(ItemState.Disassembly);
    }
}