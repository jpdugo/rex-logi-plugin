namespace RexKeypad;

// Brings Rex forward with the macOS open-by-bundle-id route: it launches the
// app when it is not running and activates it when it is.
public sealed class WindowActivator(IProcessRunner runner) : IWindowActivator
{
    private const string OpenCommand = "/usr/bin/open";
    private const string BundleId = "com.superlogical.rex";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(3);

    public async Task ActivateAsync()
    {
        var result = await runner.RunAsync(OpenCommand, ["-b", BundleId], Timeout);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"open -b {BundleId} exited with {result.ExitCode}: {result.Detail}");
        }
    }
}
