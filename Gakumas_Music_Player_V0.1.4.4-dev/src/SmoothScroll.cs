namespace SCSPMusicPlayer;

// Pure scroll math; the UI timer drives this with actual elapsed milliseconds.
internal static class SmoothScroll
{
    public static double WheelDistance(int delta, int lines, int viewport)
    {
        if (lines == 0) return 0;
        double perNotch = lines < 0 ? Math.Max(1, viewport) : 48.0 * lines;
        return delta / 120.0 * perNotch;
    }
    // Reverse direction immediately rather than finishing an accumulated wheel target.
    public static double WheelTarget(double position, double target, double distance, int maxOffset)
    {
        if (distance == 0) return target;
        if ((target - position) * distance > 0) target = position;
        return Math.Clamp(target - distance, 0, maxOffset);
    }
    public static double Advance(double current, double target, double elapsedMs)
    {
        double remaining = target - current;
        if (Math.Abs(remaining) <= 0.75) return target;
        double fraction = 1.0 - Math.Exp(-Math.Clamp(elapsedMs, 0.0, 50.0) / 42.0);
        double next = current + remaining * fraction;
        return Math.Abs(target - next) <= 0.75 ? target : next;
    }
}
