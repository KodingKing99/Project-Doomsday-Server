using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using ProjectDoomsdayServer.Application.Exceptions;
using ProjectDoomsdayServer.WebApi.Middleware;

namespace ProjectDoomsdayServer.ApiTests.Middleware;

public class FileNotFoundExceptionHandlerTests
{
    private const string NotFoundMessage = "File abc was not found.";

    private readonly FileNotFoundExceptionHandler _handler = new();

    private static DefaultHttpContext CreateHttpContext()
    {
        return new DefaultHttpContext { Response = { Body = new MemoryStream() } };
    }

    [Fact]
    public async Task TryHandleAsync_FileRecordNotFound_WritesNotFoundProblemDetails()
    {
        // Arrange
        var httpContext = CreateHttpContext();
        var exception = new FileRecordNotFoundException(NotFoundMessage);

        // Act
        var handled = await _handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        // Assert
        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        httpContext.Response.Body.Position = 0;
        using var body = await JsonDocument.ParseAsync(httpContext.Response.Body);
        body.RootElement.GetProperty("status")
            .GetInt32()
            .Should()
            .Be(StatusCodes.Status404NotFound);
        body.RootElement.GetProperty("title").GetString().Should().Be("Not Found");
        body.RootElement.GetProperty("detail").GetString().Should().Be(NotFoundMessage);
    }

    [Fact]
    public async Task TryHandleAsync_OtherException_ReturnsFalseAndLeavesResponseUntouched()
    {
        // Arrange
        var httpContext = CreateHttpContext();
        var exception = new InvalidOperationException("boom");

        // Act
        var handled = await _handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        // Assert
        handled.Should().BeFalse();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status200OK);
        httpContext.Response.Body.Length.Should().Be(0);
    }
}
