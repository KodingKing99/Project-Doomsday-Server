using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using ProjectDoomsdayServer.ApiTests.TestSupport;

namespace ProjectDoomsdayServer.ApiTests.Configuration;

public sealed class HealthCheckTests
{
    private const string HttpsPortKey = "https_port";
    private const string HttpsPort = "5001";

    [Fact]
    public async Task Health_ReturnsHealthy()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.ProductionEnvironment,
            new Dictionary<string, string?>(StringComparer.Ordinal)
        );
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(TestConstants.HealthRoute);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be("Healthy");
    }

    [Fact]
    public async Task HttpRequest_WhenHttpsPortConfigured_RedirectsToHttps()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.ProductionEnvironment,
            new Dictionary<string, string?>(StringComparer.Ordinal) { [HttpsPortKey] = HttpsPort }
        );
        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }
        );

        // Act
        var response = await client.GetAsync(TestConstants.HealthRoute);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.TemporaryRedirect);
        response.Headers.Location!.ToString().Should().StartWith($"https://localhost:{HttpsPort}");
    }
}
