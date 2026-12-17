using System.Text;
using FluentAssertions;
using NSubstitute;
using ProjectDoomsdayServer.Application.Files.Requests;
using ProjectDoomsdayServer.Application.Files.Services;
using ProjectDoomsdayServer.Application.Interfaces;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.UnitTests;

public class CsvExportServiceTests
{
    private const string FileId = "file-1";
    private const string UserId = "user-1";
    private const string LeadingCommaVendor = ",Vendor";
    private const string LeadingQuoteVendor = "\"Vendor";
    private const string LeadingNewlineVendor = "\nVendor";
    private const string PlainVendor = "Vendor";

    private readonly IFileService _fileService = Substitute.For<IFileService>();

    private async Task<string> ExportSecondLine(string vendorName)
    {
        var file = new File
        {
            Id = FileId,
            UserId = UserId,
            ExtractionInfo = new ExtractionInfo
            {
                Expenses = [new Expense { VendorName = new ExtractedField { Text = vendorName } }],
            },
        };
        _fileService
            .GetAsync(Arg.Any<GetFileRequest>(), Arg.Any<CancellationToken>())
            .Returns(file);
        var service = new CsvExportService(_fileService);

        var result = await service.ExportFile(
            new ExportFileRequest { FileId = FileId, AuthenticatedUserId = UserId },
            CancellationToken.None
        );

        return Encoding.UTF8.GetString(result.Content);
    }

    [Fact]
    public async Task ExportFile_ReturnsCsvContentTypeAndFileNameFromId()
    {
        // Arrange
        _fileService
            .GetAsync(Arg.Any<GetFileRequest>(), Arg.Any<CancellationToken>())
            .Returns(new File { Id = FileId, UserId = UserId });
        var service = new CsvExportService(_fileService);

        // Act
        var result = await service.ExportFile(
            new ExportFileRequest { FileId = FileId, AuthenticatedUserId = UserId },
            CancellationToken.None
        );

        // Assert
        result.FileName.Should().Be("file-1.csv");
        result.ContentType.Should().Be("text/csv");
    }

    [Theory]
    [InlineData(LeadingCommaVendor, "\",Vendor\"")]
    [InlineData(LeadingQuoteVendor, "\"\"\"Vendor\"")]
    [InlineData(LeadingNewlineVendor, "\"\nVendor\"")]
    [InlineData(PlainVendor, PlainVendor)]
    public async Task ExportFile_QuotesValuesContainingSpecialCharactersAtAnyPosition(
        string vendorName,
        string expectedCell
    )
    {
        // Arrange & Act
        var csv = await ExportSecondLine(vendorName);

        // Assert
        csv.Should().Contain("\r\n" + expectedCell + ",");
    }
}
