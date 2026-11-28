using System.Linq.Expressions;
using EdTechApi.Core.Entities;

namespace EdTechApi.Core.DTOs
{
    public class EnrollmentDto
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public string StudentFullName { get; set; } = string.Empty;
        public string StudentNumber { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public DateTime EnrollmentDate { get; set; }
        public string Status { get; set; } = string.Empty;
        // progress is only populated in student's own course list (my-courses)
        public int CompletedLessons { get; set; }
        public int TotalLessons { get; set; }
        public int ProgressPercent { get; set; }
        public DateTime? CompletedAt { get; set; }

        // Student and course are read through the navigations, so EF joins them without Include
        public static readonly Expression<Func<Enrollment, EnrollmentDto>> FromEntity = e => new EnrollmentDto
        {
            Id = e.Id,
            StudentId = e.StudentId,
            StudentFullName = e.Student.FirstName + " " + e.Student.LastName,
            StudentNumber = e.Student.StudentNumber,
            CourseTitle = e.Course.Title,
            CourseId = e.CourseId,
            Status = e.Status,
            EnrollmentDate = e.EnrollmentDate
        };
    }

    // How many non-deleted lessons of course completed; percentage becomes 100 only when all are finished
    public record CourseProgress(int Done, int Total, DateTime? LastCompletedAt)
    {
        public int Percent => Total == 0 ? 0 : Done * 100 / Total;
        public bool IsComplete => Total > 0 && Done >= Total;
    }
}
