using System.Net;
using FluentAssertions;
using ProjectDoomsdayServer.ApiTests.TestSupport;
using ProjectDoomsdayServer.TestSupport;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.ApiTests.Files;

public class FileEdgeCaseTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string StoredFileId = "stored-file-id";

    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public FileEdgeCaseTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.Reset();
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Update_WithEmptyFileName_ReturnsBadRequest()
    {
        // Arrange
        _factory.FileRecords[StoredFileId] = new File
        {
            Id = StoredFileId,
            UserId = TestAuthHandler.DefaultUserId,
            FileName = TestConstants.DefaultTestFileName,
        };
        var update = new File { FileName = string.Empty };

        // Act
        var response = await _client.PutAsJsonAsync(FileRoutes.ById(StoredFileId), update);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("FileName");
    }

    [Fact]
    public async Task Download_FileWithoutFileName_UsesIdAsDownloadName()
    {
        // Arrange
        _factory.FileRecords[StoredFileId] = new File
        {
            Id = StoredFileId,
            UserId = TestAuthHandler.DefaultUserId,
            StorageKey = StoredFileId,
            FileName = null!,
        };

        // Act
        var response = await _client.GetAsync(FileRoutes.Content(StoredFileId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentDisposition!.FileName.Should().Be(StoredFileId);
    }
}
