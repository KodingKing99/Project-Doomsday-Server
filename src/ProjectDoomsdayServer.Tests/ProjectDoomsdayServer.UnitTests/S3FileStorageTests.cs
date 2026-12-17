using System.Net;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;
using ProjectDoomsdayServer.Domain.Configuration;
using ProjectDoomsdayServer.Infrastructure.Files;

namespace ProjectDoomsdayServer.UnitTests;

public class S3FileStorageTests
{
    private const string BucketName = "test-bucket";
    private const string StorageKey = "user-1/file-1";

    private readonly IAmazonS3 _s3Client = Substitute.For<IAmazonS3>();
    private readonly S3FileStorage _storage;

    public S3FileStorageTests()
    {
        _storage = new S3FileStorage(
            _s3Client,
            Options.Create(new S3Config { BucketName = BucketName })
        );
    }

    [Fact]
    public async Task ExistsAsync_ReturnsTrue_WhenMetadataCallSucceeds()
    {
        // Arrange
        _s3Client
            .GetObjectMetadataAsync(BucketName, StorageKey, Arg.Any<CancellationToken>())
            .Returns(new GetObjectMetadataResponse());

        // Act
        var exists = await _storage.ExistsAsync(StorageKey, CancellationToken.None);

        // Assert
        exists.Should().BeTrue();
    }

    [Fact]
    public async Task ExistsAsync_ReturnsFalse_WhenS3ReturnsNotFound()
    {
        // Arrange
        _s3Client
            .GetObjectMetadataAsync(BucketName, StorageKey, Arg.Any<CancellationToken>())
            .Returns<GetObjectMetadataResponse>(_ =>
                throw new AmazonS3Exception(
                    "missing",
                    ErrorType.Sender,
                    "NotFound",
                    "request-1",
                    HttpStatusCode.NotFound
                )
            );

        // Act
        var exists = await _storage.ExistsAsync(StorageKey, CancellationToken.None);

        // Assert
        exists.Should().BeFalse();
    }

    [Fact]
    public async Task ExistsAsync_Propagates_WhenS3ReturnsNonNotFoundError()
    {
        // Arrange
        _s3Client
            .GetObjectMetadataAsync(BucketName, StorageKey, Arg.Any<CancellationToken>())
            .Returns<GetObjectMetadataResponse>(_ =>
                throw new AmazonS3Exception(
                    "denied",
                    ErrorType.Sender,
                    "Forbidden",
                    "request-2",
                    HttpStatusCode.Forbidden
                )
            );

        // Act
        var act = () => _storage.ExistsAsync(StorageKey, CancellationToken.None);

        // Assert
        await act.Should()
            .ThrowAsync<AmazonS3Exception>()
            .Where(exception => exception.StatusCode == HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SaveAsync_PassesBucketKeyAndStreamToPutObject()
    {
        // Arrange
        using var content = new MemoryStream([1, 2, 3]);
        PutObjectRequest? capturedRequest = null;
        _s3Client
            .PutObjectAsync(
                Arg.Do<PutObjectRequest>(request => capturedRequest = request),
                Arg.Any<CancellationToken>()
            )
            .Returns(new PutObjectResponse());

        // Act
        await _storage.SaveAsync(StorageKey, content, CancellationToken.None);

        // Assert
        capturedRequest.Should().NotBeNull();
        capturedRequest!.BucketName.Should().Be(BucketName);
        capturedRequest.Key.Should().Be(StorageKey);
        capturedRequest.InputStream.Should().BeSameAs(content);
    }

    private const string PresignedPath = "/test-bucket/user-1/file-1";

    private void ConfigureServiceUrl(string serviceUrl)
    {
        _s3Client.Config.Returns(new AmazonS3Config { ServiceURL = serviceUrl });
        _s3Client
            .GetPreSignedURLAsync(Arg.Any<GetPreSignedUrlRequest>())
            .Returns(call =>
            {
                var request = call.Arg<GetPreSignedUrlRequest>();
                var scheme = request.Protocol == Protocol.HTTP ? "http" : "https";
                return Task.FromResult($"{scheme}://host{PresignedPath}");
            });
    }

    [Fact]
    public async Task GetPresignedUploadUrlAsync_Throws_WhenTokenAlreadyCancelled()
    {
        // Arrange
        ConfigureServiceUrl("http://localhost:9000");
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act
        var act = () =>
            _storage.GetPresignedUploadUrlAsync(StorageKey, cancellationTokenSource.Token);

        // Assert
        await act.Should().ThrowAsync<OperationCanceledException>();
        await _s3Client.DidNotReceive().GetPreSignedURLAsync(Arg.Any<GetPreSignedUrlRequest>());
    }

    [Theory]
    [InlineData("http://localhost:9000", Protocol.HTTP)]
    [InlineData("HTTP://localhost:9000", Protocol.HTTP)]
    [InlineData("https://s3.amazonaws.com", Protocol.HTTPS)]
    public async Task GetPresignedUploadUrlAsync_UsesProtocolMatchingServiceUrlScheme(
        string serviceUrl,
        Protocol expectedProtocol
    )
    {
        // Arrange
        ConfigureServiceUrl(serviceUrl);

        // Act
        await _storage.GetPresignedUploadUrlAsync(StorageKey, CancellationToken.None);

        // Assert
        await _s3Client
            .Received(1)
            .GetPreSignedURLAsync(
                Arg.Is<GetPreSignedUrlRequest>(request =>
                    request.Protocol == expectedProtocol
                    && request.BucketName == BucketName
                    && request.Key == StorageKey
                    && request.Verb == HttpVerb.PUT
                )
            );
    }

    [Fact]
    public async Task GetPresignedUploadUrlAsync_UsesHttps_WhenServiceUrlIsNull()
    {
        // Arrange
        _s3Client.Config.Returns(new AmazonS3Config());
        _s3Client
            .GetPreSignedURLAsync(Arg.Any<GetPreSignedUrlRequest>())
            .Returns(Task.FromResult("https://host/path"));

        // Act
        await _storage.GetPresignedUploadUrlAsync(StorageKey, CancellationToken.None);

        // Assert
        await _s3Client
            .Received(1)
            .GetPreSignedURLAsync(
                Arg.Is<GetPreSignedUrlRequest>(request => request.Protocol == Protocol.HTTPS)
            );
    }
}
