using System.Security.Claims;
using FluentAssertions;
using ProjectDoomsdayServer.WebApi.Extensions;

namespace ProjectDoomsdayServer.UnitTests.WebApi;

public class ClaimsPrincipalExtensionsTests
{
    private const string SubClaim = "sub";
    private const string UserId = "user-123";
    private const string WhitespaceUserId = "   ";

    private static ClaimsPrincipal CreatePrincipal(params Claim[] claims)
    {
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public void GetUserId_NoSubClaim_Throws()
    {
        // Arrange
        var principal = CreatePrincipal();

        // Act & Assert
        var act = () => principal.GetUserId();
        act.Should()
            .Throw<InvalidOperationException>()
            .WithMessage(
                "Authenticated principal has no 'sub' claim. Check the authentication scheme configuration."
            );
    }

    [Fact]
    public void GetUserId_WhitespaceSubClaim_Throws()
    {
        // Arrange
        var principal = CreatePrincipal(new Claim(SubClaim, WhitespaceUserId));

        // Act & Assert
        var act = () => principal.GetUserId();
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void GetUserId_ValidSubClaim_ReturnsUserId()
    {
        // Arrange
        var principal = CreatePrincipal(new Claim(SubClaim, UserId));

        // Act
        var userId = principal.GetUserId();

        // Assert
        userId.Should().Be(UserId);
    }
}
