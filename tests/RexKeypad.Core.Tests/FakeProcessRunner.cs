namespace RexKeypad.Tests;

// Answers each run from a queue of prepared results and records what it was
// asked, so no process starts.
sealed class FakeProcessRunner : IProcessRunner
{
    public sealed record Call(string Path, IReadOnlyList<string> Arguments, TimeSpan Timeout);

    private readonly Queue<Func<ProcessResult>> replies = new();

    public List<Call> Calls { get; } = [];

    public FakeProcessRunner Reply(int exitCode, string output, string error = "")
    {
        replies.Enqueue(() => new ProcessResult(exitCode, output, error));
        return this;
    }

    public FakeProcessRunner Throw(Exception exception)
    {
        replies.Enqueue(() => throw exception);
        return this;
    }

    public Task<ProcessResult> RunAsync(string path, IReadOnlyList<string> arguments, TimeSpan timeout)
    {
        Calls.Add(new Call(path, arguments.ToList(), timeout));
        try
        {
            return Task.FromResult(replies.Dequeue()());
        }
        catch (Exception e)
        {
            return Task.FromException<ProcessResult>(e);
        }
    }
}
