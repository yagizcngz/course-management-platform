using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;

namespace EdTechApi.Business.Interfaces
{
    public interface ICourseService
    {
        Task<Paged<CourseDto>> GetAllCoursesAsync(string? search = null, string? category = null, bool? isFeatured = null, PageRequest? page = null);
        Task<IEnumerable<CourseDto>> GetPopularCoursesAsync(int count);
        // Catalog showcase (most popular, trending, rising): active enrollment counts per course
        Task<List<EdTechApi.Business.Services.CourseStats>> GetCourseStatsAsync();
        Task<CourseDto?> GetCourseByIdAsync(int id);

        // Star rating (1-5): given by enrolled or completed student; summary average, count, and student's own rating
        Task<EdTechApi.Business.Services.CourseRatingSummary> GetRatingAsync(int courseId, int? studentId);
        Task<EdTechApi.Business.Services.CourseRatingSummary> RateAsync(int studentId, int courseId, int stars);
        Task<EdTechApi.Business.Services.CourseRatingSummary> RemoveRatingAsync(int studentId, int courseId);
        // Invalid category or a teacher outside that category: DomainException
        Task<Course> AddCourseAsync(EdTechApi.Core.DTOs.CourseRequest request);
        Task<bool> UpdateCourseAsync(int id, EdTechApi.Core.DTOs.CourseRequest request);
        Task DeleteCourseAsync(int id);

        Task<IEnumerable<CourseDto>> GetDeletedCoursesAsync();

        // Recommended courses student is not yet enrolled in
        Task<IEnumerable<CourseDto>> GetRecommendedCoursesAsync(int studentId, int count);
    }
}