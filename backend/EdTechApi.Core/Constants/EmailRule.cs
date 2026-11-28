using System.ComponentModel.DataAnnotations;

namespace EdTechApi.Core.Constants
{
    // One e-mail address check for sign-up, password reset, e-mail change, support and the admin forms.
    public static class EmailRule
    {
        public const string Error = "Geçerli bir e-posta adresi giriniz.";
        // RFC 5321 path limit; also the column length of every e-mail column
        public const int MaxLength = 254;
        private static readonly EmailAddressAttribute Attribute = new();

        // EmailAddressAttribute lets null through (it leaves that to [Required]); an address is required here
        public static bool IsValid(string? email) =>
            !string.IsNullOrWhiteSpace(email) && email.Length <= MaxLength && Attribute.IsValid(email);
    }
}
