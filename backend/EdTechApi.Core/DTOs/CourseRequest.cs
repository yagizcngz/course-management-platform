namespace EdTechApi.Core.DTOs
{
    // Course create/edit form. System fields (id, dates, soft delete, enrollments) are not part of it; IsFeatured is
    // an admin decision, and a teacher's TeacherId is replaced with their own by the controller.
    public class CourseRequest
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string? SubCategory { get; set; }
        public string? Topic { get; set; }
        public string? Level { get; set; }
        public string? Language { get; set; }
        public string? SubtitleLanguages { get; set; }
        public decimal Price { get; set; }
        public int MaxCapacity { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsFeatured { get; set; }
        public int? TeacherId { get; set; }
    }
}
