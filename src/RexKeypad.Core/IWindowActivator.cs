namespace RexKeypad;

// Opens Rex when it is closed and brings it to the front. The route
// (the macOS open command today) stays behind this, so changing it never
// touches the keys.
public interface IWindowActivator
{
    Task ActivateAsync();
}
