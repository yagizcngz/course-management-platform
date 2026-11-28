using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    public interface IEnrollmentService
    {
        Task EnrollStudentAsync(int studentId, int courseId);
        Task DeleteEnrollmentAsync(int enrollmentId);
        Task<Paged<EnrollmentDto>> GetVisibleEnrollmentsAsync(int userId, bool isAdmin, PageRequest page, int? courseId = null, string? q = null);

        Task<IEnumerable<EnrollmentDto>> GetDeletedEnrollmentsAsync();
        
        Task<IEnumerable<EnrollmentDto>> GetStudentEnrollmentsAsync(int studentId);

        Task LeaveCourseAsync(int studentId, int courseId);

        Task<Dictionary<int, CourseProgress>> GetProgressAsync(int studentId, IReadOnlyCollection<int> courseIds);

        // Marks lesson as completed; when all lessons are finished, enrollment status becomes Completed
        Task<CourseProgress> CompleteLessonAsync(int studentId, int courseId, int lessonId);
        // Same, but a video lesson needs 85% watched (skipWatchCheck: the Development-only button); DomainException otherwise
        Task<CourseProgress> CompleteWatchedLessonAsync(int studentId, int courseId, int lessonId,
            double watchedSeconds, double durationSeconds, bool skipWatchCheck = false);

        // Courses completed by student (CourseCompletion): unenrolling, refund, or later added lessons do not revert this
        Task<List<int>> GetCompletedCourseIdsAsync(int studentId);
        Task<List<EdTechApi.Core.Entities.CourseCompletion>> GetCompletionsAsync(int studentId);

        // Returns user's Student record; creates on first run if teacher. Otherwise null.
        Task<EdTechApi.Core.Entities.Student?> GetOrCreateStudentForUserAsync(EdTechApi.Core.Entities.User user);
    }
}