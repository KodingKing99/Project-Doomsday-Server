using System.Globalization;

namespace ProjectDoomsdayServer.TestSupport;

/// <summary>
/// Single source of truth for the file API URLs used by tests.
/// </summary>
public static class FileRoutes
{
    public const string Base = "/files";

    public static string ById(string id)
    {
        return $"{Base}/{id}";
    }

    public static string Content(string id)
    {
        return $"{ById(id)}/content";
    }

    public static string ExtractExpenseInfo(string id, bool? force = null)
    {
        return force is null
            ? $"{ById(id)}/extractExpenseInfo"
            : $"{ById(id)}/extractExpenseInfo?force={force.Value.ToString().ToLowerInvariant()}";
    }

    public static string ExportCsv(string id)
    {
        return $"{ById(id)}/export/csv";
    }

    public static string ExportExcel(string id)
    {
        return $"{ById(id)}/export/excel";
    }

    public static string List(int? skip = null, int? take = null)
    {
        var queryParts = new List<string>();
        if (skip is not null)
        {
            queryParts.Add(string.Create(CultureInfo.InvariantCulture, $"skip={skip.Value}"));
        }

        if (take is not null)
        {
            queryParts.Add(string.Create(CultureInfo.InvariantCulture, $"take={take.Value}"));
        }

        return queryParts.Count == 0 ? Base : $"{Base}?{string.Join('&', queryParts)}";
    }
}
