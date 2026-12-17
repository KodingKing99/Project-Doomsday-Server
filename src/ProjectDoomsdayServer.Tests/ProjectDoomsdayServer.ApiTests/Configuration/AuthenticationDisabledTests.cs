using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using ProjectDoomsdayServer.ApiTests.TestSupport;

namespace ProjectDoomsdayServer.ApiTests.Configuration;

public sealed class AuthenticationDisabledTests : IDisposable
{
    private readonly ConfigurableWebApplicationFactory _factory = new(
        TestConstants.DevelopmentEnvironment,
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [TestConstants.AuthenticationEnabledKey] = "false",
        }
    );

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public async Task Startup_WhenAuthenticationDisabled_RegistersNoAuthenticationSchemes()
    {
        // Arrange
        _ = _factory.Server;
        var schemeProvider = _factory.Services.GetService<IAuthenticationSchemeProvider>();

        // Act
        var schemes = schemeProvider is null ? [] : await schemeProvider.GetAllSchemesAsync();

        // Assert
        schemes.Should().BeEmpty();
    }

    [Fact]
    public async Task Health_WhenAuthenticationDisabled_ReturnsOk()
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        var response = await client.GetAsync(TestConstants.HealthRoute);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
