namespace timertest.timertestCode.Timing;

public enum FloorCategory
{
    None,
    Normal,
    Elite,
    Boss,
}

public static class FloorCategoryInfo
{
    public static bool IsCombat(FloorCategory category)
    {
        return category is FloorCategory.Normal or FloorCategory.Elite or FloorCategory.Boss;
    }
}
