using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using NSubstitute;
using ProjectDoomsdayServer.ApiTests.TestSupport;
using ProjectDoomsdayServer.Application.Files.Requests;
using ProjectDoomsdayServer.Application.Ports.Repositories;
using ProjectDoomsdayServer.TestSupport;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.ApiTests.Configuration;

public sealed class AuthenticationEnabledTests : IDisposable
{
    private const string UserId = "cognito-user-1";
    private const string AccessTokenUse = "access";
    private const string IdTokenUse = "id";
    private const string OtherClientId = "another-client-id";
    private const string TokenUseClaim = "token_use";
    private const string ClientIdClaim = "client_id";

    private readonly TestJwt _jwt = new();
    private readonly IFileRepository _repository = Substitute.For<IFileRepository>();
    private readonly ConfigurableWebApplicationFactory _factory;

    public AuthenticationEnabledTests()
    {
        _repository
            .ListAsync(Arg.Any<ListFileRequest>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<File>>([]));

        _factory = new ConfigurableWebApplicationFactory(
            TestConstants.DevelopmentEnvironment,
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [TestConstants.AuthenticationEnabledKey] = "true",
                [TestConstants.AuthorityKey] = TestConstants.FakeAuthority,
                [TestConstants.AudienceKey] = TestConstants.FakeAudience,
            },
            services =>
            {
                services.AddSingleton(_repository);
                services.Configure<JwtBearerOptions>(
                    JwtBearerDefaults.AuthenticationScheme,
                    options =>
                        options.Configuration = new OpenIdConnectConfiguration
                        {
                            Issuer = TestJwt.Issuer,
                            SigningKeys = { _jwt.SigningKey },
                        }
                );
            }
        );
    }

    public void Dispose()
    {
        _factory.Dispose();
    }

    private JwtBearerOptions GetJwtBearerOptions()
    {
        return _factory
            .Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }

    private static Dictionary<string, object> ValidClaims()
    {
        return new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [JwtRegisteredClaimNames.Sub] = UserId,
            [TokenUseClaim] = AccessTokenUse,
            [ClientIdClaim] = TestConstants.FakeAudience,
        };
    }

    private async Task<HttpResponseMessage> ListFilesWithToken(string? token)
    {
        using var client = _factory.CreateClient();
        if (token is not null)
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                token
            );
        }

        return await client.GetAsync(FileRoutes.List());
    }

    private async Task<AuthenticateResult?> RunTokenValidated(string? tokenUse, string? clientId)
    {
        var options = GetJwtBearerOptions();
        var claims = new List<Claim>();
        if (tokenUse is not null)
        {
            claims.Add(new Claim(TokenUseClaim, tokenUse));
        }

        if (clientId is not null)
        {
            claims.Add(new Claim(ClientIdClaim, clientId));
        }

        var scheme = new AuthenticationScheme(
            JwtBearerDefaults.AuthenticationScheme,
            null,
            typeof(JwtBearerHandler)
        );
        var context = new TokenValidatedContext(new DefaultHttpContext(), scheme, options)
        {
            Principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test")),
        };

        await options.Events.TokenValidated(context);
        return context.Result;
    }

    [Fact]
    public void JwtBearerOptions_AreBoundFromCognitoConfiguration()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var options = GetJwtBearerOptions();

        // Assert
        options.Authority.Should().Be(TestConstants.FakeAuthority);
        options.Audience.Should().Be(TestConstants.FakeAudience);
        options.RequireHttpsMetadata.Should().BeTrue();
        options.MapInboundClaims.Should().BeFalse();
    }

    [Fact]
    public void JwtBearerOptions_HaveExpectedTokenValidationParameters()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var parameters = GetJwtBearerOptions().TokenValidationParameters;

        // Assert
        parameters.ValidateIssuerSigningKey.Should().BeTrue();
        parameters.ValidateIssuer.Should().BeTrue();
        parameters.ValidateAudience.Should().BeFalse();
        parameters.ValidateLifetime.Should().BeTrue();
        parameters.NameClaimType.Should().Be(JwtRegisteredClaimNames.Sub);
    }

    [Fact]
    public async Task OnTokenValidated_AccessTokenForExpectedClient_DoesNotFail()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var result = await RunTokenValidated(AccessTokenUse, TestConstants.FakeAudience);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData(IdTokenUse, TestConstants.FakeAudience, "Only access tokens are accepted.")]
    [InlineData(null, TestConstants.FakeAudience, "Only access tokens are accepted.")]
    [InlineData(AccessTokenUse, OtherClientId, "Token was not issued for this app client.")]
    [InlineData(AccessTokenUse, null, "Token was not issued for this app client.")]
    public async Task OnTokenValidated_InvalidClaims_FailsWithReason(
        string? tokenUse,
        string? clientId,
        string expectedReason
    )
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var result = await RunTokenValidated(tokenUse, clientId);

        // Assert
        result.Should().NotBeNull();
        result!.Succeeded.Should().BeFalse();
        result.Failure!.Message.Should().Be(expectedReason);
    }

    [Fact]
    public async Task ListFiles_WithoutToken_ReturnsUnauthorized()
    {
        // Act
        var response = await ListFilesWithToken(null);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListFiles_WithValidAccessToken_ReturnsOkForTokenSubject()
    {
        // Arrange
        var token = _jwt.Create(ValidClaims());

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        await _repository
            .Received(1)
            .ListAsync(
                Arg.Is<ListFileRequest>(request =>
                    string.Equals(request.AuthenticatedUserId, UserId, StringComparison.Ordinal)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task ListFiles_WithTokenForOtherAudience_ReturnsOk()
    {
        // Arrange
        var claims = ValidClaims();
        claims[JwtRegisteredClaimNames.Aud] = "some-other-audience";
        var token = _jwt.Create(claims);

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ListFiles_WithIdToken_ReturnsUnauthorized()
    {
        // Arrange
        var claims = ValidClaims();
        claims[TokenUseClaim] = IdTokenUse;
        var token = _jwt.Create(claims);

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListFiles_WithTokenFromOtherClient_ReturnsUnauthorized()
    {
        // Arrange
        var claims = ValidClaims();
        claims[ClientIdClaim] = OtherClientId;
        var token = _jwt.Create(claims);

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListFiles_WithExpiredToken_ReturnsUnauthorized()
    {
        // Arrange
        var token = _jwt.Create(ValidClaims(), expires: DateTime.UtcNow.AddMinutes(-5));

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListFiles_WithTokenFromOtherIssuer_ReturnsUnauthorized()
    {
        // Arrange
        var token = _jwt.Create(ValidClaims(), issuer: "https://evil.example.test");

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListFiles_WithTokenSignedByOtherKey_ReturnsUnauthorized()
    {
        // Arrange
        var token = new TestJwt().Create(ValidClaims());

        // Act
        var response = await ListFilesWithToken(token);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
