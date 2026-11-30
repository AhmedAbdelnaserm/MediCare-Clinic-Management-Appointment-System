namespace MediCare.Presentation.Web.Frontend.Mvc.Helpers;

/// <summary>What the pager under a list needs to draw itself.</summary>
public sealed class PagerModel
{
    public static readonly int[] PageSizes = { 10, 25, 50 };

    /// <summary>Query-string name of the page number. A page with two lists gives each its own.</summary>
    public string PageParam { get; init; } = "page";

    /// <summary>Every page-number parameter on the page, so a page-size change can reset them all.</summary>
    public string[] ResetParams { get; init; } = { "page" };

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = 10;

    public int Total { get; init; }

    public int TotalPages => Math.Max(1, (int)Math.Ceiling(Total / (double)PageSize));

    public int From => Total == 0 ? 0 : (Page - 1) * PageSize + 1;

    public int To => Math.Min(Total, Page * PageSize);
}

public static class Paging
{
    /// <summary>Anything that is not 10, 25 or 50 falls back to 10.</summary>
    public static int NormalizeSize(int? pageSize)
        => pageSize.HasValue && PagerModel.PageSizes.Contains(pageSize.Value) ? pageSize.Value : PagerModel.PageSizes[0];

    /// <summary>
    /// Cuts one page out of an already filtered list. A page number past the end lands on the last
    /// page and anything below 1 lands on the first, so a stale link never shows an empty page.
    /// </summary>
    public static (List<T> Items, PagerModel Pager) Paginate<T>(
        IEnumerable<T> source, int? page, int? pageSize, string pageParam = "page", params string[] resetParams)
    {
        var all = source as IReadOnlyCollection<T> ?? source.ToList();
        var size = NormalizeSize(pageSize);
        var totalPages = Math.Max(1, (int)Math.Ceiling(all.Count / (double)size));
        var current = Math.Min(Math.Max(page ?? 1, 1), totalPages);

        var pager = new PagerModel
        {
            PageParam = pageParam,
            ResetParams = resetParams.Length == 0 ? new[] { pageParam } : resetParams,
            Page = current,
            PageSize = size,
            Total = all.Count
        };

        return (all.Skip((current - 1) * size).Take(size).ToList(), pager);
    }
}
