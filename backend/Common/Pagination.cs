using Microsoft.EntityFrameworkCore;

namespace MusashiWms.Api.Common;

public class PaginatedResponse<T>
{
    public int Count { get; set; }
    public string? Next { get; set; }
    public string? Previous { get; set; }
    public List<T> Results { get; set; } = [];
}

public static class PaginationHelper
{
    public static async Task<PaginatedResponse<T>> PaginateAsync<T>(
        IQueryable<T> query,
        HttpRequest request,
        int defaultPageSize = 10,
        int maxPageSize = 500)
    {
        var page = int.TryParse(request.Query["page"], out var p) && p > 0 ? p : 1;
        var pageSize = int.TryParse(request.Query["page_size"], out var ps) && ps > 0
            ? Math.Min(ps, maxPageSize)
            : defaultPageSize;

        var count = await query.CountAsync();
        var results = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();

        string? BuildUrl(int targetPage)
        {
            var qb = new Dictionary<string, string?>();
            foreach (var kv in request.Query)
                qb[kv.Key] = kv.Value.ToString();
            qb["page"] = targetPage.ToString();
            var qs = string.Join("&", qb.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value ?? "")}"));
            return $"{request.Scheme}://{request.Host}{request.Path}?{qs}";
        }

        return new PaginatedResponse<T>
        {
            Count = count,
            Next = page * pageSize < count ? BuildUrl(page + 1) : null,
            Previous = page > 1 ? BuildUrl(page - 1) : null,
            Results = results
        };
    }
}
