using HospitalIS.Models;

namespace HospitalIS.ViewModels;

/// <summary>Reusable pagination data for the _Pagination partial (also usable for Phase 2 lists).</summary>
public class PaginationViewModel
{
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public string Controller { get; set; } = string.Empty;
    public string Action { get; set; } = "Index";

    /// <summary>Extra query values kept on every page link (for example the search text).</summary>
    public Dictionary<string, string?> Extra { get; set; } = new();

    public Dictionary<string, string> RouteFor(int page)
    {
        var route = new Dictionary<string, string> { ["page"] = page.ToString() };
        foreach (var kv in Extra)
            if (!string.IsNullOrWhiteSpace(kv.Value))
                route[kv.Key] = kv.Value!;
        return route;
    }

    /// <summary>Up to five page numbers around the current page.</summary>
    public IEnumerable<int> PageNumbers()
    {
        var start = Math.Max(1, Page - 2);
        var end = Math.Min(TotalPages, Page + 2);
        return Enumerable.Range(start, Math.Max(0, end - start + 1));
    }
}

public class PatientListViewModel
{
    public List<Patient> Items { get; set; } = new();
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public int TotalCount { get; set; }
    public int TotalPages { get; set; } = 1;

    public PaginationViewModel Pagination => new()
    {
        Page = Page,
        TotalPages = TotalPages,
        Controller = "Patients",
        Action = "Index",
        Extra = new Dictionary<string, string?> { ["search"] = Search }
    };
}
