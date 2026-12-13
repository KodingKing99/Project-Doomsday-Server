using FluentAssertions;
using ProjectDoomsdayServer.Infrastructure.Files;

namespace ProjectDoomsdayServer.UnitTests;

public class LocalFileStorageTests : IDisposable
{
    private const string StorageRoot = "var/storage";
    private const string FileContent = "hello local storage";

    private readonly LocalFileStorage _storage = new();
    private readonly string _userId = $"unit-test-{Guid.NewGuid():N}";

    private string NewKey()
    {
        return $"{_userId}/{Guid.NewGuid():N}";
    }

    private static MemoryStream ContentStream()
    {
        return new(System.Text.Encoding.UTF8.GetBytes(FileContent));
    }

    public void Dispose()
    {
        var userDirectory = Path.Combine(StorageRoot, _userId);
        if (Directory.Exists(userDirectory))
        {
            Directory.Delete(userDirectory, recursive: true);
        }
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task RoundTrip_SaveExistsOpenReadDelete_Works()
    {
        // Arrange
        var key = NewKey();
        await using var content = ContentStream();

        // Act & Assert
        await _storage.SaveAsync(key, content, CancellationToken.None);
        (await _storage.ExistsAsync(key, CancellationToken.None)).Should().BeTrue();

        await using (var readStream = await _storage.OpenReadAsync(key, CancellationToken.None))
        using (var reader = new StreamReader(readStream))
        {
            (await reader.ReadToEndAsync()).Should().Be(FileContent);
        }

        await _storage.DeleteAsync(key, CancellationToken.None);
        (await _storage.ExistsAsync(key, CancellationToken.None)).Should().BeFalse();
    }

    [Fact]
    public async Task OpenReadAsync_Throws_WhenKeyMissing()
    {
        // Arrange
        var key = NewKey();

        // Act & Assert
        await _storage
            .Invoking(storage => storage.OpenReadAsync(key, CancellationToken.None))
            .Should()
            .ThrowAsync<FileNotFoundException>();
    }

    [Fact]
    public async Task DeleteAsync_DoesNotThrow_WhenKeyMissing()
    {
        // Arrange
        var key = NewKey();

        // Act & Assert
        await _storage
            .Invoking(storage => storage.DeleteAsync(key, CancellationToken.None))
            .Should()
            .NotThrowAsync();
    }

    [Fact]
    public async Task GetPresignedUploadUrlAsync_ThrowsNotSupported()
    {
        // Arrange
        var key = NewKey();

        // Act & Assert
        await _storage
            .Invoking(storage => storage.GetPresignedUploadUrlAsync(key, CancellationToken.None))
            .Should()
            .ThrowAsync<NotSupportedException>();
    }
}
