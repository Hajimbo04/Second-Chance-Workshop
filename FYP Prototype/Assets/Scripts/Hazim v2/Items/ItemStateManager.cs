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
        if (dis == null || dis.accessCoverMesh == null) return true;
        return dis.accessCoverMesh.activeInHierarchy && dis.accessCoverMesh.transform.IsChildOf(this.transform);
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
        SaveManager saveMgr = FindFirstObjectByType<SaveManager>();
        bool isSprayUnlocked = saveMgr != null && saveMgr.IsToolUnlocked(2);
        if (!isSprayUnlocked) return true;

        SurfacePainting paint = GetComponent<SurfacePainting>();
        return paint == null || paint.isPainted;
    }

    /// <summary>
    /// Dynamically evaluates all repair aspects of the item (F36) and updates currentState accordingly.
    /// Allows the player to complete cleaning, painting, disassembly, internal replacement, and reassembly in any order.
    /// </summary>
    public void EvaluateOverallItemState()
    {
        bool partsDone = AreAllInternalPartsInstalled();
        bool coverOn = IsCoverAttached();
        bool boltsSecured = AreAllBoltsSecured();
        bool cleaned = IsSurfaceCleaned();
        bool painted = IsSurfacePainted();

        if (partsDone && coverOn && boltsSecured && cleaned && painted)
        {
            ChangeState(ItemState.Completed);
            Debug.Log("[State Manager] All repair, surface, and reassembly tasks complete! Item is 100% Completed!");
            return;
        }

        if (!coverOn)
        {
            // Cover is off: either still replacing internal parts or ready to reattach cover
            ChangeState(partsDone ? ItemState.Reassembly : ItemState.InternalRepair);
            return;
        }

        if (!boltsSecured)
        {
            // Cover is on, but bolts are loose or removed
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

        // Cover is on and all bolts are tightened, check remaining tasks
        if (!partsDone)
        {
            ChangeState(ItemState.Disassembly);
        }
        else if (!cleaned)
        {
            ChangeState(ItemState.SurfacePrep);
        }
        else if (!painted)
        {
            ChangeState(ItemState.Finishing);
        }
        else
        {
            ChangeState(ItemState.Completed);
        }
    }
}