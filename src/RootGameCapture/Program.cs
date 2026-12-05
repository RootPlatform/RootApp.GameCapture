using RootGameCapture;

if (!CaptureOptions.TryParse(args, out var options, out var error))
{
    Output.Line(Protocol.Failed("usage", error));
    return 2;
}

Output.Log($"RootGameCapture {typeof(CaptureOptions).Assembly.GetName().Version} window=0x{options.Window:X} fps={options.Fps}");

var stop = new CancellationTokenSource();
var stdin = new Thread(() =>
{
    try
    {
        string? line;
        while ((line = Console.In.ReadLine()) != null)
        {
            if (line.Trim() == "stop")
            {
                break;
            }
        }
    }
    catch (IOException) { }
    stop.Cancel();
})
{
    IsBackground = true,
    Name = "stdin",
};
stdin.Start();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.Cancel();
};

using var controller = new CaptureController(options);
return controller.Run(stop.Token);
