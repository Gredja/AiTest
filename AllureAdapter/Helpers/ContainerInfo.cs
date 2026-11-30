namespace AllureAdapter.Helpers;

internal class ContainerInfo
{
    public string Uuid { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<string> Children { get; set; } = [];

    // Private sync target — locking the exposed Children list would let outside code
    // deadlock against the container writer (audit 2026-11-29)
    public object Sync { get; } = new();
}
