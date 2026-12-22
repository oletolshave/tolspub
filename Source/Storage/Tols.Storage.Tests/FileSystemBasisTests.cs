using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.ConcurrentAgents;
using Tols.Storage.SharedTesting.Telemetry;
using Tols.Storage.SharedTesting.TestInfrastructure;
using Tols.Storage.Tests.ConcurrentAgents;
using Tols.Storage.Tests.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Diagnostics;

namespace Tols.Storage.Tests;

[Collection(FileSystemCollection.FileSystemCollectionName)]
public class FileSystemBasisTests : BasisStorageTests
{
    public const string ActivitySourceName = "MyApp-Pipeline";

    private static readonly ActivitySource Source = new(ActivitySourceName, "1.0.0");

    private readonly ITestOutputHelper _output;
    private readonly StorageFileSystemGenericTestFixture _testFixture;

    public FileSystemBasisTests(
        ITestOutputHelper output,
        StorageFileSystemGenericTestFixture testFixture)
    {
        output.WriteLine($"TEst output: {DateTimeOffset.Now}");
        _output = output;
        _testFixture = testFixture;
    }

    protected override async Task<IStorageTestHelper> GetTestDataHelper()
    {
        return await _testFixture.GetNewTestArea(useAspireDashboard: true);
    }

    [Fact]
    public async Task ItCanLogSomeTelemtry()
    {
        int threads = 3;

        var (loggerFactory, sp) = BuildLogger();

        using var _ = sp;
        // Keep TracerProvider alive — disposing it stops listening
        using var tracerProvider = sp.GetRequiredService<TracerProvider>();

        var logger = loggerFactory.CreateLogger<FileSystemBasisTests>();

        using (var listener = new ActivityTestListener(str => _output.WriteLine(str), ActivitySourceName))
        {
            for (var i= 0; i < threads; i++)
            {
                using var threadActivity = Source.StartActivity($"Thread-{i}", ActivityKind.Internal, parentContext: default);
                threadActivity?.SetBaggage("identity.id", i.ToString());
                threadActivity?.SetTag("identity.id", i);

                using (var scope = logger.BeginScope(new Dictionary<string, object>
                {
                    ["identity.id"] = i
                }))
                {
                    await DoWork();
                }
            }

            using var activity = Source.StartActivity("ProcessOrder");
            activity?.SetTag("order.id", 17);
            activity?.SetTag("Time", DateTimeOffset.Now);

            activity?.AddEvent(new ActivityEvent("ChunkProcessed", tags: new ActivityTagsCollection
            {
                { "MyTest", "abc" }
            }));
        }

        _output.WriteLine("Trace is done");
    }

    [Theory]
    [InlineData(2, 5)]
    //[InlineData(1, 500)]
    //[InlineData(2, 100)]
    //[InlineData(7, 700)]
    ////[InlineData(11, 1700)]
    //[InlineData(11, 500)]
    //[InlineData(30, 100)]
    public async Task ItCanRunMultipleTransactions(int threadCount, int increase)
    {
        await using var testHelper = await GetTestDataHelper();

        int randomSeed = 98345634;
        int increasePerThread = increase;

        var fileIdent = MakeSimpleIdent("file.txt");
        var cancellationToken = TestContext.Current.CancellationToken;

        ITransactionSynchronizer transactionSynchronizer = new TransactionSynchronizer();
        //ITransactionSynchronizer _transactionSynchronizer = new NoTransactionSynchronization();


    var fileSystem = new System.IO.Abstractions.FileSystem();
        //var fileSystem = new MockFileSystem();
        string tenantId = Guid.NewGuid().ToString();

        string folderPath = fileSystem.Path.Combine(
            fileSystem.Path.GetTempPath(),
            "FileSystemTests",
            tenantId);

        fileSystem.Directory.CreateDirectory(folderPath);

        var loggerFactory = testHelper.GetTelemetryProvider().LoggerFactory;
        var activitySource = testHelper.GetTelemetryProvider().ActivitySource;

        var agents = Enumerable.Range(0, threadCount)
           .Select(i => new FileSystemMetaDataTransactor(
               new TestAgentControl(
                   activitySource,
                   randomSeed,
                   i),
               loggerFactory,
               fileSystem,
               transactionSynchronizer,
               folderPath,
               activitySource,
               fileIdent,
               increasePerThread))
           .ToArray();

        await using var runner = new MultiThreadTest(agents.Select(a => a.Control));

        await agents.First().Initialize(cancellationToken);

        await runner.Execute(cancellationToken);

        //var reader = await testHelper.GetReader(cancellationToken);
        //var result = (await reader.ReadAsync(fileIdent, cancellationToken)).AsT0;

        //var finalCounter = Increaser.ReadCounter(result.Content);

        //Assert.Equal(threads * increasePerThread, finalCounter);
    }

    private async Task DoWork()
    {
        using var activity = Source.StartActivity("Thread step");

        activity?.AddEvent(new ActivityEvent("Some thread event"));
    }

    private (ILoggerFactory loggerFactory, ServiceProvider sp) BuildLogger()
    {
        var services = new ServiceCollection();

        var resourceBuilder = ResourceBuilder
            .CreateDefault()
            .AddService(serviceName: "Tols.Storage.Tests", serviceVersion: "1.0.0");

        var testSettings = TestSettings.Default;

        services.AddLogging(b => b
            .SetMinimumLevel(LogLevel.Information)
            .AddXUnit(_output, o =>
            {
                o.IncludeScopes = true;
            })
            .AddOpenTelemetry(o =>
            {
                o.IncludeScopes = true;
                o.SetResourceBuilder(resourceBuilder);
                o.AddProcessor(new ActivityBaggageLogProcessor());
                o.AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(testSettings.OpenTelemetryExportUrl);
                    o.Protocol = OtlpExportProtocol.Grpc;
                });
            }));

        services.AddOpenTelemetry()
            .WithTracing(b => b
                .AddSource(ActivitySourceName)
                .SetResourceBuilder(resourceBuilder)
                .AddProcessor(new ActivityBaggageTagProcessor())
                .AddOtlpExporter(o =>
                {
                    o.Endpoint = new Uri(testSettings.OpenTelemetryExportUrl);
                    o.Protocol = OtlpExportProtocol.Grpc;
                })
                );

        var sp = services.BuildServiceProvider();

        var loggerFactory = sp.GetService<ILoggerFactory>()
            ?? throw new InvalidOperationException("No logger factory");

        return (loggerFactory, sp);
    }
}
