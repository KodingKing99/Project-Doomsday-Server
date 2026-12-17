using System.Globalization;
using Amazon.Textract.Model;
using FluentAssertions;
using ProjectDoomsdayServer.Infrastructure.Files;

namespace ProjectDoomsdayServer.UnitTests;

public class TextractExpenseMapperTests
{
    private const string OtherFieldText = "x";
    private const string ReceiptDateType = "INVOICE_RECEIPT_DATE";
    private const string UnparseableDateText = "not a date";

    private static readonly DateTimeOffset _extractedAt = new(2026, 9, 23, 17, 0, 0, TimeSpan.Zero);

    private static Domain.Models.TextExtraction.Expense MapSingleExpense()
    {
        return TextractExpenseMapper
            .Map(McDonaldsReceiptResponse.Create(), _extractedAt)
            .Expenses.Single();
    }

    private static Domain.Models.TextExtraction.ExtractedField MapSingleSummaryField(
        ExpenseField field
    )
    {
        var response = new AnalyzeExpenseResponse
        {
            ExpenseDocuments = [new ExpenseDocument { ExpenseIndex = 1, SummaryFields = [field] }],
        };
        return TextractExpenseMapper
            .Map(response, _extractedAt)
            .Expenses.Single()
            .SummaryFields.Single();
    }

    private static Domain.Models.TextExtraction.DateField MapReceiptDate(string? text)
    {
        var response = new AnalyzeExpenseResponse
        {
            ExpenseDocuments =
            [
                new ExpenseDocument
                {
                    ExpenseIndex = 1,
                    SummaryFields =
                    [
                        new ExpenseField
                        {
                            Type = new ExpenseType { Text = ReceiptDateType },
                            ValueDetection = new ExpenseDetection { Text = text },
                        },
                    ],
                },
            ],
        };
        return TextractExpenseMapper.Map(response, _extractedAt).Expenses.Single().ReceiptDate!;
    }

    [Fact]
    public void Map_SetsSourceAndTimestamp()
    {
        // Arrange
        var response = McDonaldsReceiptResponse.Create();

        // Act
        var result = TextractExpenseMapper.Map(response, _extractedAt);

        // Assert
        result.Source.Should().Be("AwsTextract.AnalyzeExpense");
        result.ExtractedAtUtc.Should().Be(_extractedAt);
    }

    [Fact]
    public void Map_MapsAmountsWithRawText()
    {
        // Act
        var expense = MapSingleExpense();

        // Assert
        expense.Total!.Amount.Should().Be(11.52m);
        expense.Total.Text.Should().Be("11.52");
        expense.Subtotal!.Amount.Should().Be(10.77m);
        expense.Tax!.Amount.Should().Be(0.75m);
        expense.AmountPaid!.Amount.Should().Be(11.52m);
    }

    [Fact]
    public void Map_VendorNameTakesHighestConfidence_AndKeepsAllSummaryFields()
    {
        // Act
        var expense = MapSingleExpense();

        // Assert
        expense.VendorName!.Text.Should().Be("McDonald's");
        expense
            .SummaryFields.Count(field =>
                string.Equals(field.Type, "VENDOR_NAME", StringComparison.Ordinal)
            )
            .Should()
            .Be(2);
        expense.SummaryFields.Should().HaveCount(10);
    }

    [Fact]
    public void Map_FlattensLineItems()
    {
        // Act
        var lineItems = MapSingleExpense().LineItems;

        // Assert
        lineItems.Should().HaveCount(4);
        lineItems[0].Item!.Text.Should().Be("BIG BREAKFAST");
        lineItems[0].Price!.Amount.Should().Be(2.99m);
        lineItems[0].Quantity!.Amount.Should().Be(1m);
        lineItems[0].UnitPrice.Should().BeNull();
        lineItems[0].GroupIndex.Should().Be(1);
        lineItems[0].ExpenseRow!.Geometry.Should().NotBeNull();
    }

