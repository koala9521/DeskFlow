using DeskFlow.Features.Settings;
using DeskFlow.Services;

namespace DeskFlow.Tests;

public class FileSyncServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "DeskFlowTests", Guid.NewGuid().ToString("N"));
    private readonly FileSyncService _service;

    public FileSyncServiceTests()
    {
        _service = new FileSyncService(new ConfigService());
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void ScanDirectory_ReturnsFilesAndDirectories()
    {
        var filePath = Path.Combine(_tempDir, "note.txt");
        var dirPath = Path.Combine(_tempDir, "folder");
        File.WriteAllText(filePath, "hello");
        Directory.CreateDirectory(dirPath);

        var result = _service.ScanDirectory(_tempDir);

        Assert.Contains(filePath, result);
        Assert.Contains(dirPath, result);
    }

    public void Dispose()
    {
        _service.Dispose();
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
