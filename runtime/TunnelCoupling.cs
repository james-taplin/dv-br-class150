using System;
using System.Reflection;
using HarmonyLib;

namespace DVRTClass150
{
    // Each car end has two tunnel sets, one for each end of the car it may meet.
    // CCL 3.1.12 picks the right one when cars are coupled in play. For cars that
    // are already coupled when they load, as passenger job trains are, it does not
    // look which end it met and switches on both. The wrong set then reaches for
    // the far end of the next car: a black wedge half way down the saloon. This
    // asks CCL's own question in that case too. Only the Class 150's tunnels.
    internal static class TunnelCoupling
    {
        private const string Ours = "dvrt_class150_tunnel_";
        private static FieldInfo tag, otherEnd;

        internal static bool Install(Harmony harmony)
        {
            try
            {
                Type attachment = AccessTools.TypeByName("CCL.Importer.Components.CoupledAttachmentInternal");
                const BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                MethodInfo couple = attachment == null ? null : attachment.GetMethod("SuccessfulCouple", any, null, new[] { typeof(Coupler) }, null);
                tag = attachment == null ? null : attachment.GetField("ConnectionTag", any);
                otherEnd = attachment == null ? null : attachment.GetField("OtherDirection", any);
                if (couple == null || tag == null || otherEnd == null)
                {
                    Main.Logger.Warning("This version of Custom Car Loader joins cars differently. Class 150 tunnels may show wrongly on trains that load already coupled.");
                    return false;
                }
                harmony.Patch(couple, prefix: new HarmonyMethod(typeof(TunnelCoupling), "Prefix"));
                Main.Logger.Log("Class 150 tunnels check which end they meet.");
                return true;
            }
            catch (Exception ex)
            {
                Main.Logger.Error("Class 150 tunnel check is off: " + ex.Message);
                return false;
            }
        }

        // False leaves the set as it was: hidden, and still waiting for its own end.
        private static bool Prefix(object __instance, Coupler other)
        {
            string wanted = tag.GetValue(__instance) as string;
            if (wanted == null || !wanted.StartsWith(Ours, StringComparison.Ordinal) || other == null || other.train == null) return true;
            bool front = otherEnd.GetValue(__instance).ToString() == "Front";
            return other == (front ? other.train.frontCoupler : other.train.rearCoupler);
        }
    }
}
