using System.Diagnostics;

namespace Tols.Storage.SharedTesting.Telemetry;

public sealed class ActivityTestListener : IDisposable
{
    private readonly ActivityListener _listener;

    public ActivityTestListener(Action<string> writeline, string sourceName)
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == sourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStarted = a => writeline($"[Start] {a.DisplayName}"),
            ActivityStopped = a =>
            {
                var tags = string.Join(", ", a.TagObjects.Select(t => $"{t.Key}={t.Value}"));
                writeline($"[Stop]  {a.DisplayName} ({a.Duration.TotalMilliseconds:F1}ms){(tags.Length > 0 ? $": {tags}" : "")}");
                foreach (var evt in a.Events)
                {
                    var evtTags = string.Join(", ", evt.Tags.Select(t => $"{t.Key}={t.Value}")) + "|" + tags;
                    writeline($"[Event] {evt.Name}{(evtTags.Length > 0 ? $": {evtTags}" : "")}");
                }
            },
        };
        ActivitySource.AddActivityListener(_listener);
    }

    public void Dispose() => _listener.Dispose();
}