    [Fact]
    public void Map_UnmappedLineItemFieldsGoToOtherFields()
    {
        // Arrange
        var response = McDonaldsReceiptResponse.Create();
        response
            .ExpenseDocuments[0]
            .LineItemGroups[0]
            .LineItems[0]
            .LineItemExpenseFields.Add(
                McDonaldsReceiptResponse.Field("OTHER", OtherFieldText, 90f)
            );

        // Act
        var lineItem = TextractExpenseMapper.Map(response, _extractedAt).Expenses[0].LineItems[0];

        // Assert
        lineItem.OtherFields.Should().ContainSingle().Which.Text.Should().Be(OtherFieldText);
    }

    [Fact]
    public void Map_GeometryIsNormalizedWithFourPointPolygon()
    {
        // Act
        var geometry = MapSingleExpense().Total!.Geometry!;

        // Assert
        geometry.PageNumber.Should().Be(1);
        geometry.BoundingBox.Left.Should().BeInRange(0, 1);
        geometry.BoundingBox.Width.Should().BeApproximately(0.125, 1e-6);
        geometry.Polygon.Should().HaveCount(4);
    }

    [Fact]
    public void Map_LabelsHaveNoGeometry()
    {
        // Act
        var total = MapSingleExpense().Subtotal!;

        // Assert
        total.Label.Should().Be("SUB TOTAL");
        total.LabelConfidence.Should().NotBeNull();
    }

    [Fact]
    public void Map_UnparseableReceiptDate_KeepsTextWithNullDate()
    {
        // Act
        var receiptDate = MapSingleExpense().ReceiptDate!;

        // Assert
        receiptDate.Date.Should().BeNull();
        receiptDate.Text.Should().Be("Jun.22'08(Sun)08:");
    }

    [Fact]
    public void Map_RawTextContainsOnlyLineBlocks()
    {
        // Arrange
        var response = McDonaldsReceiptResponse.Create();

        // Act
        var result = TextractExpenseMapper.Map(response, _extractedAt);

        // Assert
        result.RawText.Should().Be("McDonald's Corporation\nThank you for eating at McDonald's");
    }

    [Fact]
    public void Map_EmptyResponse_HasNoExpenses()
    {
        // Arrange
        var response = new AnalyzeExpenseResponse();

        // Act
        var result = TextractExpenseMapper.Map(response, _extractedAt);

        // Assert
        result.Expenses.Should().BeEmpty();
        result.RawText.Should().BeEmpty();
    }

    [Fact]
    public void Map_TwoDocuments_ProducesTwoExpenses()
    {
        // Arrange
        var response = new AnalyzeExpenseResponse
        {
            ExpenseDocuments =
            [
                McDonaldsReceiptResponse.CreateDocument(1),
                McDonaldsReceiptResponse.CreateDocument(2),
            ],
        };

        // Act
        var result = TextractExpenseMapper.Map(response, _extractedAt);

        // Assert
        result.Expenses.Select(expense => expense.ExpenseIndex).Should().Equal(1, 2);
    }

