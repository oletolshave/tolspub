using Tols.Storage;
using Tols.Storage.FileSystem;
using Tols.Storage.SharedTesting.ConcurrentAgents;
using Tols.Storage.SharedTesting.TestInfrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using OpenTelemetry.Exporter;
using OpenTelemetry.Logs;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using System.Diagnostics;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;

namespace Tols.StorageDb.Tests;

public class StorageDbWriterTests
{
    public const string ActivitySourceName = "StorageDbWriter-Tests";
    private static readonly ActivitySource Source = new(ActivitySourceName, "1.0.0");
    private static readonly FileIdent File = new([], new PathElem("test"));
    private readonly ITestOutputHelper _output;

    public StorageDbWriterTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task ItCanWriteANewFile()
    {
        var sut = NewStorageDbFactory();

        var writer = sut.NewWriter<TestData>(File);

        var error = await writer.Update(existing =>
        {
            return new TestData(17);
        }, TestContext.Current.CancellationToken);

        Assert.Null(error);
    }

    [Fact]
    public async Task ItCanWriteANewFileAndReadItsContents()
    {
        var sut = NewStorageDbFactory();

        var writer = sut.NewWriter<TestData>(File);
        var reader = sut.NewReader<TestData>(File);

        var error = await writer.Update(existing =>
        {
            return new TestData(17);
        }, TestContext.Current.CancellationToken);

        var finalData = await reader.ReadOrThrow(TestContext.Current.CancellationToken);

        Assert.Null(error);
        Assert.Equal(17, finalData?.Data);
    }

    [Fact]
    public async Task ItCanWriteTheSameFileTwice()
    {
        var sut = NewStorageDbFactory();

        var writer = sut.NewWriter<TestData>(File);
        var reader = sut.NewReader<TestData>(File);

        var error1 = await writer.Update(existing =>
        {
            return new TestData(17);
        }, TestContext.Current.CancellationToken);

        var error2 = await writer.Update(existing =>
        {
            return new TestData(18);
        }, TestContext.Current.CancellationToken);

        var finalData = await reader.ReadOrThrow(TestContext.Current.CancellationToken);

        Assert.Null(error1);
        Assert.Null(error2);

        Assert.Equal(18, finalData?.Data);
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    [InlineData(2, 5)]
    [InlineData(5, 10)]
    [InlineData(13, 50)]
    public async Task ItCanExecuteMultipleThreads(
        int threadCount, 
        int iterationsPerThread)
    {
        int randomSeed = 98345634;

        var (loggerFactory, sp) = BuildLogger();

        using var _ = sp;
        // Keep TracerProvider alive — disposing it stops listening
        using var tracerProvider = sp.GetRequiredService<TracerProvider>();

        var logger = loggerFactory.CreateLogger<StorageDbWriterTests>();
        logger.LogInformation("Test log");

        var sut = NewStorageDbFactory(loggerFactory);
        var reader = sut.NewReader<AdvTestData>(File);

        var agents = Enumerable.Range(0, threadCount)
              .Select(i => new StorageDbAgent(
                  new TestAgentControl(
                      Source,
                      randomSeed,
                      i),
                  iterationsPerThread,
                  sut,
                  File
               ))
              .ToArray();


        await using (var runner = new MultiThreadTest(agents.Select(a => a.Control)))
        {
            await runner.Execute(TestContext.Current.CancellationToken);
        }

        var finalData = await reader.ReadOrThrow(TestContext.Current.CancellationToken);

        var totalCount = (finalData?.DataPerThread ?? [])
            .Sum(t => t.Data);

        Assert.Equal(threadCount * iterationsPerThread, totalCount);
    }

    private static StorageDbWriterFactory NewStorageDbFactory(
        ILoggerFactory? loggerFactory = null)
    {
        var effectiveLoggerFactory = loggerFactory ?? NullLoggerFactory.Instance;

        var mockFileSystem = new FileSystem();
        var tempFolder = mockFileSystem.Path.GetTempPath();
        var tempWorkFolder = mockFileSystem.Path.Combine(
            tempFolder,
            "StorageDbWriterTests",
            mockFileSystem.Path.GetRandomFileName());

        mockFileSystem.Directory.CreateDirectory(tempWorkFolder);
        //mockFileSystem.AddDirectory("/files");

        var storage = new FileSystemStorage(
            mockFileSystem,
            effectiveLoggerFactory.CreateLogger<FileSystemStorage>(),
            TimeProvider.System,
            //new TransactionSynchronizer(),
            new NoTransactionSynchronization(),
            tempWorkFolder);

        return new StorageDbWriterFactory(storage, storage, effectiveLoggerFactory);
    }

    private static StorageDbWriterFactory NewStorageDbFactoryMocked()
    {
        var loggerFactory = NullLoggerFactory.Instance;

        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/files");

        var storage = new FileSystemStorage(
            mockFileSystem,
            loggerFactory.CreateLogger<FileSystemStorage>(),
            TimeProvider.System,
            new TransactionSynchronizer(),
            "/files");

        return new StorageDbWriterFactory(storage, storage, loggerFactory);
    }

    private (ILoggerFactory loggerFactory, ServiceProvider sp) BuildLogger()
    {
        var services = new ServiceCollection();

        var resourceBuilder = ResourceBuilder
            .CreateDefault()
            .AddService(serviceName: "Tols.Storage.Tests", serviceVersion: "1.0.0");

        var testSettings = TestSettings.Default;

        services.AddLogging(b => b
            //.SetMinimumLevel(LogLevel.Information)
            .SetMinimumLevel(LogLevel.Debug)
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



internal class StorageDbAgent
{
    private readonly int _iterationsPerThread;
    private readonly IStorageDbWriter<AdvTestData> _writer;

    public StorageDbAgent(
        TestAgentControl control,
        int iterationsPerThread,
        IStorageDbWriterFactory storageDbWriterFactory,
        FileIdent file)
    {
        Control = control;
        _iterationsPerThread = iterationsPerThread;
        control.RegisterInnerExecute(Execute);

        _writer = storageDbWriterFactory.NewWriter<AdvTestData>(file);
    }

    public TestAgentControl Control { get; }

    private async Task Execute(CancellationToken cancellationToken)
    {
        var threadId = Control.Identity;

        for (var i=0; i<_iterationsPerThread; i++)
        {
            await _writer.UpdateOrThrow(td =>
            {
                var newData = UpdateData(td ?? new AdvTestData([]), threadId);

                return newData;
            }, cancellationToken);
        }
    }

    private AdvTestData UpdateData(AdvTestData currentData, int threadId)
    {
        var found = false;

        var updatedData = currentData.DataPerThread.ToList();
        for (var i = 0; i < updatedData.Count; i++)
        {
            var current = updatedData[i];
            if (current.ThreadId != threadId)
                continue;

            current = current with { Data = current.Data + 1 };
            updatedData[i] = current;

            found = true;
            break;
        }

        if (!found)
        {
            updatedData.Add(new TestDataPerThread(threadId, 1));

            updatedData.Sort((d1, d2) => d1.ThreadId.CompareTo(d2.ThreadId));
        }

        return new AdvTestData([.. updatedData]);
    }
}
