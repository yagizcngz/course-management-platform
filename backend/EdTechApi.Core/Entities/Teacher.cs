namespace EdTechApi.Core.Entities
{
    public class Teacher
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string TeacherNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        // Branches: the categories this teacher may teach (join table TeacherCategories)
        public ICollection<Category> Categories { get; set; } = new List<Category>();
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public string? ProfilePictureUrl { get; set; }
        public string? AboutMe { get; set; }

        // Same logic as UserId in Student: indicates which login account
        // (User) this teacher record belongs to. Currently optional — teachers having a separate login
        // account is not required, they can also be added from admin panel.
        public int? UserId { get; set; }
        public User? User { get; set; }

        // --- Navigation ---
        // Courses assigned to this teacher (inverse side of Course.TeacherId -> Teacher.Id relationship).
        public ICollection<Course> Courses { get; set; } = new List<Course>();

        // Soft-delete: "silme" operation no longer removes the row from DB, only marks it.
        // This allows "Silinen Öğretmenler" on Reports page to be based on actual data.
        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
    }
}