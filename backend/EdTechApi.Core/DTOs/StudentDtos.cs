using System.Linq.Expressions;
using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    // EnrollmentCount: the student's current enrollments, so the admin list shows active/inactive without loading them.
    public record StudentDto(int Id, string FirstName, string LastName, string StudentNumber, string Email, DateTime CreatedAt,
        string? ProfilePictureUrl, string? AboutMe, int? UserId, bool IsDeleted, DateTime? DeletedAt, int EnrollmentCount)
    {
        public static readonly Expression<Func<Student, StudentDto>> FromEntity = s => new StudentDto(s.Id, s.FirstName, s.LastName,
            s.StudentNumber, s.Email, s.CreatedAt, s.ProfilePictureUrl, s.AboutMe, s.UserId, s.IsDeleted, s.DeletedAt, s.Enrollments.Count);

        private static readonly Func<Student, StudentDto> Map = FromEntity.Compile();
        public static StudentDto From(Student s) => Map(s);
    }

    // Admin edit of a student; the number and the linked account never change here.
    public class UpdateStudentRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? AboutMe { get; set; }
        public string? ProfilePictureUrl { get; set; }
    }

    public class CreateStudentRequest : UpdateStudentRequest
    {
        public string StudentNumber { get; set; } = string.Empty;
    }
}
