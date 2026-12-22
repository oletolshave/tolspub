using OpenTelemetry;
using OpenTelemetry.Logs;
using System.Diagnostics;

namespace Tols.Storage.SharedTesting.Telemetry;

public class ActivityBaggageLogProcessor : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord record)
    {
        var identityId = Activity.Current?.GetBaggageItem("identity.id");
        if (identityId is null) return;

        record.Attributes = (record.Attributes ?? [])
            .Append(new KeyValuePair<string, object?>("identity.id", identityId))
            .ToList();
    }
}
