using System.IO.Abstractions;

namespace Tols.Storage.Tests.TestInfrastructure;

internal class StorageFileSystemTestContext : IAsyncDisposable
{
    private readonly IFileSystem _fileSystem;
    private readonly List<string> _paths = [];

    public StorageFileSystemTestContext(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
    }

    public string GetNewTenantPath()
    {
        string tenantId = Guid.NewGuid().ToString();

        string tempPath = _fileSystem.Path.Combine(
            _fileSystem.Path.GetTempPath(),
            "FileSystemTests",
            tenantId);

        _fileSystem.Directory.CreateDirectory(tempPath);
        _paths.Add(tempPath);

        return tempPath;
    }

    public ValueTask DisposeAsync()
    {
        foreach (var path in _paths)
        {
            try
            {
                _fileSystem.Directory.Delete(path, true);
            }
            catch
            {
                // Ignore exceptions during cleanup
            }
        }

        return ValueTask.CompletedTask;
    }
}
