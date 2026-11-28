using EdTechApi.Core.Constants;

namespace EdTechApi.API.Helpers
{
    public static class PictureUrl
    {
        // Profile pictures are saved as absolute URLs on this API (plain http in development): the own origin is
        // stripped so they pass as /uploads/ paths; anything else must be https (SafeUrl).
        public static bool IsAllowed(HttpRequest request, string? url)
        {
            var ownOrigin = $"{request.Scheme}://{request.Host}";
            if (url != null && url.StartsWith(ownOrigin + "/")) url = url[ownOrigin.Length..];
            return SafeUrl.IsAllowed(url, "/uploads/");
        }
    }
}
