using System.Linq.Expressions;
using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    // Branch is the display form of the branch list ("A, B", by name); CategoryIds are the same branches by id.
    // CourseCount: the teacher's (non-deleted) courses, so the admin list shows active/inactive without loading courses.
    public record TeacherDto(int Id, string FirstName, string LastName, string TeacherNumber, string Email, string Branch,
        List<int> CategoryIds, DateTime CreatedAt, string? ProfilePictureUrl, string? AboutMe, int? UserId, bool IsDeleted, DateTime? DeletedAt,
        int CourseCount)
    {
        public static readonly Expression<Func<Teacher, TeacherDto>> FromEntity = t => new TeacherDto(t.Id, t.FirstName, t.LastName,
            t.TeacherNumber, t.Email, string.Join(", ", t.Categories.OrderBy(c => c.Name).Select(c => c.Name)),
            t.Categories.Select(c => c.Id).ToList(), t.CreatedAt, t.ProfilePictureUrl, t.AboutMe, t.UserId, t.IsDeleted, t.DeletedAt,
            t.Courses.Count);

        private static readonly Func<Teacher, TeacherDto> Map = FromEntity.Compile();
        public static TeacherDto From(Teacher t) => Map(t);
    }

    // Admin create/edit of a teacher. CategoryIds: the branches, one or more category ids; the number is generated.
    public class TeacherRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<int>? CategoryIds { get; set; }
        public string? AboutMe { get; set; }
        public string? ProfilePictureUrl { get; set; }
    }
}
