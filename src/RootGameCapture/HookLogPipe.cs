using System.IO.Pipes;
using System.Text;

namespace RootGameCapture;

internal sealed class HookLogPipe : IDisposable
{
    private const int BufferSize = 1024;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    public HookLogPipe(uint processId, Action<string> log)
    {
        var name = HookNames.Pipe(processId);
        _loop = Task.Run(() => RunAsync(name, log, _stop.Token));
    }

    private static async Task RunAsync(string name, Action<string> log, CancellationToken token)
    {
        var buffer = new byte[BufferSize];
        var message = new MemoryStream();
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var server = new NamedPipeServerStream(
                    name,
                    PipeDirection.InOut,
                    1,
                    PipeTransmissionMode.Message,
                    PipeOptions.Asynchronous,
                    BufferSize,
                    BufferSize
                );
                await server.WaitForConnectionAsync(token);
                message.SetLength(0);
                while (true)
                {
                    var read = await server.ReadAsync(buffer, token);
                    if (read == 0)
                    {
                        break;
                    }
                    message.Write(buffer, 0, read);
                    if (server.IsMessageComplete)
                    {
                        log(Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length));
                        message.SetLength(0);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (!await Pause(token))
                {
                    return;
                }
            }
        }
    }

    private static async Task<bool> Pause(CancellationToken token)
    {
        try
        {
            await Task.Delay(500, token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(1));
        }
        catch (AggregateException) { }
        _stop.Dispose();
    }
}