    [Theory]
    [InlineData("$1,234.50", "1234.50")]
    [InlineData("11.52", "11.52")]
    [InlineData("abc", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void ParseAmount_HandlesEdgeCases(string? text, string? expected)
    {
        // Act
        var result = TextractExpenseMapper.ParseAmount(text);

        // Assert
        result
            .Should()
            .Be(expected is null ? null : decimal.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("2008-06-22", 2008, 6, 22)]
    [InlineData("6/22/2008", 2008, 6, 22)]
    public void ParseDate_ParsesCommonFormats(string text, int year, int month, int day)
    {
        // Act
        var result = TextractExpenseMapper.ParseDate(text);

        // Assert
        result.Should().Be(new DateOnly(year, month, day));
    }

    [Fact]
    public void Map_FieldWithAllNullParts_MapsToDefaults()
    {
        // Arrange
        var field = new ExpenseField();

        // Act
        var result = MapSingleSummaryField(field);

        // Assert
        result.Type.Should().BeEmpty();
        result.Label.Should().BeNull();
        result.LabelConfidence.Should().BeNull();
        result.Text.Should().BeEmpty();
        result.Confidence.Should().Be(0);
        result.Geometry.Should().BeNull();
    }

    [Fact]
    public void Map_ValueDetectionWithNullGeometry_HasNullGeometry()
    {
        // Arrange
        var field = new ExpenseField { ValueDetection = new ExpenseDetection { Text = "a" } };

        // Act
        var result = MapSingleSummaryField(field);

        // Assert
        result.Geometry.Should().BeNull();
    }

    [Fact]
    public void Map_GeometryWithNullBoundingBox_HasNullGeometry()
    {
        // Arrange
        var field = new ExpenseField
        {
            ValueDetection = new ExpenseDetection { Geometry = new Geometry() },
        };

        // Act
        var result = MapSingleSummaryField(field);

        // Assert
        result.Geometry.Should().BeNull();
    }

    [Fact]
    public void Map_BoundingBoxWithNullMembersAndNullPolygon_MapsToZerosAndEmptyPolygon()
    {
        // Arrange
        var field = new ExpenseField
        {
            ValueDetection = new ExpenseDetection
            {
                Geometry = new Geometry { BoundingBox = new BoundingBox() },
            },
        };

        // Act
        var geometry = MapSingleSummaryField(field).Geometry!;

        // Assert
        geometry.PageNumber.Should().Be(1);
        geometry.BoundingBox.Left.Should().Be(0);
        geometry.BoundingBox.Top.Should().Be(0);
        geometry.BoundingBox.Width.Should().Be(0);
        geometry.BoundingBox.Height.Should().Be(0);
        geometry.Polygon.Should().BeEmpty();
    }

    [Fact]
    public void Map_PolygonPointWithNullCoordinates_MapsToZeros()
    {
        // Arrange
        var field = new ExpenseField
        {
            ValueDetection = new ExpenseDetection
            {
                Geometry = new Geometry
                {
                    BoundingBox = new BoundingBox(),
                    Polygon = [new Point()],
                },
            },
        };

        // Act
        var polygon = MapSingleSummaryField(field).Geometry!.Polygon;

        // Assert
        polygon.Should().ContainSingle();
        polygon[0].X.Should().Be(0);
        polygon[0].Y.Should().Be(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(UnparseableDateText)]
    public void Map_ReceiptDateWithMissingOrUnparseableText_HasNullDate(string? text)
    {
        // Act
        var receiptDate = MapReceiptDate(text);

        // Assert
        receiptDate.Date.Should().BeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(UnparseableDateText)]
    public void ParseDate_MissingOrUnparseableText_ReturnsNull(string? text)
    {
        // Act
        var result = TextractExpenseMapper.ParseDate(text);

        // Assert
        result.Should().BeNull();
    }

    private static ExpenseField TypedField(string type, string text, float confidence)
    {
        return new ExpenseField
        {
            Type = new ExpenseType { Text = type },
            ValueDetection = new ExpenseDetection { Text = text, Confidence = confidence },
        };
    }

    private static Domain.Models.TextExtraction.Expense MapDocument(ExpenseDocument document)
    {
        var response = new AnalyzeExpenseResponse { ExpenseDocuments = [document] };
        return TextractExpenseMapper.Map(response, _extractedAt).Expenses.Single();
    }

    [Fact]
    public void Map_DocumentWithNullSummaryFields_MapsToEmptySummaryFields()
    {
        // Arrange
        var document = new ExpenseDocument { ExpenseIndex = 1, SummaryFields = null };

        // Act
        var expense = MapDocument(document);

        // Assert
        expense.SummaryFields.Should().BeEmpty();
        expense.VendorName.Should().BeNull();
    }

    [Fact]
    public void Map_LineItemGroupWithNullLineItems_MapsToNoLineItems()
    {
        // Arrange
        var document = new ExpenseDocument
        {
            ExpenseIndex = 1,
            LineItemGroups = [new LineItemGroup { LineItemGroupIndex = 1, LineItems = null }],
        };

        // Act
        var expense = MapDocument(document);

        // Assert
        expense.LineItems.Should().BeEmpty();
    }

    [Fact]
    public void Map_LineItemWithNullExpenseFields_MapsToEmptyLineItem()
    {
        // Arrange
        var document = new ExpenseDocument
        {
            ExpenseIndex = 1,
            LineItemGroups =
            [
                new LineItemGroup
                {
                    LineItemGroupIndex = 2,
                    LineItems = [new LineItemFields { LineItemExpenseFields = null }],
                },
            ],
        };

        // Act
        var lineItem = MapDocument(document).LineItems.Single();

        // Assert
        lineItem.GroupIndex.Should().Be(2);
        lineItem.Item.Should().BeNull();
        lineItem.OtherFields.Should().BeEmpty();
    }

    [Fact]
    public void Map_MapsVendorAddressPhoneAndReceiptId()
    {
        // Arrange
        var document = new ExpenseDocument
        {
            ExpenseIndex = 1,
            SummaryFields =
            [
                TypedField("VENDOR_ADDRESS", "1 Main St", 90f),
                TypedField("VENDOR_PHONE", "555-0100", 90f),
                TypedField("INVOICE_RECEIPT_ID", "R-42", 90f),
            ],
        };

        // Act
        var expense = MapDocument(document);

        // Assert
        expense.VendorAddress!.Text.Should().Be("1 Main St");
        expense.VendorPhone!.Text.Should().Be("555-0100");
        expense.ReceiptId!.Text.Should().Be("R-42");
        expense.VendorName.Should().BeNull();
    }

    [Fact]
    public void Map_MapsUnitPriceAndProductCodeWithoutOtherFields()
    {
        // Arrange
        var document = new ExpenseDocument
        {
            ExpenseIndex = 1,
            LineItemGroups =
            [
                new LineItemGroup
                {
                    LineItemGroupIndex = 1,
                    LineItems =
                    [
                        new LineItemFields
                        {
                            LineItemExpenseFields =
                            [
                                TypedField("UNIT_PRICE", "$3.50", 90f),
                                TypedField("PRODUCT_CODE", "SKU-9", 90f),
                            ],
                        },
                    ],
                },
            ],
        };

        // Act
        var lineItem = MapDocument(document).LineItems.Single();

        // Assert
        lineItem.UnitPrice!.Amount.Should().Be(3.50m);
        lineItem.ProductCode!.Text.Should().Be("SKU-9");
        lineItem.OtherFields.Should().BeEmpty();
    }

    [Fact]
    public void Map_BestOfType_PicksHighestConfidenceRegardlessOfOrder()
    {
        // Arrange
        var document = new ExpenseDocument
        {
            ExpenseIndex = 1,
            SummaryFields =
            [
                TypedField("VENDOR_NAME", "Low", 10f),
                TypedField("VENDOR_NAME", "High", 95f),
                TypedField("VENDOR_NAME", "Mid", 50f),
            ],
        };

        // Act
        var expense = MapDocument(document);

        // Assert
        expense.VendorName!.Text.Should().Be("High");
    }

    [Fact]
    public void Map_CarriesConfidencePageNumberBoundingBoxAndPolygonValues()
    {
        // Arrange
        var field = new ExpenseField
        {
            PageNumber = 3,
            ValueDetection = new ExpenseDetection
            {
                Text = "a",
                Confidence = 87.5f,
                Geometry = new Geometry
                {
                    BoundingBox = new BoundingBox
                    {
                        Left = 0.5f,
                        Top = 0.25f,
                        Width = 0.125f,
                        Height = 0.75f,
                    },
                    Polygon = [new Point { X = 0.5f, Y = 0.25f }],
                },
            },
        };

        // Act
        var result = MapSingleSummaryField(field);

        // Assert
        result.Confidence.Should().Be(87.5);
        result.Geometry!.PageNumber.Should().Be(3);
        result.Geometry.BoundingBox.Left.Should().Be(0.5);
        result.Geometry.BoundingBox.Top.Should().Be(0.25);
        result.Geometry.BoundingBox.Width.Should().Be(0.125);
        result.Geometry.BoundingBox.Height.Should().Be(0.75);
        result.Geometry.Polygon.Should().ContainSingle();
        result.Geometry.Polygon[0].X.Should().Be(0.5);
        result.Geometry.Polygon[0].Y.Should().Be(0.25);
    }
}
