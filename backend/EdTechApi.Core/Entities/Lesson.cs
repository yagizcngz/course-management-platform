namespace EdTechApi.Core.Entities
{
    // A course video lesson. VideoUrl can be relative path of uploaded file (/uploads/videos/..) or an external link.
    public class Lesson
    {
        public int Id { get; set; }
        public int CourseId { get; set; }
        public Course? Course { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? VideoUrl { get; set; }
        public int Order { get; set; }
        // Video duration (seconds); teacher's form measures from video, recorded on first complete watch for legacy lessons. Duration filter in catalog.
        public int? DurationSeconds { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}
