using Amazon.Extensions.NETCore.Setup;
using Amazon.S3;
using Amazon.Textract;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using ProjectDoomsdayServer.ApiTests.TestSupport;
using ProjectDoomsdayServer.Application.Ports.Services.TextExtraction;
using ProjectDoomsdayServer.Domain.Configuration;
using ProjectDoomsdayServer.Infrastructure.Files;

namespace ProjectDoomsdayServer.ApiTests.Configuration;

public sealed class ProgramConfigurationTests : IDisposable
{
    private const string BucketName = "configured-bucket";
    private const string ConnectionString = "mongodb://configured-host:27017";
    private const string DatabaseName = "ConfiguredDatabase";
    private const string AwsRegion = "eu-west-1";
    private const string AwsProfile = "configured-profile";

    private readonly ConfigurableWebApplicationFactory _factory = new(
        TestConstants.DevelopmentEnvironment,
        new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["S3:BucketName"] = BucketName,
            ["MongoDB:ConnectionString"] = ConnectionString,
            ["MongoDB:DatabaseName"] = DatabaseName,
            ["AWS:Region"] = AwsRegion,
            ["AWS:Profile"] = AwsProfile,
        }
    );

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public void Logging_UsesOnlyConsoleProvider()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var providers = _factory.Services.GetServices<ILoggerProvider>().ToList();

        // Assert
        providers.Should().ContainSingle().Which.Should().BeOfType<ConsoleLoggerProvider>();
    }

    [Fact]
    public void TimeProvider_IsSystemTimeProvider()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var timeProvider = _factory.Services.GetRequiredService<TimeProvider>();

        // Assert
        timeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void TextExtractionService_IsRegisteredAsSingletonFileExtractionService()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var descriptor = _factory.RegisteredServices!.Single(d =>
            d.ServiceType == typeof(IFileTextExtractionService)
        );

        // Assert
        descriptor.ImplementationType.Should().Be<FileExtractionService>();
        descriptor.Lifetime.Should().Be(ServiceLifetime.Singleton);
    }

    [Theory]
    [InlineData(typeof(IAmazonS3))]
    [InlineData(typeof(IAmazonTextract))]
    public void AwsServices_AreRegistered(Type serviceType)
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var isRegistered = _factory.RegisteredServices!.Any(d => d.ServiceType == serviceType);

        // Assert
        isRegistered.Should().BeTrue();
    }

    [Fact]
    public void DefaultAwsOptions_AreBoundFromAwsConfigurationSection()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var awsOptions = _factory.Services.GetRequiredService<AWSOptions>();

        // Assert
        awsOptions.Region!.SystemName.Should().Be(AwsRegion);
        awsOptions.Profile.Should().Be(AwsProfile);
    }

    [Fact]
    public void S3Config_IsBoundFromS3Section()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var config = _factory.Services.GetRequiredService<IOptions<S3Config>>().Value;

        // Assert
        config.BucketName.Should().Be(BucketName);
    }

    [Fact]
    public void MongoDbConfig_IsBoundFromMongoDbSection()
    {
        // Arrange
        _ = _factory.Server;

        // Act
        var config = _factory.Services.GetRequiredService<IOptions<MongoDbConfig>>().Value;

        // Assert
        config.ConnectionString.Should().Be(ConnectionString);
        config.DatabaseName.Should().Be(DatabaseName);
    }
}
