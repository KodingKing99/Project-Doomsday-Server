using Amazon.Textract;
using ProjectDoomsdayServer.Application.Ports.Services.TextExtraction;
using ProjectDoomsdayServer.Domain.Models.TextExtraction;

namespace ProjectDoomsdayServer.Infrastructure.Files;

public sealed class FileExtractionService(
    IAmazonTextract awsTextractClient,
    TimeProvider timeProvider
) : IFileTextExtractionService
{
    private readonly IAmazonTextract _awsTextractClient = awsTextractClient;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<ExtractionInfo> ExtractExpenseInformationAsync(
        MemoryStream stream,
        CancellationToken cancellationToken
    )
    {
        var response = await _awsTextractClient.AnalyzeExpenseAsync(
            new() { Document = new() { Bytes = stream } },
            cancellationToken
        );
        return TextractExpenseMapper.Map(response, _timeProvider.GetUtcNow());
    }
}
