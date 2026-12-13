using System.Security.Claims;
using FluentAssertions;
using ProjectDoomsdayServer.WebApi.Authentication;

namespace ProjectDoomsdayServer.UnitTests.WebApi;

public class CognitoAccessTokenValidatorTests
{
    private const string ExpectedClientId = "expected-client";
    private const string OtherClientId = "other-client";
    private const string TokenUseClaim = "token_use";
    private const string ClientIdClaim = "client_id";
    private const string AccessTokenUse = "access";
    private const string IdTokenUse = "id";

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims)
    {
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public void GetFailureReason_AccessTokenWithMatchingClient_ReturnsNull()
    {
        // Arrange
        var principal = CreatePrincipal(
            new Claim(TokenUseClaim, AccessTokenUse),
            new Claim(ClientIdClaim, ExpectedClientId)
        );

        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(
            principal,
            ExpectedClientId
        );

        // Assert
        failureReason.Should().BeNull();
    }

    [Fact]
    public void GetFailureReason_IdToken_ReturnsNotAccessTokenFailure()
    {
        // Arrange
        var principal = CreatePrincipal(
            new Claim(TokenUseClaim, IdTokenUse),
            new Claim(ClientIdClaim, ExpectedClientId)
        );

        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(
            principal,
            ExpectedClientId
        );

        // Assert
        failureReason.Should().Be(CognitoAccessTokenValidator.NotAccessTokenFailure);
    }

    [Fact]
    public void GetFailureReason_MissingTokenUse_ReturnsNotAccessTokenFailure()
    {
        // Arrange
        var principal = CreatePrincipal(new Claim(ClientIdClaim, ExpectedClientId));

        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(
            principal,
            ExpectedClientId
        );

        // Assert
        failureReason.Should().Be(CognitoAccessTokenValidator.NotAccessTokenFailure);
    }

    [Fact]
    public void GetFailureReason_NullPrincipal_ReturnsNotAccessTokenFailure()
    {
        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(null, ExpectedClientId);

        // Assert
        failureReason.Should().Be(CognitoAccessTokenValidator.NotAccessTokenFailure);
    }

    [Fact]
    public void GetFailureReason_MismatchedClientId_ReturnsWrongClientFailure()
    {
        // Arrange
        var principal = CreatePrincipal(
            new Claim(TokenUseClaim, AccessTokenUse),
            new Claim(ClientIdClaim, OtherClientId)
        );

        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(
            principal,
            ExpectedClientId
        );

        // Assert
        failureReason.Should().Be(CognitoAccessTokenValidator.WrongClientFailure);
    }

    [Fact]
    public void GetFailureReason_MissingClientId_ReturnsWrongClientFailure()
    {
        // Arrange
        var principal = CreatePrincipal(new Claim(TokenUseClaim, AccessTokenUse));

        // Act
        var failureReason = CognitoAccessTokenValidator.GetFailureReason(
            principal,
            ExpectedClientId
        );

        // Assert
        failureReason.Should().Be(CognitoAccessTokenValidator.WrongClientFailure);
    }
}
