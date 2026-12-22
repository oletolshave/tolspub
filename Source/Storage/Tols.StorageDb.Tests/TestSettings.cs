//using Microsoft.Testing.Platform.Logging;
namespace Tols.StorageDb.Tests;

public class TestSettings
{
    public readonly static TestSettings Default = new TestSettings();

    public string OpenTelemetryExportUrl => "http://localhost:4317";
}
