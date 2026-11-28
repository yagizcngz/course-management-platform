using EdTechApi.Core.DTOs;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public static class Paging
    {
        // The query must already be ordered by a unique key, or rows can repeat or go missing between pages.
        public static async Task<Paged<T>> ToPagedAsync<T>(this IQueryable<T> query, PageRequest? page)
        {
            if (page == null)
            {
                var all = await query.ToListAsync();
                return new(all, all.Count);
            }
            var total = await query.CountAsync();
            return new(await query.Skip(page.Skip).Take(page.PageSize).ToListAsync(), total);
        }
    }
}
