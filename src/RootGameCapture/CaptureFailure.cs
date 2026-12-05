namespace RootGameCapture;

internal sealed class CaptureFailure(string reason, string message) : Exception(message)
{
    public string Reason { get; } = reason;
}
