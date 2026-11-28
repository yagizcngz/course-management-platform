namespace EdTechApi.Core.Entities
{
    // Star rating given by student to a course (1-5); one row per student+course, rating again overwrites.
    public class CourseRating
    {
        public int Id { get; set; }
        public int CourseId { get; set; }
        public int StudentId { get; set; }
        public int Stars { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
