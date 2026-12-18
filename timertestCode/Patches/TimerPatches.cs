using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.TopBar;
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
            TopBarTimerController.EnsureAttached(__instance);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Failed to attach floor timer UI: {ex}");
        }
    }
}

[HarmonyPatch(typeof(NRunTimer), "RefreshVisibility")]
internal static class NativeTopBarTimerVisibilityPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NRunTimer __instance)
    {
        if (!TopBarTimerController.IsTakeoverActiveFor(__instance))
        {
            return true;
        }

        __instance.Visible = false;
        return false;
    }
}

[HarmonyPatch(typeof(NRunTimer), "OnTimerTimeout")]
internal static class NativeTopBarTimerTickPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NRunTimer __instance)
    {
        return !TopBarTimerController.IsTakeoverActiveFor(__instance);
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
    [HarmonyPrefix]
    private static void Prefix(RunHistory history)
    {
        try
        {
            RunHistoryTimingRegistry.Prepare(history);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Could not prepare floor timing for run history: {ex}");
        }
    }

    [HarmonyPostfix]
    private static void Postfix(NRunHistory __instance, RunHistory history)
    {
        RunHistoryPanel.Attach(__instance, history, RunHistoryTimingRegistry.Get(history)?.Record);
    }
}

[HarmonyPatch(typeof(NMapPointHistoryEntry), nameof(NMapPointHistoryEntry.Create))]
internal static class MapPointHistoryEntryCreatePatch
{
    [HarmonyPostfix]
    private static void Postfix(NMapPointHistoryEntry __result, RunHistory history, int floorNum)
    {
        try
        {
            if (__result == null || history == null)
            {
                return;
            }

            RunHistoryTimingContext? context = RunHistoryTimingRegistry.Get(history);
            if (context == null)
            {
                return;
            }

            long micros = context.Index.TryGetDurationMicros(floorNum, out long recorded)
                ? recorded
                : -1L;
            __result.SetMeta(FloorTimingTooltip.FloorMicrosMetaKey, micros);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Could not attach floor timing metadata to history entry: {ex}");
        }
    }
}

[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.CreateAndShowMapPointHistory))]
internal static class MapPointHistoryHoverTipPatch
{
    [HarmonyPostfix]
    private static void Postfix(Control owner, NMapPointHistoryHoverTip historyHoverTip)
    {
        FloorTimingTooltip.TryAppend(owner, historyHoverTip);
    }
}
