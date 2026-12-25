using System;
using System.Collections.Generic;
using System.Linq;
using DV.HUD;
using DV.Utils;
using HarmonyLib;
using UnityEngine.Rendering;
using UnityEngine;

namespace DVRTClass150
{
    // Inside a cab DV's rain glass samples the second screen grab, taken by the
    // grab pass hack renderer in a SortingGroup at order 9. DH4 raises its glass
    // group to 10 while the camera is inside so the glass draws after that grab.
    // CCL 3.1.12 empties our CabinRenderOrdering list on import, and the Test22
    // CabinRenderOrdering.Start restore never logged in game, so the glass stayed
    // at 0, sampled the previous frame's grab (which already held the glass) and
    // accumulated trails. Drive the order from WindowDropletsGrabPass.Refresh,
    // which DV calls on Awake and on every camera trigger enter/exit.
    [HarmonyPatch(typeof(DV.VFX.WindowDropletsGrabPass), "Refresh")]
    internal static class Class150WindowOrdering
    {
        private const int Outside = 0;
        private const int Inside = 10;
        private static readonly Dictionary<DV.VFX.WindowDropletsGrabPass, SortingGroup[]> Groups =
            new Dictionary<DV.VFX.WindowDropletsGrabPass, SortingGroup[]>();
        private static readonly HashSet<string> Reported = new HashSet<string>();

        private static void Postfix(DV.VFX.WindowDropletsGrabPass __instance)
        {
            try
            {
                if (!__instance) return;
                SortingGroup[] groups;
                if (!Groups.TryGetValue(__instance, out groups))
                {
                    var car = TrainCar.Resolve(__instance.gameObject);
                    if (!car || !car.carLivery || !CompleteUnitRadioSpawn.IsUnitLivery(car.carLivery.id)) return;
                    var found = new List<SortingGroup>();
                    foreach (var window in car.GetComponentsInChildren<DV.Rain.Window>(true))
                    {
                        if (window.visuals == null) continue;
                        foreach (var pane in window.visuals)
                        {
                            if (!pane) continue;
                            var group = pane.GetComponent<SortingGroup>();
                            if (group && !found.Contains(group)) found.Add(group);
                        }
                    }
                    groups = found.ToArray();
                    foreach (var dead in Groups.Keys.Where(k => !k).ToList()) Groups.Remove(dead);
                    Groups[__instance] = groups;
                    Main.Logger.Log(car.carLivery.id + " rain glass ordering bound " + groups.Length
                        + " pane groups to the grab pass trigger (outside " + Outside + ", inside " + Inside + ")");
                }
                bool inside = __instance.trigger && __instance.trigger.IsMainCameraInside;
                int order = inside ? Inside : Outside;
                for (int i = 0; i < groups.Length; i++)
                {
                    if (groups[i] && groups[i].sortingOrder != order) groups[i].sortingOrder = order;
                }
                if (inside)
                {
                    var car = TrainCar.Resolve(__instance.gameObject);
                    string id = car && car.carLivery ? car.carLivery.id : "?";
                    if (Reported.Add(id))
                        Main.Logger.Log(id + " rain glass drawn after the cab grab: " + groups.Length + " pane groups at order " + Inside);
                }
            }
            catch (Exception ex)
            {
                Main.Logger.Error("Class 150 rain glass ordering failed: " + ex);
            }
        }
    }

    // Stock InteriorControlsManager.Start subscribes its gauges whenever the
    // global HUD is visible, even when a different car owns that HUD. Both DMU
    // interiors can load near the player. The old manager then cannot remove
    // the other car's subscriptions on HUD close (observed Test1 exceptions).
    [HarmonyPatch(typeof(InteriorControlsManager), "SubToHUD_Internal")]
    internal static class SelectedCabHudSubscriptions
    {
        private static bool Prefix(InteriorControlsManager __instance)
        {
            var car=__instance.Car;
            if(car==null || car.carLivery==null || !CompleteUnitRadioSpawn.IsUnitLivery(car.carLivery.id)) return true;
            var hud=SingletonBehaviour<HUDInterfacer>.Instance;
            return hud!=null && hud.currentCar==car && hud.controlsManager==__instance && hud.currentHud!=null;
        }
    }

    // One read-only line in the log for each Class 150 whose sounds are set up.
    [HarmonyPatch(typeof(TrainAudio), "SetupForCar")]
    internal static class Class150AudioBindingSummary
    {
        private static void Postfix(TrainAudio __instance, TrainCar trainCar)
        {
            if(trainCar==null || trainCar.carLivery==null || !CompleteUnitRadioSpawn.IsUnitLivery(trainCar.carLivery.id)) return;
            int readers=0, entries=-1;
            foreach(var component in __instance.GetComponentsInChildren<Component>(true))
            {
                if(component==null) continue;
                if(component.GetType().Name=="LayeredAudioPortReader") readers++;
                if(component.GetType().Name=="LayeredAudioSimReadersController")
                {
                    var field=component.GetType().GetField("entries");
                    var array=field==null?null:field.GetValue(component) as System.Array;
                    entries=array==null?-1:array.Length;
                }
            }
            Main.Logger.Log("Class150 audio binding "+trainCar.carLivery.id+": prefab="+__instance.name+", readers="+readers+", controllerEntries="+entries);
        }
    }
}
