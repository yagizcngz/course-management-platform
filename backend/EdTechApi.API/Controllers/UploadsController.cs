using EdTechApi.API.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace EdTechApi.API.Controllers
{
    // Saves small images like profile photo to disk and returns only their URL.
    // This prevents image from being carried as huge base64 text in every API request
    // (previously /api/profile/me alone reached 2-3 MB and took seconds).
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    [EnableRateLimiting("uploads")]
    public class UploadsController : ControllerBase
    {
        private readonly IWebHostEnvironment _env;

        public UploadsController(IWebHostEnvironment env)
        {
            _env = env;
        }

        private const string ImageTypeError = "Sadece jpg, png, gif veya webp dosyaları yüklenebilir.";
        private const string VideoTypeError = "Sadece mp4 veya webm videoları yüklenebilir.";
        private const long MaxImageBytes = 20_000_000;
        private const long MaxVideoBytes = 524_288_000;

        [HttpPost("profile-picture")]
        [RequestSizeLimit(MaxImageBytes)] // 20 MB upper limit
        public async Task<IActionResult> UploadProfilePicture(IFormFile file)
        {
            var webRootPath = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
            var (fileName, error) = await SaveAsync(file, FileSignature.Images, ImageTypeError,
                Path.Combine(webRootPath, "uploads", "profile-pictures"));
            // Frontend combines this relative URL with API address and uses it as <img src>
            return error ?? Ok(new { url = $"/uploads/profile-pictures/{fileName}" });
        }

        // Course cover image upload (admin/instructor who can edit course). On edit screen there is also option
        // to paste external link; this endpoint is only for "dosya yükle" option.
        [HttpPost("course-image")]
        [Authorize(Roles = RoleNames.AdminsAndTeachers)]
        [RequestSizeLimit(MaxImageBytes)] // 20 MB upper limit
        public async Task<IActionResult> UploadCourseImage(IFormFile file)
        {
            var webRootPath = _env.WebRootPath ?? Path.Combine(_env.ContentRootPath, "wwwroot");
            var (fileName, error) = await SaveAsync(file, FileSignature.Images, ImageTypeError,
                Path.Combine(webRootPath, "uploads", "course-images"));
            return error ?? Ok(new { url = $"/uploads/course-images/{fileName}" });
        }

        // Lesson video upload. File is saved outside wwwroot; LessonsController serves it with signed URL.
        [HttpPost("video")]
        [Authorize(Roles = RoleNames.AdminsAndTeachers)]
        [RequestSizeLimit(MaxVideoBytes)] // 500 MB
        [RequestFormLimits(MultipartBodyLengthLimit = MaxVideoBytes)]
        public async Task<IActionResult> UploadVideo(IFormFile file)
        {
            var (fileName, error) = await SaveAsync(file, FileSignature.Videos, VideoTypeError,
                VideoUrlSigner.FolderPath(_env));
            return error ?? Ok(new { url = $"{VideoUrlSigner.Prefix}{fileName}" });
        }

        // Size limit is enforced via RequestSizeLimit before reading body. Extension must be in allowlist, reported MIME type must match extension, and first bytes of file must match both; images
        // are also scanned for embedded HTML/script. File is saved with random name, client-provided name is never used.
        private static async Task<(string? FileName, IActionResult? Error)> SaveAsync(IFormFile? file,
            IReadOnlyDictionary<string, string> allowed, string typeError, string folder)
        {
            if (file == null || file.Length == 0)
                return (null, new BadRequestObjectResult("Dosya seçilmedi."));

            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.TryGetValue(extension, out var mime)
                || !string.Equals(file.ContentType, mime, StringComparison.OrdinalIgnoreCase))
                return (null, new BadRequestObjectResult(typeError));

            var head = new byte[FileSignature.HeaderLength];
            await using (var probe = file.OpenReadStream())
            {
                var read = await probe.ReadAtLeastAsync(head, head.Length, throwOnEndOfStream: false);
                if (!FileSignature.HeaderMatches(extension, head.AsSpan(0, read)))
                    return (null, new BadRequestObjectResult(typeError));
            }

            if (allowed == FileSignature.Images)
            {
                using var buffer = new MemoryStream((int)file.Length);
                await file.CopyToAsync(buffer);
                if (FileSignature.ContainsMarkup(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)))
                    return (null, new BadRequestObjectResult(typeError));
            }

            Directory.CreateDirectory(folder);
            var fileName = $"{Guid.NewGuid()}{extension}";
            await using (var stream = new FileStream(Path.Combine(folder, fileName), FileMode.CreateNew))
            {
                await file.CopyToAsync(stream);
            }
            return (fileName, null);
        }
    }
}