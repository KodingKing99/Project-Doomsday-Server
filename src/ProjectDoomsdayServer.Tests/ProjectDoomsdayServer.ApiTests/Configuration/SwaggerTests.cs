using System.Net;
using System.Text.Json;
using FluentAssertions;
using ProjectDoomsdayServer.ApiTests.TestSupport;

namespace ProjectDoomsdayServer.ApiTests.Configuration;

public sealed class SwaggerTests
{
    private static readonly Dictionary<string, string?> _noSettings = new(StringComparer.Ordinal);

    private static async Task<JsonDocument> GetSwaggerDocument(HttpClient client)
    {
        var response = await client.GetAsync(TestConstants.SwaggerJsonRoute);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
    }

    [Fact]
    public async Task SwaggerDocument_InDevelopment_DescribesApiInfo()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.DevelopmentEnvironment,
            _noSettings
        );
        using var client = factory.CreateClient();

        // Act
        using var document = await GetSwaggerDocument(client);

        // Assert
        var info = document.RootElement.GetProperty("info");
        info.GetProperty("title").GetString().Should().Be("Project Doomsday Server API");
        info.GetProperty("version").GetString().Should().Be("v1");
    }

    [Fact]
    public async Task SwaggerDocument_InDevelopment_DeclaresBearerSecurityScheme()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.DevelopmentEnvironment,
            _noSettings
        );
        using var client = factory.CreateClient();

        // Act
        using var document = await GetSwaggerDocument(client);

        // Assert
        var scheme = document
            .RootElement.GetProperty("components")
            .GetProperty("securitySchemes")
            .GetProperty("Bearer");
        scheme
            .GetProperty("description")
            .GetString()
            .Should()
            .Be("JWT Authorization header using the Bearer scheme.");
        scheme.GetProperty("type").GetString().Should().Be("http");
        scheme.GetProperty("scheme").GetString().Should().Be("bearer");
        scheme.GetProperty("bearerFormat").GetString().Should().Be("JWT");
    }

    [Fact]
    public async Task SwaggerDocument_InDevelopment_RequiresBearerSchemeGlobally()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.DevelopmentEnvironment,
            _noSettings
        );
        using var client = factory.CreateClient();

        // Act
        using var document = await GetSwaggerDocument(client);

        // Assert
        var requirements = document.RootElement.GetProperty("security");
        requirements.GetArrayLength().Should().Be(1);
        requirements[0].GetProperty("Bearer").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task SwaggerUi_InDevelopment_ReturnsOk()
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.DevelopmentEnvironment,
            _noSettings
        );
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(TestConstants.SwaggerUiRoute);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(TestConstants.SwaggerJsonRoute)]
    [InlineData(TestConstants.SwaggerUiRoute)]
    public async Task Swagger_InProduction_ReturnsNotFound(string route)
    {
        // Arrange
        using var factory = new ConfigurableWebApplicationFactory(
            TestConstants.ProductionEnvironment,
            _noSettings
        );
        using var client = factory.CreateClient();

        // Act
        var response = await client.GetAsync(route);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
