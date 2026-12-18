using MegaCrit.Sts2.Core.Rooms;

namespace timertest.timertestCode.Timing;

public static class FloorClassifier
{
    public static FloorCategory Classify(RoomType roomType)
    {
        return roomType switch
        {
            RoomType.Monster => FloorCategory.Normal,
            RoomType.Elite => FloorCategory.Elite,
            RoomType.Boss => FloorCategory.Boss,
            _ => FloorCategory.None,
        };
    }
}
