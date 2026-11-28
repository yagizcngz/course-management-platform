using System.Linq.Expressions;
using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    /// Course as the API returns it: no teacher or enrollment graph, no soft-delete flag (DeletedAt is set only in the deleted list).
    // TeacherName is null when the course has no teacher or the teacher was deleted.
    public record CourseDto(int Id, string Title, string Description, int CategoryId, string Category, string? SubCategory, string? Topic,
        string? Level, string Language, string? SubtitleLanguages, decimal Price, int MaxCapacity, string? ImageUrl,
        string? TeacherName, int? TeacherId, bool IsFeatured, DateTime CreatedAt, DateTime? DeletedAt)
    {
        public static readonly Expression<Func<Course, CourseDto>> FromEntity = c => new CourseDto(c.Id, c.Title, c.Description,
            c.CategoryId, c.Category.Name, c.SubCategory, c.Topic, c.Level, c.Language, c.SubtitleLanguages, c.Price, c.MaxCapacity, c.ImageUrl,
            c.Teacher != null ? c.Teacher.FirstName + " " + c.Teacher.LastName : null, c.TeacherId, c.IsFeatured, c.CreatedAt, c.DeletedAt);

        private static readonly Func<Course, CourseDto> Map = FromEntity.Compile();
        public static CourseDto From(Course c) => Map(c);
    }
}
