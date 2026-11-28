namespace EdTechApi.Core.Constants
{
    // Image/video URL saved by user: only https, site's own uploads (given prefixes), or
    // embedded image in legacy rows. javascript:, http: and other schemes are not sent to other users' browsers.
    public static class SafeUrl
    {
        public const string Error = "Geçersiz bağlantı adresi.";
        // embedded photos in legacy rows (~1,5 MB image) pass; giant text embedded in every profile/course list does not pass
        public const int MaxDataImageLength = 2_000_000;

        public static bool IsAllowed(string? url, params string[] localPrefixes)
        {
            if (string.IsNullOrEmpty(url)) return true;
            if (url.StartsWith("data:image/")) return url.Length <= MaxDataImageLength;
            if (url.Length > 2048) return false;
            if (localPrefixes.Any(p => url.StartsWith(p)) && !url.Contains("..") && !url.Contains("//")) return true;
            return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        }
    }
}
