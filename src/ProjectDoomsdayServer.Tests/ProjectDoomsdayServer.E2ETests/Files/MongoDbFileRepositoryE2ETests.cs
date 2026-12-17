using FluentAssertions;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using ProjectDoomsdayServer.Domain.Configuration;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;
using ProjectDoomsdayServer.E2ETests.Infrastructure;
using ProjectDoomsdayServer.Infrastructure.Files;
using File = ProjectDoomsdayServer.Domain.DbModels.File;

namespace ProjectDoomsdayServer.E2ETests.Files;

[Collection(E2ETestCollectionDefinition.CollectionName)]
public sealed class MongoDbFileRepositoryE2ETests
{
    private const string FileName = "repository.txt";
    private const string ExpenseSource = "e2e";
    private const string IdElementName = "_id";
    private const string ExtractionInfoElementName = "ExtractionInfo";
    private const string ExpensesElementName = "Expenses";
    private const string TotalElementName = "Total";
    private const string TaxElementName = "Tax";
    private const string AmountElementName = "Amount";
    private const int ObjectIdHexLength = 24;
    private const decimal HighPrecisionAmount = 1234567890.123456789m;
    private const decimal SmallAmount = 0.1m;

    private readonly IMongoCollection<BsonDocument> _rawCollection;
    private readonly MongoDbFileRepository _repository;

    public MongoDbFileRepositoryE2ETests(E2EInfrastructureFixture infra)
    {
        var client = new MongoClient(infra.MongoConnectionString);
        _rawCollection = client
            .GetDatabase(infra.DatabaseName)
            .GetCollection<BsonDocument>(TestConstants.FilesCollectionName);
        _repository = new MongoDbFileRepository(
            client,
            Options.Create(new MongoDbConfig { DatabaseName = infra.DatabaseName })
        );
    }

    [Fact]
    public async Task CreateAsync_WithEmptyId_GeneratesObjectIdStringAndStoresStringAsId()
    {
        // Arrange
        var file = BuildFile(E2ETestHelpers.UniqueUserId(), string.Empty);

        // Act
        var created = await _repository.CreateAsync(file, CancellationToken.None);

        // Assert
        created.Id.Should().NotBeNullOrEmpty();
        created.Id!.Should().HaveLength(ObjectIdHexLength).And.MatchRegex("^[0-9a-f]{24}$");
        var rawDocument = await FindRawAsync(created.Id);
        rawDocument[IdElementName].BsonType.Should().Be(BsonType.String);
        rawDocument[IdElementName].AsString.Should().Be(created.Id);
        rawDocument.Contains(nameof(File.Id)).Should().BeFalse();
    }

    [Fact]
    public async Task CreateAsync_WithNullId_GeneratesObjectIdString()
    {
        // Arrange
        var file = BuildFile(E2ETestHelpers.UniqueUserId(), null);

        // Act
        var created = await _repository.CreateAsync(file, CancellationToken.None);

        // Assert
        ObjectId.TryParse(created.Id, out _).Should().BeTrue();
        var rawDocument = await FindRawAsync(created.Id!);
        rawDocument[IdElementName].BsonType.Should().Be(BsonType.String);
    }

    [Fact]
    public async Task CreateAsync_WithPresetId_KeepsProvidedId()
    {
        // Arrange
        var presetId = ObjectId.GenerateNewId().ToString();
        var file = BuildFile(E2ETestHelpers.UniqueUserId(), presetId);

        // Act
        var created = await _repository.CreateAsync(file, CancellationToken.None);

        // Assert
        created.Id.Should().Be(presetId);
        var rawDocument = await FindRawAsync(presetId);
        rawDocument[IdElementName].AsString.Should().Be(presetId);
        var fetched = await _repository.GetAsync(presetId, CancellationToken.None);
        fetched.Should().NotBeNull();
        fetched!.UserId.Should().Be(file.UserId);
    }

    [Fact]
    public async Task CreateAsync_WithDecimalAmounts_StoresDecimal128AndRoundTripsExactly()
    {
        // Arrange
        var file = BuildFile(E2ETestHelpers.UniqueUserId(), null);
        file.ExtractionInfo = BuildExtractionInfo(HighPrecisionAmount, SmallAmount);

        // Act
        var created = await _repository.CreateAsync(file, CancellationToken.None);

        // Assert
        var expenseDocument = (await FindRawAsync(created.Id!))[ExtractionInfoElementName]
            .AsBsonDocument[ExpensesElementName]
            .AsBsonArray[0]
            .AsBsonDocument;
        var totalAmount = expenseDocument[TotalElementName].AsBsonDocument[AmountElementName];
        var taxAmount = expenseDocument[TaxElementName].AsBsonDocument[AmountElementName];
        totalAmount.BsonType.Should().Be(BsonType.Decimal128);
        taxAmount.BsonType.Should().Be(BsonType.Decimal128);
        var fetched = await _repository.GetAsync(created.Id!, CancellationToken.None);
        var fetchedExpense = fetched!.ExtractionInfo!.Expenses[0];
        fetchedExpense.Total!.Amount.Should().Be(HighPrecisionAmount);
        fetchedExpense.Tax!.Amount.Should().Be(SmallAmount);
    }

    [Fact]
    public async Task CreateAsync_WithNullDecimalAmount_StoresNullAndRoundTripsNull()
    {
        // Arrange
        var file = BuildFile(E2ETestHelpers.UniqueUserId(), null);
        file.ExtractionInfo = BuildExtractionInfo(null, SmallAmount);

        // Act
        var created = await _repository.CreateAsync(file, CancellationToken.None);

        // Assert
        var expenseDocument = (await FindRawAsync(created.Id!))[ExtractionInfoElementName]
            .AsBsonDocument[ExpensesElementName]
            .AsBsonArray[0]
            .AsBsonDocument;
        expenseDocument[TotalElementName]
            .AsBsonDocument[AmountElementName]
            .BsonType.Should()
            .Be(BsonType.Null);
        var fetched = await _repository.GetAsync(created.Id!, CancellationToken.None);
        fetched!.ExtractionInfo!.Expenses[0].Total!.Amount.Should().BeNull();
    }

    private async Task<BsonDocument> FindRawAsync(string id)
    {
        var filter = Builders<BsonDocument>.Filter.Eq(IdElementName, id);
        return await _rawCollection.Find(filter).SingleAsync();
    }

    private static File BuildFile(string userId, string? id)
    {
        return new File
        {
            Id = id,
            UserId = userId,
            FileName = FileName,
            StorageKey = $"{userId}/{FileName}",
        };
    }

    private static ExtractionInfo BuildExtractionInfo(decimal? totalAmount, decimal? taxAmount)
    {
        return new ExtractionInfo
        {
            Source = ExpenseSource,
            Expenses =
            [
                new Expense
                {
                    Total = new AmountField { Amount = totalAmount },
                    Tax = new AmountField { Amount = taxAmount },
                },
            ],
        };
    }
}
