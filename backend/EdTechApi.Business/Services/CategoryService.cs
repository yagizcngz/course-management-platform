using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class CategoryService(AppDbContext context) : ICategoryService
    {
        public async Task<List<CategoryDto>> GetAllAsync() =>
            (await context.Categories.AsNoTracking().ToListAsync()).Select(CategoryDto.From).ToList();

        public async Task<CategoryDto?> GetByIdAsync(int id) =>
            await context.Categories.FindAsync(id) is { } c ? CategoryDto.From(c) : null;

        public async Task<CategoryDto> CreateAsync(CategoryRequest request)
        {
            var name = request.Name.Trim();
            await EnsureUniqueAsync(name, exceptId: null);
            var category = new Category { Name = name, Description = request.Description };
            context.Categories.Add(category);
            await context.SaveChangesAsync();
            return CategoryDto.From(category);
        }

        public async Task<CategoryDto> UpdateAsync(int id, CategoryRequest request)
        {
            var category = await context.Categories.FindAsync(id) ?? throw new NotFoundException("Kategori bulunamadı.");
            var newName = request.Name.Trim();
            await EnsureUniqueAsync(newName, exceptId: id);

            var oldName = category.Name;
            category.Name = newName;
            category.Description = request.Description;

            // courses, branches and applications hold the category by name: all move to the new name, otherwise they fail validation
            await using var tx = await context.Database.BeginTransactionAsync();
            if (oldName != newName)
            {
                await context.Courses.IgnoreQueryFilters().Where(c => c.Category == oldName)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.Category, newName));
                await context.CourseCompletions.Where(c => c.Category == oldName)
                    .ExecuteUpdateAsync(s => s.SetProperty(c => c.Category, newName));
                foreach (var t in await context.Teachers.IgnoreQueryFilters().Where(t => t.Branch != null && t.Branch.Contains(oldName)).ToListAsync())
                    t.Branch = Rename(t.Branch, oldName, newName);
                foreach (var a in await context.TeacherApplications.Where(a => a.Branch.Contains(oldName)).ToListAsync())
                    a.Branch = Rename(a.Branch, oldName, newName)!;
                foreach (var r in await context.BranchChangeRequests.Where(r => r.RequestedBranch.Contains(oldName)
                             || (r.CurrentBranch != null && r.CurrentBranch.Contains(oldName))).ToListAsync())
                {
                    r.RequestedBranch = Rename(r.RequestedBranch, oldName, newName)!;
                    r.CurrentBranch = Rename(r.CurrentBranch, oldName, newName);
                }
            }
            await context.SaveChangesAsync();
            await tx.CommitAsync();
            return CategoryDto.From(category);
        }

        public async Task DeleteAsync(int id)
        {
            var category = await context.Categories.FindAsync(id) ?? throw new NotFoundException("Kategori bulunamadı.");
            var courses = await context.Courses.CountAsync(c => c.Category == category.Name);
            var teachers = (await context.Teachers.Where(t => t.Branch != null && t.Branch.Contains(category.Name))
                    .Select(t => t.Branch).ToListAsync())
                .Count(b => Branches(b).Contains(category.Name, StringComparer.OrdinalIgnoreCase));
            if (courses + teachers > 0)
                throw new DomainException($"Bu kategori kullanımda: {courses} kurs, {teachers} eğitmen. Önce onları başka bir kategoriye taşıyın.");

            context.Categories.Remove(category);
            await context.SaveChangesAsync();
        }

        private async Task EnsureUniqueAsync(string name, int? exceptId)
        {
            if (await context.Categories.AnyAsync(c => c.Name.ToLower() == name.ToLower() && c.Id != exceptId))
                throw new DomainException("Bu kategori adı zaten mevcut.");
        }

        private static List<string> Branches(string? csv) =>
            (csv ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();

        // in a comma-separated branch list only the exact name changes (renaming "Matematik" leaves "Matematik Tarihi")
        private static string? Rename(string? csv, string from, string to) =>
            csv == null ? null
                : string.Join(", ", Branches(csv).Select(b => string.Equals(b, from, StringComparison.OrdinalIgnoreCase) ? to : b));
    }
}
