namespace EdTechApi.Core.Entities
{
    public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = string.Empty;
        // password hash is never exposed in any response (even when serialized with related entities)
        [System.Text.Json.Serialization.JsonIgnore]
        public string Password { get; set; } = string.Empty;

        // Fields
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty; // Added

        public string Role { get; set; } = "User";
        public string? AboutMe { get; set; }
        public string? ProfilePictureUrl { get; set; }
        
        // Setting fields
        public bool IsProfilePublic { get; set; } = true;
        public bool ReceiveEmailNotifications { get; set; } = true;

        // Wallet balance (simulated; no real payment). Transactions are in WalletTransactions.
        public decimal Balance { get; set; }

        // Featured badge IDs on profile (comma-separated, max 5); if empty, first 5 earned badges are shown
        public string? FeaturedBadges { get; set; }

        // Timestamp when account was closed (Role = "Deleted"); retention period is counted from this
        public DateTime? DeletedAt { get; set; }
    }
}