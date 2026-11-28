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
    }

    // How many non-deleted lessons of course completed; percentage becomes 100 only when all are finished
    public record CourseProgress(int Done, int Total, DateTime? LastCompletedAt)
    {
        public int Percent => Total == 0 ? 0 : Done * 100 / Total;
        public bool IsComplete => Total > 0 && Done >= Total;
    }
}
