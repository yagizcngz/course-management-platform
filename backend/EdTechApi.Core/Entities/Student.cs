namespace EdTechApi.Core.Entities
{
    public class Student
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string StudentNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? ProfilePictureUrl { get; set; }
        public string? AboutMe { get; set; }

        // Indicates which login account (User) this student record belongs to.
        // Nullable, because a student added from admin panel might not yet have a login
        // account (User).
        public int? UserId { get; set; }
        public User? User { get; set; }

        // Navigation property indicating a student can have many enrollments
        public ICollection<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

        // Soft-delete: "silme" operation no longer removes the row from DB, only marks it.
        // This allows "Silinen Öğrenciler" on Reports page to be based on actual data.
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}