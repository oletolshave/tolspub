using OpenTelemetry;
using System.Diagnostics;

namespace Tols.Storage.SharedTesting.Telemetry;

public class ActivityBaggageTagProcessor : BaseProcessor<Activity>
{
    public override void OnStart(Activity activity)
    {
        var identityId = activity.GetBaggageItem("identity.id");
        if (identityId is not null)
            activity.SetTag("identity.id", identityId);
    }
}