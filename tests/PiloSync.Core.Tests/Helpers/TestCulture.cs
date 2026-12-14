using System.Globalization;
using System.Runtime.CompilerServices;

namespace PiloSync.Tests;

internal static class TestCulture
{
    [ModuleInitializer]
    internal static void UseJapanese()
    {
        var culture = CultureInfo.GetCultureInfo(Environment.GetEnvironmentVariable("PILOSYNC_TEST_UICULTURE") ?? "ja-JP");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
