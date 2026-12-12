namespace ProjectDoomsdayServer.Application.Files.Export.Expense;

/// <summary>
/// A single typed export cell. Exactly one of the values is set, or none when the value is missing.
/// </summary>
public readonly record struct ExportCell(string? Text, decimal? Number, DateOnly? Date)
{
    public static ExportCell FromText(string? text)
    {
        return new(text, Number: null, Date: null);
    }

    public static ExportCell FromNumber(decimal? number)
    {
        return new(Text: null, number, Date: null);
    }

    public static ExportCell FromDate(DateOnly? date)
    {
        return new(Text: null, Number: null, date);
    }
}
