using EdTechApi.Core.Constants;
namespace EdTechApi.Core.Entities
{
    // Application of a user who clicks "eğitmen olarak başvur" without an invite code. Account created as student;
    // once admin approves, role becomes Teacher and teacher profile is created with this branch/bio.
    public class TeacherApplication
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        // requested branches as a JSON list of category ids, checked again on approval
        public List<int> CategoryIds { get; set; } = new();
        public string AboutMe { get; set; } = string.Empty;
        // Pending, Approved, Rejected
        public string Status { get; set; } = RequestStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }
}
