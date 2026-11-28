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
        public string Status { get; set; } = BranchRequestStatus.Pending;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ReviewedAt { get; set; }
    }

    public static class BranchRequestStatus
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Rejected = "Rejected";
        public const string Cancelled = "Cancelled";
    }
}
