using EdTechApi.Core.Constants;
namespace EdTechApi.Core.Entities
{
    // Teacher's branch change request; the branches (Teacher.Categories) only change with admin approval.
    // At most one Pending request per teacher (new one withdraws the old one).
    public class BranchChangeRequest
    {
        public int Id { get; set; }
        public int TeacherId { get; set; }
        public Teacher Teacher { get; set; } = null!;
        // category ids as JSON lists; the requested ones are checked again when the admin approves
        public List<int> CurrentCategoryIds { get; set; } = new();
        public List<int> RequestedCategoryIds { get; set; } = new();
        // Pending, Approved, Rejected, Cancelled
        public string Status { get; set; } = RequestStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }
}
