using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class TutorialRowEntry
{
    [Tooltip("Keycap or short badge label (e.g., LMB, SPACE, Hold LMB).")]
    public string keyLabel = "";

    [Tooltip("Concise single-line action description.")]
    public string actionText = "";

    public TutorialRowEntry() { }

    public TutorialRowEntry(string keyLabel, string actionText)
    {
        this.keyLabel = keyLabel;
        this.actionText = actionText;
    }
}

[System.Serializable]
public class TutorialPageEntry
{
    public string pageTitle = "Tutorial";

    [TextArea(4, 10)]
    public string pageBody = "";

    [Tooltip("Optional screenshot or icon displayed on this page. Image object auto-hides when unassigned.")]
    public Sprite pageImage;

    [Tooltip("Optional short label for page tabs or indicators.")]
    public string tabLabel = "";

    [Tooltip("Optional structured [Keycap] Action rows (used by WorkbenchTutorialDevice when rowsContainer is wired).")]
    public List<TutorialRowEntry> keycapRows = new List<TutorialRowEntry>();

    [Tooltip("Optional short footer hint displayed on the left side of the footer (e.g., 'Press [H] to reopen anytime').")]
    public string footerHint = "";
}

/// <summary>
/// Provides ready-to-use default tutorial page presets for Proto_v4, Level 2 Intro,
/// and the Workbench 3D Phone/Tablet guide so designers can populate and customize in the Inspector.
/// </summary>
public static class TutorialPresetFactory
{
    public static List<TutorialPageEntry> CreateProtoV4Pages()
    {
        return new List<TutorialPageEntry>
        {
            new TutorialPageEntry
            {
                tabLabel = "Checklist",
                pageTitle = "Day 1 Checklist",
                pageBody =
                    "<color=#5CFF8A><b>[1]</b></color> Sort all screwdrivers onto matching pegboards\n" +
                    "<color=#5CFF8A><b>[2]</b></color> Repair the Electric Box to restore power\n" +
                    "<color=#5CFF8A><b>[3]</b></color> Spawn parts from Locker & assemble Workshop PC\n" +
                    "<color=#5CFF8A><b>[4]</b></color> Walk out the exit door to finish Day 1"
            },
            new TutorialPageEntry
            {
                tabLabel = "Controls",
                pageTitle = "Controls",
                pageBody =
                    "<color=#5CFF8A><b>[WASD]</b></color> Move    <color=#5CFF8A><b>[E]</b></color> Pick up / Interact\n" +
                    "<color=#5CFF8A><b>[Q]</b></color> Drop held item    <color=#5CFF8A><b>[TAB]</b></color> Wrist Watch (Tasks & Time)\n" +
                    "<color=#5CFF8A><b>[H]</b></color> Toggle this guide    <color=#5CFF8A><b>[ESC]</b></color> Pause Menu"
            },
            new TutorialPageEntry
            {
                tabLabel = "Sorting",
                pageTitle = "Step 1 — Sort Screwdrivers",
                pageBody =
                    "<color=#5CFF8A><b>1. Pick Up</b></color> — Look at a loose screwdriver and press <color=#5CFF8A><b>[E]</b></color>\n" +
                    "<color=#5CFF8A><b>2. Match Color</b></color> — Find the matching colored pegboard\n" +
                    "<color=#5CFF8A><b>3. Place</b></color> — Aim at pegboard and press <color=#5CFF8A><b>[E]</b></color>"
            },
            new TutorialPageEntry
            {
                tabLabel = "Repair",
                pageTitle = "Steps 2–4 — Power, PC & Exit",
                pageBody =
                    "<color=#5CFF8A><b>[2]</b></color> Pick up electrical parts <color=#5CFF8A><b>[E]</b></color> → Enter Electric Box <color=#5CFF8A><b>[E]</b></color> → <color=#5CFF8A><b>[LMB]</b></color> install\n" +
                    "<color=#5CFF8A><b>[3]</b></color> Press Salvage Locker button to spawn PC parts → Install all & close case\n" +
                    "<color=#5CFF8A><b>[4]</b></color> Exit door unlocks automatically — walk outside to finish Day 1"
            }
        };
    }

