using Tols.Storage.FileSystem;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Diagnostics;

namespace Tols.Storage.SharedTesting.Telemetry;

public class TelemetryProvider : IAsyncDisposable
{
    private readonly ServiceProvider _serviceProvider;
    private readonly TracerProvider? _tracerProvider;

    private TelemetryProvider(
        ILoggerFactory loggerFactory,
        ActivitySource activitySource,
        ServiceProvider serviceProvider,
        TracerProvider? tracerProvider)
    {
        LoggerFactory = loggerFactory;
        ActivitySource = activitySource;
        _serviceProvider = serviceProvider;
        _tracerProvider = tracerProvider;
    }

    public ILoggerFactory LoggerFactory { get; }

    public ActivitySource ActivitySource { get; }

    public static TelemetryProvider WithNoLogging()
    {
        var services = new ServiceCollection();

        return new TelemetryProvider(
            NullLoggerFactory.Instance,
            new ActivitySource("UnusedLogging"),
            services.BuildServiceProvider(),
            null);
    }

    public static TelemetryProvider WithOpenTelemetry(
        string grpcExportUri,
        string activitySourceName)
    {
        var services = new ServiceCollection();

        var resourceBuilder = ResourceBuilder
            .CreateDefault()
            .AddService(serviceName: "Tols.Storage.Tests", serviceVersion: "1.0.0");

        services.AddLogging(b => b
            .SetMinimumLevel(LogLevel.Debug)
            .AddOpenTelemetry(o =>
            {
                o.IncludeScopes = true;
                o.SetResourceBuilder(resourceBuilder);
                o.AddProcessor(new ActivityBaggageLogProcessor());
                o.AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(grpcExportUri);
                    o.Protocol = OtlpExportProtocol.Grpc;
                });
            }));

        services.AddOpenTelemetry()
            .WithTracing(b => b
                .AddSource(FileSystemConstants.ActivityName)
                .SetResourceBuilder(resourceBuilder)
                .AddProcessor(new ActivityBaggageTagProcessor())
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(grpcExportUri);
                    o.Protocol = OtlpExportProtocol.Grpc;
                }));

        var serviceProvider = services.BuildServiceProvider();

        var loggerFactory = serviceProvider.GetService<ILoggerFactory>()
          ?? throw new InvalidOperationException("No logger factory");

        var tracerProvider = serviceProvider.GetRequiredService<TracerProvider>();

        return new TelemetryProvider(
            loggerFactory,
            new ActivitySource(activitySourceName),
            serviceProvider,
            tracerProvider);
    }

    public async ValueTask DisposeAsync()
    {
        _tracerProvider?.Dispose();

        await _serviceProvider.DisposeAsync();
    }
}
