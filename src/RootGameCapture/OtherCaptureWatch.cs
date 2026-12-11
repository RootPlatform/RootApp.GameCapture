namespace RootGameCapture;

// Another program capturing the same game (OBS Studio's game capture, for one) opens the same keep-alive mutex and asks
// the hook to restart. The hook ignores that while this helper captures, so the other program gets no frames until the
// helper lets go. The hook itself opens the mutex for a moment every few seconds, hence two checks in a row.
internal sealed class OtherCaptureWatch(Func<uint?> keepAliveHandles)
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    public const int ChecksInARow = 2;

    private TimeSpan _next = Interval;
    private int _seen;

    public bool OtherCaptureJoined(TimeSpan elapsed)
    {
        if (elapsed < _next)
        {
            return false;
        }
        _next = elapsed + Interval;
        _seen = keepAliveHandles() > 1 ? _seen + 1 : 0;
        return _seen >= ChecksInARow;
    }
}
