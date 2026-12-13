using System.Net;
using FluentAssertions;
using ProjectDoomsdayServer.ApiTests.TestSupport;
using ProjectDoomsdayServer.Application.Files.Results;
using ProjectDoomsdayServer.TestSupport;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.ApiTests.Files;

public class FileDownloadTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string PdfContentType = "application/pdf";
    private const string ReportFileName = "report.pdf";

    private readonly CustomWebApplicationFactory _factory;
    private readonly HttpClient _client;

    public FileDownloadTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _factory.Reset();
        _client = factory.CreateClient();
    }

    private async Task<File> CreateTestFile(
        string fileName = TestConstants.DefaultTestFileName,
        string contentType = TestConstants.PlainTextContentType,
        long sizeBytes = 100
    )
    {
        var record = new File
        {
            FileName = fileName,
            ContentType = contentType,
            SizeBytes = sizeBytes,
        };
        var response = await _client.PostAsJsonAsync(FileRoutes.Base, record);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CreateFileResult>();
        return result!.File;
    }

    [Fact]
    public async Task Download_ExistingFile_ReturnsFileStream()
    {
        // Arrange
        var record = await CreateTestFile();

        // Act
        var response = await _client.GetAsync(FileRoutes.Content(record.Id!));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Download_ExistingFile_HasCorrectContentType()
    {
        // Arrange
        var record = await CreateTestFile("document.pdf", PdfContentType);

        // Act
        var response = await _client.GetAsync(FileRoutes.Content(record.Id!));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be(PdfContentType);
    }

    [Fact]
    public async Task Download_ExistingFile_HasCorrectFileName()
    {
        // Arrange
        var record = await CreateTestFile(ReportFileName, PdfContentType);

        // Act
        var response = await _client.GetAsync(FileRoutes.Content(record.Id!));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var contentDisposition = response.Content.Headers.ContentDisposition;
        contentDisposition.Should().NotBeNull();
        contentDisposition!.FileName.Should().Contain(ReportFileName);
    }

    [Fact]
    public async Task Download_NonExistingFile_Returns404()
    {
        // Arrange
        var randomId = Guid.NewGuid().ToString("N");

        // Act
        var response = await _client.GetAsync(FileRoutes.Content(randomId));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Download_FileOwnedByOtherUser_Returns404()
    {
        // Arrange
        var ownerClient = _factory.CreateClientAs(TestConstants.UserA);
        var otherClient = _factory.CreateClientAs(TestConstants.UserB);
        var createResponse = await ownerClient.PostAsJsonAsync(
            FileRoutes.Base,
            new File { FileName = TestConstants.DefaultTestFileName }
        );
        var createResult = await createResponse.Content.ReadFromJsonAsync<CreateFileResult>();

        // Act
        var response = await otherClient.GetAsync(FileRoutes.Content(createResult!.File.Id!));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Download_FileWithoutStorageKey_Returns404()
    {
        // Arrange
        var client = _factory.CreateClientAs(TestConstants.UserA);
        var record = new File
        {
            Id = Guid.NewGuid().ToString("N"),
            UserId = TestConstants.UserA,
            StorageKey = null,
            FileName = TestConstants.DefaultTestFileName,
        };
        _factory.FileRecords[record.Id] = record;

        // Act
        var response = await client.GetAsync(FileRoutes.Content(record.Id));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
