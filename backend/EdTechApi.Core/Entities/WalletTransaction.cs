namespace EdTechApi.Core.Entities
{
    // Wallet transaction. Amount is the impact on user balance: TopUp/Earning positive, Purchase negative.
    public class WalletTransaction
    {
        public int Id { get; set; }
        public int UserId { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public User? User { get; set; }
        public decimal Amount { get; set; }
        public string Type { get; set; } = string.Empty; // TopUp | Purchase | Earning | Refund | EarningReversal
        public int? CourseId { get; set; }
        // Which purchase Earning/Refund/EarningReversal belongs to (for refund calculation)
        public int? RelatedTransactionId { get; set; }
        public string? Description { get; set; }
        // Idempotency key for TopUp: payment provider's payment ID or client's Idempotency-Key. Per user
        // unique; a second request with the same key (network retry, webhook resend) does not increase balance a second time.
        public string? Reference { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
