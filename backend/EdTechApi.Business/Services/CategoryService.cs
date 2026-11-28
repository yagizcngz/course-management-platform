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

            // courses, branches and requests reference the category by id: a rename touches only this row
            category.Name = newName;
            category.Description = request.Description;
            await context.SaveChangesAsync();
            return CategoryDto.From(category);
        }

        public async Task DeleteAsync(int id)
        {
            var category = await context.Categories.FindAsync(id) ?? throw new NotFoundException("Kategori bulunamadı.");
            // deleted courses count too: they keep their category until the cleanup removes them for good
            var courses = await context.Courses.IgnoreQueryFilters().CountAsync(c => c.CategoryId == id);
            var teachers = await context.Teachers.CountAsync(t => t.Categories.Any(c => c.Id == id));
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
    }
}
