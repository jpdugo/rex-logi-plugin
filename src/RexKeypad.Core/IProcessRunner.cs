namespace RexKeypad;

public sealed record ProcessResult(int ExitCode, string Output, string Error)
{
    // What to show for a failed run: the error output, or the standard output
    // when the program wrote its complaint there.
    public string Detail => string.IsNullOrWhiteSpace(Error) ? Output.Trim() : Error.Trim();
}

// Runs one program and waits for it, so the code that talks to the Rex command
// never starts a process itself and tests can swap in a fake.
public interface IProcessRunner
{
    // Each argument reaches the program as its own argument; nothing goes
    // through a shell. Throws TimeoutException, after killing the process, when it
    // runs past the time limit.
    Task<ProcessResult> RunAsync(string path, IReadOnlyList<string> arguments, TimeSpan timeout);
}
