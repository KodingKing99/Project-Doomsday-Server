using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using ProjectDoomsdayServer.Domain.Configuration;
using ProjectDoomsdayServer.Infrastructure;

namespace ProjectDoomsdayServer.UnitTests;

public class InfrastructureServiceCollectionExtensionsTests
{
    private const string ConnectionString = "mongodb://localhost:27017";

    [Fact]
    public void AddInfrastructureServices_RegistersMongoClient()
    {
        // Arrange
        var services = new ServiceCollection();
        services.AddSingleton(
            Options.Create(new MongoDbConfig { ConnectionString = ConnectionString })
        );
        services.AddInfrastructureServices();
        using var provider = services.BuildServiceProvider();

        // Act
        var client = provider.GetRequiredService<IMongoClient>();

        // Assert
        client.Should().BeOfType<MongoClient>();
    }
}
