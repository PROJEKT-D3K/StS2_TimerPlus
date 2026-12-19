using System.Reflection;
using BaseLib.Config;
using BaseLib.Utils;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using timertest.Config;
using timertest.timertestCode.Game;

namespace timertest.timertestCode;

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "TimerPlus";
    public const string ResPath = $"res://{ModId}";

    public static MegaCrit.Sts2.Core.Logging.Logger Logger { get; } = new(ModId, MegaCrit.Sts2.Core.Logging.LogType.Generic);

    public static void Initialize()
    {
        ModConfigRegistry.Register(ModId, new TimerConfig());
        CustomLocTableManager.Register("timer_ui");
        if (TimerService.ShouldRegisterExtendedSaveData())
        {
            TimerService.Instance.RegisterSaveData();
        }
        else
        {
            Logger.Info("Skipped active-run timer save data registration because a gameplay-affecting BaseLib mod is installed; " +
                        "save-and-quit timing falls back to the native run total while multiplayer packets stay unchanged.");
        }
        TimerService.Instance.AttachToRunEvents();

        Assembly assembly = Assembly.GetExecutingAssembly();
        Harmony harmony = new(ModId);
        harmony.PatchAll(assembly);

        Logger.Info("Floor timer initialized.");
    }
}
