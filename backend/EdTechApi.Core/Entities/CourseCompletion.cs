namespace EdTechApi.Core.Entities
{
    // Course completed by student is recorded upon completion and never deleted: leaving course, refund, later added lesson, or
    // permanent deletion of course does not drop badges. One row per course (unique index), completing same course again
    // does not count a second time. No FK to Course; title and field copied for badge calculation even if course deleted.
    public class CourseCompletion
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public int CourseId { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    }
}
