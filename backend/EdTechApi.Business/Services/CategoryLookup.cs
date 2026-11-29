using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    // Forms and stored requests name categories by id; this is the one place that turns ids into Category rows.
    // Rows come tracked so they can be linked to a teacher.
    public static class CategoryLookup
    {
        public static async Task<Category> ByIdAsync(AppDbContext db, int id)
        {
            var all = await db.Categories.ToListAsync();
            return all.FirstOrDefault(c => c.Id == id)
                ?? throw new DomainException($"Geçersiz kategori. Lütfen şu değerlerden birini seçin: {string.Join(", ", all.Select(c => c.Name))}");
        }

        // At least one branch, each an existing category (a form's pick, or ids stored on an application or branch
        // request, whose category may have been deleted since); duplicates collapse.
        public static async Task<List<Category>> ByIdsAsync(AppDbContext db, IEnumerable<int>? ids)
        {
            var all = await db.Categories.ToListAsync();
            var picked = (ids ?? []).Select(id => all.FirstOrDefault(c => c.Id == id)).ToList();
            return Checked(picked, all);
        }

        // Display form of a branch list ("A, B"); ids of deleted categories are skipped.
        public static string Names(IEnumerable<int> ids, IReadOnlyDictionary<int, string> names) =>
            string.Join(", ", ids.Where(names.ContainsKey).Select(id => names[id]));

        public static string Names(IEnumerable<Category> categories) =>
            string.Join(", ", categories.OrderBy(c => c.Name).Select(c => c.Name));

        private static List<Category> Checked(List<Category?> picked, List<Category> all)
        {
            if (picked.Count == 0) throw new DomainException("En az bir branş seçin.");
            if (picked.Any(c => c == null))
                throw new DomainException($"Geçersiz branş. Lütfen şu değerlerden birini seçin: {string.Join(", ", all.Select(c => c.Name))}");
            return picked.Select(c => c!).Distinct().ToList();
        }
    }
}
