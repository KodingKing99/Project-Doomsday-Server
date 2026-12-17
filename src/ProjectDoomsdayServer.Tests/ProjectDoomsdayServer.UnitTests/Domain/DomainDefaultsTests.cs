using FluentAssertions;
using ProjectDoomsdayServer.Domain.Configuration;
using ProjectDoomsdayServer.Domain.Models.Input;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.UnitTests;

public class DomainDefaultsTests
{
    private const string DefaultContentType = "application/octet-stream";

    [Fact]
    public void MongoDbConfig_HasExpectedDefaults()
    {
        // Arrange & Act
        var config = new MongoDbConfig();

        // Assert
        config.ConnectionString.Should().BeEmpty();
        config.DatabaseName.Should().Be("ProjectDoomsday");
    }

    [Fact]
    public void S3Config_DefaultsBucketNameToEmpty()
    {
        // Arrange & Act
        var config = new S3Config();

        // Assert
        config.BucketName.Should().BeEmpty();
    }

    [Fact]
    public void File_DefaultsContentTypeToOctetStream()
    {
        // Arrange & Act
        var file = new File();

        // Assert
        file.ContentType.Should().Be(DefaultContentType);
    }

    [Fact]
    public void CreateFileInput_DefaultsContentTypeToOctetStream()
    {
        // Arrange & Act
        var input = new CreateFileInput();

        // Assert
        input.ContentType.Should().Be(DefaultContentType);
    }

    [Fact]
    public void ExtractedField_DefaultsTextToEmpty()
    {
        // Arrange & Act
        var field = new ExtractedField();

        // Assert
        field.Text.Should().BeEmpty();
    }

    [Fact]
    public void ExtractionInfo_DefaultsRawTextToEmpty()
    {
        // Arrange & Act
        var info = new ExtractionInfo();

        // Assert
        info.RawText.Should().BeEmpty();
    }
}
