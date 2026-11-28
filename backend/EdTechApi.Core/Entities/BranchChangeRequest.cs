using EdTechApi.Core.Constants;
namespace EdTechApi.Core.Entities
{
    // Teacher's branch change request; Teacher.Branch only changes with admin approval.
    // At most one Pending request per teacher (new one withdraws the old one).
    public class BranchChangeRequest
    {
        public int Id { get; set; }
        public int TeacherId { get; set; }
        public Teacher Teacher { get; set; } = null!;
        public string? CurrentBranch { get; set; }
        public string RequestedBranch { get; set; } = string.Empty;
        // Pending, Approved, Rejected, Cancelled
        public string Status { get; set; } = RequestStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }
}
