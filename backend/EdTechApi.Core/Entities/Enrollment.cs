using EdTechApi.Core.Constants;
namespace EdTechApi.Core.Entities
{
    public class Enrollment
    {
        public int Id { get; set; }
        public int StudentId { get; set; }
        public int CourseId { get; set; }
        public decimal Grade { get; set; }
        public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;
        public string Status { get; set; } = EnrollmentStatus.InProgress;

        public Student Student { get; set; } = null!;
        public Course Course { get; set; } = null!;

        // Soft-delete: "silme" operation no longer removes the row from DB, only marks it.
        // This allows "Silinen Kayıtlar" on Reports page to be based on actual data.
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}