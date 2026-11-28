namespace EdTechApi.Core.Entities
{
    // Lesson completed by student. Tied to student, not enrollment: progress retained if student leaves and returns to course.
    public class LessonCompletion
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public int LessonId { get; set; }
        public Lesson? Lesson { get; set; }
        public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
    }
}
