namespace EdTechApi.Core.Constants
{
    // Status of teacher applications, teaching requests, branch change requests and friendships.
    public static class RequestStatus
    {
        public const string Pending = "Pending";
        public const string Accepted = "Accepted"; // teaching requests, friendships
        public const string Approved = "Approved"; // teacher applications, branch requests
        public const string Rejected = "Rejected";
        public const string Cancelled = "Cancelled"; // branch requests replaced by a newer one
    }

    // WalletTransaction.Type
    public static class WalletTransactionTypes
    {
        public const string TopUp = "TopUp";
        public const string Purchase = "Purchase";
        public const string Refund = "Refund";
        public const string Earning = "Earning";
        public const string EarningReversal = "EarningReversal";
    }

    // Enrollment.Status (the UI shows its own label for each code).
    public static class EnrollmentStatus
    {
        public const string InProgress = "InProgress";
        public const string Completed = "Completed";
    }
}
