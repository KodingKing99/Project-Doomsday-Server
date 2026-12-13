using Amazon.Textract;
using Amazon.Textract.Model;
using FluentAssertions;
using NSubstitute;
using ProjectDoomsdayServer.Infrastructure.Files;

namespace ProjectDoomsdayServer.UnitTests;

public class FileExtractionServiceTests
{
    private static readonly DateTimeOffset _fakeNow = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    private readonly IAmazonTextract _textractClient = Substitute.For<IAmazonTextract>();

    [Fact]
    public async Task ExtractExpenseInformationAsync_CallsTextractWithDocumentAndStampsTime()
    {
        // Arrange
        using var stream = new MemoryStream([1, 2, 3]);
        AnalyzeExpenseRequest? capturedRequest = null;
        _textractClient
            .AnalyzeExpenseAsync(
                Arg.Do<AnalyzeExpenseRequest>(request => capturedRequest = request),
                Arg.Any<CancellationToken>()
            )
            .Returns(new AnalyzeExpenseResponse());
        var service = new FileExtractionService(_textractClient, new FixedTimeProvider(_fakeNow));

        // Act
        var result = await service.ExtractExpenseInformationAsync(stream, CancellationToken.None);

        // Assert
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Document.Bytes.Should().BeSameAs(stream);
        result.ExtractedAtUtc.Should().Be(_fakeNow);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return utcNow;
        }
    }
}
