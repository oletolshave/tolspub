using Tols.Storage.SharedTesting.ConcurrentAgents;
using Microsoft.Extensions.Logging;

namespace Tols.Storage.Tests.ConcurrentAgents;

public record NewFileContent(NewFileContentThreadData[] threads);

public record NewFileContentThreadData(int threadId);

public class NewFileCreator
{
    private readonly TestAgentControl _control;
    private readonly IStorageTestHelper _testHelper;
    private readonly FileIdent _fileIdent;

    public NewFileCreator(
        TestAgentControl control,
        IStorageTestHelper testHelper,
        FileIdent fileIdent)
    {
        _control = control;
        _testHelper = testHelper;
        _fileIdent = fileIdent;
        control.RegisterInnerExecute(Execute);
    }

    public TestAgentControl Control => _control;

    public bool? Winner { get; private set; }

    private async Task Execute(CancellationToken cancellationToken)
    {
        var source = _testHelper.GetTelemetryProvider().ActivitySource;

        using var activity = source.StartActivity("NewFileCreator");

        var logger = _testHelper.GetTelemetryProvider()
            .LoggerFactory.CreateLogger<NewFileCreator>();

        var reader = await _testHelper.GetReader(cancellationToken);
        var writer = await _testHelper.GetWriter(cancellationToken);

        var data = new byte[1];
        data[0] = (byte) _control.Identity;

        var result = await writer.CreateNewFileAsync(_fileIdent, data, cancellationToken);
        if (result.IsT0)
        {
            logger.LogInformation("Thread {Thread} won the race.", _control.Identity);
            Winner = true;
            // I won the race
            return;
        }

        logger.LogInformation("Thread {Thread} lost the race.", _control.Identity);
        Winner = false;
    }
}
