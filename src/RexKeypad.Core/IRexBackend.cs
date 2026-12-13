namespace RexKeypad;

// Everything the keys need from Rex. The tiles and the board depend only on
// this, so the real reader and the test fake are interchangeable.
//
// The read reports "Rex is not there" as null. The commands throw on failure;
// the tile that issued one logs it and ends the press.
public interface IRexBackend
{
    // Null when the Rex server cannot be reached or read: every key then
    // shows offline.
    Task<Snapshot?> GetSnapshotAsync();

    // Makes Rex show the window, on its agent waiting for the user when it
    // has one (Space.Attention).
    Task ShowSpaceAsync(Space space);

    // Makes Rex show the agent's window and focus its pane.
    Task FocusAgentAsync(Agent agent);

    // Opens Rex when it is closed and brings it to the front. Callers never
    // await it, so a call that hangs cannot hold up the press queue.
    Task BringWindowForwardAsync();
}
