using System.Globalization;

namespace timertest.timertestCode.Timing;

public static class DurationFormatter
{
    private const long MicrosPerCentisecond = 10_000;

    public static string FormatDuration(long micros, bool showHundredths)
    {
        long totalCentiseconds = Math.Max(0, micros) / MicrosPerCentisecond;
        return FormatCentiseconds(totalCentiseconds, showHundredths);
    }

    public static string FormatAverage(long totalMicros, int count, bool showHundredths)
    {
        if (count <= 0)
        {
            return Placeholder(showHundredths);
        }

        double averageCentiseconds = Math.Max(0, totalMicros) / (double)count / MicrosPerCentisecond;
        long roundedCentiseconds = (long)Math.Round(averageCentiseconds, MidpointRounding.AwayFromZero);
        return FormatCentiseconds(roundedCentiseconds, showHundredths);
    }

    public static string Placeholder(bool showHundredths)
    {
        return showHundredths ? "--:--.--" : "--:--";
    }

    private static string FormatCentiseconds(long totalCentiseconds, bool showHundredths)
    {
        long safeCentiseconds = Math.Max(0, totalCentiseconds);
        long hours = safeCentiseconds / 360_000;
        long minutes = safeCentiseconds / 6_000 % 60;
        long seconds = safeCentiseconds / 100 % 60;
        long centiseconds = safeCentiseconds % 100;

        string clock = hours > 0
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", hours, minutes, seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", minutes, seconds);

        return showHundredths
            ? string.Format(CultureInfo.InvariantCulture, "{0}.{1:00}", clock, centiseconds)
            : clock;
    }
}
