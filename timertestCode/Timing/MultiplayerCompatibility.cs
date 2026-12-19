namespace timertest.timertestCode.Timing;

public static class TimerPausePolicy
{
    /// <summary>
    /// Singleplayer pause menus freeze the timer. Multiplayer pause menus are local
    /// only, so the local timer keeps counting like the game's own multiplayer run time.
    /// </summary>
    public static bool ShouldFreeze(int playerCount, bool isPaused)
    {
        return playerCount == 1 && isPaused;
    }
}

public readonly record struct ModSaveImpact(
    bool AffectsGameplay,
    bool DependsOnBaseLib,
    bool MayLoad);

public static class SaveCompatibilityPolicy
{
    /// <summary>
    /// BaseLib only writes extended run fields into serialized packets when a loaded
    /// gameplay-affecting mod depends on BaseLib. Registering our local timer snapshot
    /// in that setup would add bytes that peers without this mod cannot read.
    /// </summary>
    public static bool CanRegisterExtendedSaveData(IEnumerable<ModSaveImpact> mods)
    {
        ArgumentNullException.ThrowIfNull(mods);

        foreach (ModSaveImpact mod in mods)
        {
            if (mod.MayLoad && mod.AffectsGameplay && mod.DependsOnBaseLib)
            {
                return false;
            }
        }

        return true;
    }
}
