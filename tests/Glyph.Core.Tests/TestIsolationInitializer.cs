using System.Runtime.CompilerServices;

namespace Glyph.Core.Tests;

internal static class TestIsolationInitializer
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // Keep unit test logs/config side effects out of the real %APPDATA%\ArrowDeck directory.
        var isolated = Path.Combine(Path.GetTempPath(), "arrowdeck-unit-tests", Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("ARROWDECK_CONFIG_DIR", isolated, EnvironmentVariableTarget.Process);
    }
}
