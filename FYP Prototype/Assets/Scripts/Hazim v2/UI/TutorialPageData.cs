using System.Collections.Generic;
using UnityEngine;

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
}

/// <summary>
/// Provides ready-to-use default tutorial page presets for Proto_v4, Level 2 Intro,
/// and the Workbench 3D Phone guide so designers can populate and customize in the Inspector.
/// </summary>
public static class TutorialPresetFactory
{
    public static List<TutorialPageEntry> CreateProtoV4Pages()
    {
        return new List<TutorialPageEntry>
        {
            new TutorialPageEntry
            {
                tabLabel = "Goal",
                pageTitle = "Welcome to Second Chance Workshop",
                pageBody =
                    "Complete your Day 1 checklist before the shift timer reaches 00:00:\n\n" +
                    "1. Sort all screwdrivers onto their matching pegboards.\n" +
                    "2. Repair the Electric Box to restore power.\n" +
                    "3. Use the Locker Spawner and assemble the Workshop PC.\n" +
                    "4. Walk out the workshop exit door to finish Day 1!\n\n" +
                    "Press [Start Day] when you are ready to begin."
            },
            new TutorialPageEntry
            {
                tabLabel = "Controls",
                pageTitle = "Controls & Wrist Watch",
                pageBody =
                    "• WASD — Move around the workshop\n" +
                    "• E — Interact / Pick up items & parts\n" +
                    "• Q — Drop held item\n" +
                    "• TAB — Open Wrist Watch (Shift Timer, Tasks, Cash, XP & Eco Metrics)\n" +
                    "• H — Reopen or close this Tutorial anytime\n" +
                    "• ESC — Pause Menu"
            },
            new TutorialPageEntry
            {
                tabLabel = "Sorting",
                pageTitle = "Step 1: Sort the Screwdrivers",
                pageBody =
                    "The workshop is a mess! There are 4 screwdriver types (Type 1–4) and 4 pegboards.\n\n" +
                    "• Look at a loose screwdriver and press [E] to pick it up.\n" +
                    "• Hold [E] on a pile to bulk-scoop multiple tools at once.\n" +
                    "• Aim at the matching pegboard and press [Left-Click] or [E] to place.\n" +
                    "• Each pegboard only accepts its matching screwdriver type."
            },
            new TutorialPageEntry
            {
                tabLabel = "Repair",
                pageTitle = "Steps 2–4: Electric Box, PC & Exit",
                pageBody =
                    "• Electric Box: Collect scattered electrical parts with [E]. Look at the Electric Box and press [E] to enter close-up view, then [Left-Click] to install parts ([E] to exit).\n\n" +
                    "• Workshop PC: Once power is restored, press the Locker Spawner button to spawn PC parts. Install all parts into the PC and close the case.\n\n" +
                    "• Finish Day 1: Once everything is done, the exit door unlocks—walk outside to win!"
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
                pageTitle = "Level 2: Endless Workshop Shift",
                pageBody =
                    "Your workshop is open for business! Survive as many days as you can by meeting the daily rent quota before the shift timer hits 00:00.\n\n" +
                    "1. Visit the PC [E] to accept a Repair Job, buy parts, or unlock Upgrades.\n" +
                    "2. Carry the customer's item [E] to the Workbench and press [E] to repair it.\n" +
                    "3. Carry the repaired item outside and deliver it to the matching color-coded shop (check your Wrist Watch [TAB]).\n\n" +
                    "TIP: Click the Phone on the Workbench anytime for a full repair guide! Press [H] to reopen this notice."
            }
        };
    }

    public static List<TutorialPageEntry> CreateWorkbenchPhonePages()
    {
        return new List<TutorialPageEntry>
        {
            new TutorialPageEntry
            {
                tabLabel = "Basics",
                pageTitle = "1. Workbench Controls",
                pageBody =
                    "• Left-Click Appliance — Pick up to inspect\n" +
                    "• Left-Click Drag — Move appliance on the table\n" +
                    "• Right-Click Drag — Rotate inspected appliance\n" +
                    "• Mouse Scroll — Zoom in / out\n" +
                    "• SPACE — Put down held tool first, then put down appliance\n" +
                    "• E — Exit Workbench View"
            },
            new TutorialPageEntry
            {
                tabLabel = "Unscrew",
                pageTitle = "2. Screwdrivers & Speed Bonus",
                pageBody =
                    "• Click one of the 4 physical Screwdrivers on the desk to pick it up.\n" +
                    "• Match the correct screwdriver type to each bolt and HOLD [Left-Click] to unscrew.\n" +
                    "• Unscrewing starts a Speed Bonus timer—finish removing all bolts and the back cover quickly for bonus Cash & Eco points!\n" +
                    "• Press [SPACE] to return your screwdriver to its dock."
            },
            new TutorialPageEntry
            {
                tabLabel = "Extract",
                pageTitle = "3. Extract & Salvage Parts",
                pageBody =
                    "• With the cover off, click Broken Parts inside the appliance to remove them (damaged parts go to the trash).\n" +
                    "• Need replacement parts? Either buy them on the PC Parts Store, OR spawn Donor Husks from the Locker and extract their working parts.\n" +
                    "• Salvaged parts are stored in the Parts Drawer—press [TAB] while in Workbench View to toggle the drawer."
            },
            new TutorialPageEntry
            {
                tabLabel = "Reassemble",
                pageTitle = "4. Install & Reassemble",
                pageBody =
                    "• Pick up a matching replacement part and move it near the green Ghost Socket to magnetically snap it in.\n" +
                    "• Reattach the back cover onto its ghost outline.\n" +
                    "• Snap all bolts back into place, then equip the matching screwdriver and HOLD [Left-Click] to tighten every bolt."
            },
            new TutorialPageEntry
            {
                tabLabel = "Finish",
                pageTitle = "5. Cleaning & Spray Paint",
                pageBody =
                    "• Cleaning Cloth: Click the cloth on the desk, then scrub across dirty surfaces [Left-Click Drag] until clean.\n\n" +
                    "• Spray Paint Can: Unlocks at Workshop Level 2 (earn XP from deliveries). Click the can and hold [Left-Click] to repaint worn shells."
            },
            new TutorialPageEntry
            {
                tabLabel = "Delivery",
                pageTitle = "6. Upgrades & Street Delivery",
                pageBody =
                    "• Once repaired, press [SPACE] to put the item down and [E] to exit the Workbench.\n" +
                    "• Pick up the repaired item [E] and walk outside to the matching color-coded shop to get paid Cash + XP.\n" +
                    "• Check your active destination and rent quota anytime with [TAB], and spend Cash on PC Upgrades!"
            }
        };
    }
}
