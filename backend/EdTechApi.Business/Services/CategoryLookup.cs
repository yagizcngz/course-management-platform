using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    // The forms still name categories (course category, comma-separated branch lists); this is the one place that
    // turns those names, or stored id lists, into Category rows. Rows come tracked so they can be linked to a teacher.
    public static class CategoryLookup
    {
        public static async Task<Category> ByNameAsync(AppDbContext db, string? name)
        {
            var all = await db.Categories.ToListAsync();
            return Find(all, name)
                ?? throw new DomainException($"Geçersiz kategori. Lütfen şu değerlerden birini seçin: {string.Join(", ", all.Select(c => c.Name))}");
        }

        // At least one branch, each from the category list; duplicates collapse.
        public static async Task<List<Category>> BranchesAsync(AppDbContext db, string? csv)
        {
            var all = await db.Categories.ToListAsync();
            var picked = Split(csv).Select(b => Find(all, b)).ToList();
            return Checked(picked, all);
        }

        // Ids stored on an application or branch request; a category deleted since then is refused.
        public static async Task<List<Category>> ByIdsAsync(AppDbContext db, IEnumerable<int> ids)
        {
            var all = await db.Categories.ToListAsync();
            var picked = ids.Select(id => all.FirstOrDefault(c => c.Id == id)).ToList();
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

        private static Category? Find(List<Category> all, string? name) =>
            all.FirstOrDefault(c => string.Equals(c.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase));

        private static IEnumerable<string> Split(string? csv) =>
            (csv ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }
}
