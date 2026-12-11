using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace booking.Common
{
    public static class PagingLimits
    {
        public const int DefaultPageSize = 50;
        public const int MaxPageSize = 100;
        public const int MaxPage = 100_000;
    }

    // Query string: ?page=2&pageSize=20. Pages start at 1.
    public class PageQuery
    {
        [Range(1, PagingLimits.MaxPage, ErrorMessage = "Page must be between {1} and {2}.")]
        public int Page { get; set; } = 1;

        [Range(1, PagingLimits.MaxPageSize, ErrorMessage = "PageSize must be between {1} and {2}.")]
        public int PageSize { get; set; } = PagingLimits.DefaultPageSize;

        public int Skip => (Page - 1) * PageSize;
    }

    public sealed record PagedResult<T>(IReadOnlyList<T> Items, int TotalCount);

    public static class PagingExtensions
    {
        public const string TotalCountHeader = "X-Total-Count";

        // The query must already have a stable order (end it with the key), or pages can overlap.
        public static async Task<PagedResult<T>> ToPagedAsync<T>(
            this IQueryable<T> query, PageQuery paging, CancellationToken cancellationToken)
        {
            var total = await query.CountAsync(cancellationToken);
            var items = await query.Skip(paging.Skip).Take(paging.PageSize).ToListAsync(cancellationToken);
            return new PagedResult<T>(items, total);
        }

        // The body stays a plain array (existing clients keep working); the total goes in a header.
        public static IActionResult PagedOk<T>(this ControllerBase controller, PagedResult<T> page)
        {
            controller.Response.Headers[TotalCountHeader] = page.TotalCount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return controller.Ok(page.Items);
        }
    }
}
