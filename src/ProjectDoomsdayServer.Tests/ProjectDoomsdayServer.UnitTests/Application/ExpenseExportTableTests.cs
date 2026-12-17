using FluentAssertions;
using ProjectDoomsdayServer.Application.Files.Export.Expense;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.UnitTests;

public class ExpenseExportTableTests
{
    [Fact]
    public void BuildRows_ExpenseWithoutLineItems_EmitsSingleRowWithFallbackLineItemCells()
    {
        // Arrange
        var file = new File { ExtractionInfo = new ExtractionInfo { Expenses = [new Expense()] } };

        // Act
        var rows = ExpenseExportTable.BuildRows(file);

        // Assert
        rows.Should().ContainSingle();
        rows[0].Should().HaveCount(ExpenseExportTable.ColumnHeaders.Count);
    }

    [Fact]
    public void BuildRows_ExpenseWithLineItems_EmitsOneRowPerLineItem()
    {
        // Arrange
        var file = new File
        {
            ExtractionInfo = new ExtractionInfo
            {
                Expenses = [new Expense { LineItems = [new LineItem(), new LineItem()] }],
            },
        };

        // Act
        var rows = ExpenseExportTable.BuildRows(file);

        // Assert
        rows.Should().HaveCount(2);
    }
}
