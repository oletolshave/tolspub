using Tols.Storage.FileSystem;
using Tols.Storage.Tester.SubCommands;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.CommandLine;
using System.IO.Abstractions;

// --- DI Setup ---
var configuration = new ConfigurationBuilder()
    //.SetBasePath(Directory.GetCurrentDirectory())
    //    //.AddJsonFile("appsettings.json", optional: true)
    .AddEnvironmentVariables()
    //.AddCommandLine(args)
    .Build();

var services = new ServiceCollection();
services.AddSingleton<FileStorageTestService>();
services.AddSingleton<IConfiguration>(configuration);
services.AddSingleton<IFileSystem, FileSystem>();
//services.AddSingleton<ITransactionSynchronizer, TransactionSynchronizer>();
//services.AddSingleton<ITransactionSynchronizer, NoTransactionSynchronization>();

int GetConfigValueWithDefault(string name, int defaultValue)
{
    var configValue = configuration[name];
    if (!string.IsNullOrEmpty(configValue))
    {
        if (int.TryParse(configValue, out var value))
            return value;
    }

    return defaultValue;
}

services.AddLogging(logging =>
{
    logging.ClearProviders();
    logging.AddConsole();
    logging.SetMinimumLevel(LogLevel.Information);
});

Option<DirectoryInfo> pathOption = new("--path")
{
    Description = "Path to file storage location.",
    DefaultValueFactory = _ =>
    {
        var pathConfig = configuration["StoragePath"];
        if (string.IsNullOrEmpty(pathConfig))
            return new DirectoryInfo(Path.GetTempPath());

        return new DirectoryInfo(pathConfig);
    }
};

Option<bool> exactPathOption = new("--exact-path")
{
    Description = "Should the exact path specified in Path be used?",
    DefaultValueFactory = _ => configuration["ExactPath"] == "true"
};


Option<int> threadCountOpt = new("--threads")
{
    Description = "Number of threads in test",
    DefaultValueFactory = _ => GetConfigValueWithDefault("Threads", 10)
};

Option<int> iterationsOption = new("--iterations")
{
    Description = "Number of iterations per thread",
    DefaultValueFactory = _ => GetConfigValueWithDefault("Iterations", 500)
};

Option<string> openTelemetryExportUrl = new("--otel")
{
    Description = "URl to OpenTelemetry export endpoint.",
    DefaultValueFactory = _ => configuration["OpenTelemetryEndpoint"] ?? string.Empty
};

Option<bool> syncronizeOption = new("--sync-transactions")
{
    Description = "Should local transaction syncrhonization be done",
    DefaultValueFactory = _ => false
};

RootCommand rootCommand = new("Test application for storage");
rootCommand.Options.Add(pathOption);
rootCommand.Options.Add(threadCountOpt);
rootCommand.Options.Add(iterationsOption);
rootCommand.Options.Add(openTelemetryExportUrl);
rootCommand.Options.Add(syncronizeOption);
rootCommand.Options.Add(exactPathOption);

rootCommand.SetAction(async (pr, ct) =>
{
    if (pr.GetValue(syncronizeOption))
    {
        services.AddSingleton<ITransactionSynchronizer, TransactionSynchronizer>();
    }
    else
    {
        services.AddSingleton<ITransactionSynchronizer, NoTransactionSynchronization>();
    }

    var provider = services.BuildServiceProvider();

    var path = pr.GetRequiredValue(pathOption);
    var threads = pr.GetValue(threadCountOpt);
    var iterationsPerThread = pr.GetValue(iterationsOption);
    var otel = pr.GetValue(openTelemetryExportUrl);
    var exactPath = pr.GetValue(exactPathOption);

    var service = provider.GetRequiredService<FileStorageTestService>();
    await service.Execute(
        path,
        exactPath,
        threads,
        iterationsPerThread,
        pr.GetValue(openTelemetryExportUrl),
        ct);
});

ParseResult parseResult = rootCommand.Parse(args);
return await parseResult.InvokeAsync();
