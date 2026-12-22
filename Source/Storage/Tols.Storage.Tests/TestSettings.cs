namespace Tols.Storage.Tests;

public class TestSettings
{
    public readonly static TestSettings Default = new TestSettings();

    public string OpenTelemetryExportUrl => "http://localhost:4317";
}
