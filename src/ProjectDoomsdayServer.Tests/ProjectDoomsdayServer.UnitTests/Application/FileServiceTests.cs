using FluentAssertions;
using NSubstitute;
using ProjectDoomsdayServer.Application.Exceptions;
using ProjectDoomsdayServer.Application.Files.Requests;
using ProjectDoomsdayServer.Application.Files.Services;
using ProjectDoomsdayServer.Application.Interfaces;
using ProjectDoomsdayServer.Application.Ports.Repositories;
using ProjectDoomsdayServer.Application.Ports.Services.TextExtraction;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.UnitTests;

public class FileServiceTests
{
    private const string FileId = "file-1";
    private const string OwnerUserId = "user-1";
    private const string OtherUserId = "user-2";
    private const string StorageKey = "user-1/file-1";
    private const string NotFoundMessage = "File file-1 not found.";
    private const string NoStorageKeyMessage = "File file-1 has no storage key.";
    private const string StaleMetadataKey = "stale";
    private const string KeptMetadataKey = "kept";
    private const string NewMetadataKey = "fresh";
    private const string MetadataValue = "value";

    private readonly IFileRepository _repository = Substitute.For<IFileRepository>();
    private readonly IFileStorage _storage = Substitute.For<IFileStorage>();
    private readonly IFileTextExtractionService _extractionService =
        Substitute.For<IFileTextExtractionService>();
    private readonly FileService _service;

    public FileServiceTests()
    {
        _service = new FileService(_repository, _storage, _extractionService);
    }

    private static File CreateFile(string userId = OwnerUserId, string? storageKey = StorageKey)
    {
        return new()
        {
            Id = FileId,
            UserId = userId,
            StorageKey = storageKey,
            FileName = "a.png",
        };
    }

    private void GivenStoredFile(File? file)
    {
        _repository.GetAsync(FileId, Arg.Any<CancellationToken>()).Returns(file);
    }

    private Task<File> GetAs(string userId)
    {
        return _service.GetAsync(
            new GetFileRequest { Id = FileId, AuthenticatedUserId = userId },
            CancellationToken.None
        );
    }

    private Task<File> UpdateAs(string userId)
    {
        return _service.UpdateAsync(
            new UpdateFileRequest
            {
                Id = FileId,
                FileName = "b.png",
                AuthenticatedUserId = userId,
            },
            CancellationToken.None
        );
    }

    private Task DeleteAs(string userId)
    {
        return _service.DeleteAsync(
            new DeleteFileRequest { Id = FileId, AuthenticatedUserId = userId },
            CancellationToken.None
        );
    }

    private Task<Stream> DownloadAs(string userId)
    {
        return _service.DownloadAsync(
            new DownloadFileRequest { Id = FileId, AuthenticatedUserId = userId },
            CancellationToken.None
        );
    }

    private Task<ExtractionInfo> ExtractAs(string userId, bool force = false)
    {
        return _service.ExtractExpenseInformationAsync(
            new ExtractExpenseImageInfoRequest
            {
                Id = FileId,
                AuthenticatedUserId = userId,
                Force = force,
            },
            CancellationToken.None
        );
    }

    public static TheoryData<string> OperationNames =>
        ["Get", "Update", "Delete", "Download", "Extract"];

    private Task RunOperation(string operationName, string userId)
    {
        return operationName switch
        {
            "Get" => GetAs(userId),
            "Update" => UpdateAs(userId),
            "Delete" => DeleteAs(userId),
            "Download" => DownloadAs(userId),
            _ => ExtractAs(userId),
        };
    }

    [Theory]
    [MemberData(nameof(OperationNames))]
    public async Task Operation_WhenFileMissing_ThrowsNotFoundWithMessage(string operationName)
    {
        // Arrange
        GivenStoredFile(null);

        // Act
        var act = () => RunOperation(operationName, OwnerUserId);

        // Assert
        (await act.Should().ThrowAsync<FileRecordNotFoundException>()).WithMessage(NotFoundMessage);
    }

    [Theory]
    [MemberData(nameof(OperationNames))]
    public async Task Operation_WhenFileOwnedByOtherUser_ThrowsNotFoundWithMessage(
        string operationName
    )
    {
        // Arrange
        GivenStoredFile(CreateFile());

        // Act
        var act = () => RunOperation(operationName, OtherUserId);

        // Assert
        (await act.Should().ThrowAsync<FileRecordNotFoundException>()).WithMessage(NotFoundMessage);
        await _storage.DidNotReceiveWithAnyArgs().OpenReadAsync(default!, default);
        await _storage.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().DeleteAsync(default!, default);
        await _repository.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default);
    }

    [Theory]
    [InlineData("Download")]
    [InlineData("Extract")]
    public async Task Operation_WhenStorageKeyMissing_ThrowsNotFoundWithMessage(
        string operationName
    )
    {
        // Arrange
        GivenStoredFile(CreateFile(storageKey: null));

        // Act
        var act = () => RunOperation(operationName, OwnerUserId);

        // Assert
        (await act.Should().ThrowAsync<FileRecordNotFoundException>()).WithMessage(
            NoStorageKeyMessage
        );
    }

    [Fact]
    public async Task UpdateAsync_ReplacesMetadataInsteadOfMerging()
    {
        // Arrange
        var existing = CreateFile();
        existing.Metadata[StaleMetadataKey] = MetadataValue;
        existing.Metadata[KeptMetadataKey] = "old";
        GivenStoredFile(existing);
        var request = new UpdateFileRequest
        {
            Id = FileId,
            FileName = "b.png",
            AuthenticatedUserId = OwnerUserId,
        };
        request.Metadata[KeptMetadataKey] = MetadataValue;
        request.Metadata[NewMetadataKey] = MetadataValue;

        // Act
        var updated = await _service.UpdateAsync(request, CancellationToken.None);

        // Assert
        updated
            .Metadata.Should()
            .BeEquivalentTo(
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [KeptMetadataKey] = MetadataValue,
                    [NewMetadataKey] = MetadataValue,
                }
            );
        await _repository.Received(1).UpdateAsync(existing, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UpdateFileRequest_DefaultsContentTypeToOctetStream()
    {
        // Arrange & Act
        var request = new UpdateFileRequest
        {
            Id = FileId,
            FileName = "b.png",
            AuthenticatedUserId = OwnerUserId,
        };

        // Assert
        request.ContentType.Should().Be("application/octet-stream");
    }

    [Fact]
    public async Task ExtractExpenseInformationAsync_PassesStoredBytesToExtractionService()
    {
        // Arrange
        byte[] storedBytes = [1, 2, 3, 4, 5];
        byte[]? receivedBytes = null;
        var extraction = new ExtractionInfo { Source = "test" };
        GivenStoredFile(CreateFile());
        _storage
            .OpenReadAsync(StorageKey, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<Stream>(new MemoryStream(storedBytes)));
        _extractionService
            .ExtractExpenseInformationAsync(Arg.Any<MemoryStream>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                receivedBytes = call.Arg<MemoryStream>().ToArray();
                return Task.FromResult(extraction);
            });

        // Act
        var result = await ExtractAs(OwnerUserId);

        // Assert
        result.Should().BeSameAs(extraction);
        receivedBytes.Should().Equal(storedBytes);
    }
}