    public static List<TutorialPageEntry> CreateLevel2IntroPages()
    {
        return new List<TutorialPageEntry>
        {
            new TutorialPageEntry
            {
                tabLabel = "Daily Loop",
                pageTitle = "Day 2 — Workshop Shift",
                pageBody =
                    "<color=#5CFF8A><b>1. Use PC [E]</b></color> — Accept a job, buy parts, or unlock upgrades\n" +
                    "<color=#5CFF8A><b>2. Workbench [E]</b></color> — Carry item to bench & repair it\n" +
                    "<color=#5CFF8A><b>3. Deliver</b></color> — Carry outside to matching colored shop\n\n" +
                    "<color=#A8D4B5>Meet daily rent before time hits 00:00. Click the Workbench Phone anytime for repair controls.</color>",
                footerHint = "Press <color=#5CFF8A><b>[H]</b></color> to reopen anytime"
            }
        };
    }

    public static List<TutorialPageEntry> CreateWorkbenchPhonePages()
    {
        return new List<TutorialPageEntry>
        {
            CreateTabletPage("Controls", "Basics", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("LMB", "Pick up / Drag item on desk"),
                new TutorialRowEntry("RMB Drag", "Rotate inspected item"),
                new TutorialRowEntry("Scroll", "Zoom in / out"),
                new TutorialRowEntry("SPACE", "Put down tool, then item"),
                new TutorialRowEntry("E", "Exit Workbench")
            }),
            CreateTabletPage("Screwdrivers", "Unscrew", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("LMB", "Click matching screwdriver on desk"),
                new TutorialRowEntry("Hold LMB", "Unscrew bolt (starts Speed Bonus)"),
                new TutorialRowEntry("Bonus", "Remove all bolts fast for extra Cash & EP"),
                new TutorialRowEntry("SPACE", "Return screwdriver to dock")
            }),
            CreateTabletPage("Salvage Parts", "Extract", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("LMB", "Click broken part to trash it"),
                new TutorialRowEntry("PC Shop", "Buy new parts on Computer"),
                new TutorialRowEntry("Locker", "Spawn donor husks for free working parts"),
                new TutorialRowEntry("TAB", "Open / close Parts Drawer")
            }),
            CreateTabletPage("Reassemble", "Reassemble", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("Snap", "Move part near green Ghost Socket"),
                new TutorialRowEntry("Cover", "Snap back cover onto outline"),
                new TutorialRowEntry("Bolts", "Snap bolts in, then Hold LMB to tighten")
            }),
            CreateTabletPage("Clean & Paint", "Finish", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("Cloth", "Grab cloth & LMB Drag to scrub dirt"),
                new TutorialRowEntry("Spray Can", "Unlocks at Level 2 (Hold LMB to repaint)")
            }),
            CreateTabletPage("Deliver", "Delivery", new List<TutorialRowEntry>
            {
                new TutorialRowEntry("SPACE", "Put repaired item down on bench"),
                new TutorialRowEntry("E", "Exit Workbench & pick up item"),
                new TutorialRowEntry("TAB", "Check colored destination shop outside")
            })
        };
    }

    private static TutorialPageEntry CreateTabletPage(string title, string tabLabel, List<TutorialRowEntry> rows)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < rows.Count; i++)
        {
            if (i > 0) sb.Append('\n');
            sb.Append("<color=#5CFF8A><b>[");
            sb.Append(rows[i].keyLabel);
            sb.Append("]</b></color> ");
            sb.Append(rows[i].actionText);
        }

        return new TutorialPageEntry
        {
            tabLabel = tabLabel,
            pageTitle = title,
            pageBody = sb.ToString(),
            keycapRows = rows
        };
    }
}
