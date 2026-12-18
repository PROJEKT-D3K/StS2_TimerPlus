using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves.Managers;
using timertest.timertestCode.Game;
using timertest.timertestCode.UI;

namespace timertest.timertestCode.Patches;

[HarmonyPatch(typeof(NRun), "_Ready")]
internal static class NRunReadyPatch
{
    [HarmonyPostfix]
    private static void Postfix(NRun __instance)
    {
        try
        {
            TimerHud.EnsureAttached(__instance);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Failed to attach floor timer HUD: {ex}");
        }
    }
}

[HarmonyPatch(typeof(RunManager), "set_IsPaused")]
internal static class RunManagerPausePatch
{
    [HarmonyPostfix]
    private static void Postfix()
    {
        TimerService.Instance.SyncNow();
    }
}

[HarmonyPatch(typeof(RunState), nameof(RunState.AppendToMapPointHistory))]
internal static class MapPointHistoryPatch
{
    [HarmonyPrefix]
    private static void Prefix(RunState __instance, RoomType initialRoomType)
    {
        TimerService.Instance.OnFloorStarting(__instance, initialRoomType);
    }
}

[HarmonyPatch(typeof(RunHistorySaveManager), nameof(RunHistorySaveManager.SaveHistory))]
internal static class RunHistorySavePatch
{
    [HarmonyPrefix]
    private static void Prefix(RunHistory history)
    {
        TimerService.Instance.OnRunHistorySaving(history);
    }
}

[HarmonyPatch(typeof(NRunHistory), "DisplayRun")]
internal static class RunHistoryDisplayPatch
{
    [HarmonyPostfix]
    private static void Postfix(NRunHistory __instance, RunHistory history)
    {
        RunHistoryPanel.Attach(__instance, history);
    }
}
