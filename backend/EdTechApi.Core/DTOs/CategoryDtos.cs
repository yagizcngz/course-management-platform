using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    public record CategoryDto(int Id, string Name, string? Description, string[] SubCategories)
    {
        public static CategoryDto From(Category c) => new(c.Id, c.Name, c.Description, c.SubCategories);
    }

    public class CategoryRequest
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }
}
