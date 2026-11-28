using EdTechApi.Core.Constants;
using System.ComponentModel.DataAnnotations;

namespace EdTechApi.Core.Entities
{
    public class Course
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public int MaxCapacity { get; set; }

        // --- Columns ---
        public decimal Price { get; set; } // The safest type for storing price is decimal
        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;
        public string Description { get; set; } = string.Empty; // Course content / description
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsFeatured { get; set; } = false;
        // Beginner, Intermediate, Advanced; counts as "tüm seviyeler" if empty
        // limited length: nvarchar(max) columns increase memory requirements of sorting in course list
        [MaxLength(20)]
        public string? Level { get; set; }
        // A subcategory belonging to its category from BranchOptions.SubCategories; "genel" if empty
        [MaxLength(100)]
        public string? SubCategory { get; set; }
        // Free-form topic tag under subcategory (e.g. "Python", "Figma"); Topic filter in catalog
        [MaxLength(60)]
        public string? Topic { get; set; }
        // Instruction language and comma-separated subtitle languages (CourseLanguages codes)
        [MaxLength(8)]
        public string Language { get; set; } = CourseLanguages.Default;
        [MaxLength(64)]
        public string? SubtitleLanguages { get; set; }

        // --- Column ---
        // Relative URL of course cover image (e.g. /uploads/course-images/xxx.png).
        // If empty, frontend automatically displays a stock photo.
        public string? ImageUrl { get; set; }

        // --- Column: Teacher assignment ---
        // Nullable: a course does not necessarily need to be assigned to a teacher.
        // The teacher's name is read from this row, never copied onto the course.
        public int? TeacherId { get; set; }
        public Teacher? Teacher { get; set; }

        public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

        // Soft-delete: "silme" operation no longer removes the row from DB, only marks it.
        // This allows "Silinen Kurslar" on Reports page to be based on actual data.
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}