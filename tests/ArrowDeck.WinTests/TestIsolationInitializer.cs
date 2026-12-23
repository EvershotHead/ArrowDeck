using System.IO;
using System.Runtime.CompilerServices;

namespace ArrowDeck.WinTests;

internal static class TestIsolationInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var isolated = Path.Combine(Path.GetTempPath(), "arrowdeck-win-tests", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("ARROWDECK_CONFIG_DIR", isolated, EnvironmentVariableTarget.Process);
    }
}
