using System.ComponentModel.DataAnnotations;

namespace EdTechApi.Core.Constants
{
    // One e-mail address check for sign-up, password reset, e-mail change, support and the admin forms.
    public static class EmailRule
    {
        public const string Error = "Geçerli bir e-posta adresi giriniz.";
        private static readonly EmailAddressAttribute Attribute = new();

        // EmailAddressAttribute lets null through (it leaves that to [Required]); an address is required here
        public static bool IsValid(string? email) => !string.IsNullOrWhiteSpace(email) && Attribute.IsValid(email);
    }
}
