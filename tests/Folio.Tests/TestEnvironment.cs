using System.Runtime.CompilerServices;
using Folio.Services;

namespace Folio.Tests;

/// <summary>
/// Assembly-wide test environment. DeviceIdentity resolves through
/// FolioDataPathService.Current, which falls back to the real production
/// root when no dev-root environment variable is set — without this
/// override every store-normalization test would read or write device.id
/// under the real application data directory.
/// </summary>
internal static class TestEnvironment
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        // Code under test writes to the application log. Without a root of its
        // own, a test run fills the user's real Folio.log.
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(
                FolioDataPathService.DevelopmentRootEnvironmentVariable)))
        {
            Environment.SetEnvironmentVariable(
                FolioDataPathService.DevelopmentRootEnvironmentVariable,
                Path.Combine(Path.GetTempPath(), "folio-tests", "data-root"));
        }

        DeviceIdentity.DataRootOverride = Path.Combine(
            Path.GetTempPath(), "deskbox-tests", "device-root");
    }
}
