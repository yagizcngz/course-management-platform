using System.Linq.Expressions;
using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    // Course as the API returns it: no teacher or enrollment graph, no soft-delete flag (DeletedAt is set only in the deleted list).
    public record CourseDto(int Id, string Title, string Description, string Category, string? SubCategory, string? Topic,
        string? Level, string Language, string? SubtitleLanguages, decimal Price, int MaxCapacity, string? ImageUrl,
        string Instructor, int? TeacherId, bool IsFeatured, DateTime CreatedAt, DateTime? DeletedAt)
    {
        public static readonly Expression<Func<Course, CourseDto>> FromEntity = c => new CourseDto(c.Id, c.Title, c.Description,
            c.Category, c.SubCategory, c.Topic, c.Level, c.Language, c.SubtitleLanguages, c.Price, c.MaxCapacity, c.ImageUrl,
            c.Instructor, c.TeacherId, c.IsFeatured, c.CreatedAt, c.DeletedAt);

        private static readonly Func<Course, CourseDto> Map = FromEntity.Compile();
        public static CourseDto From(Course c) => Map(c);
    }
}
