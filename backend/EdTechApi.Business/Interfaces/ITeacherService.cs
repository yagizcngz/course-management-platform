using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    public interface ITeacherService
    {
        Task<Paged<TeacherDto>> GetAllTeachersAsync(PageRequest? page = null);
        Task<TeacherDto?> GetTeacherByIdAsync(int id);
        // Invalid or dropped-but-still-taught branches: DomainException
        Task<TeacherDto> AddTeacherAsync(TeacherRequest request);
        Task<bool> UpdateTeacherAsync(int id, TeacherRequest request);
        Task DeleteTeacherAsync(int id);

        // Returns list of soft-deleted teachers — for Reports page
        Task<List<TeacherDto>> GetDeletedTeachersAsync();

        // Branch change request: requested by teacher (replaces old pending), admin approves or rejects.
        // Errors: NotFoundException, ConflictException (already reviewed), DomainException (invalid branch or rule).
        Task<EdTechApi.Business.Services.BranchRequestView?> GetLatestBranchRequestAsync(int teacherId);
        Task<List<EdTechApi.Business.Services.BranchRequestView>> GetBranchRequestsAsync(bool pendingOnly);
        Task<EdTechApi.Business.Services.BranchRequestView> RequestBranchChangeAsync(int teacherId, IReadOnlyList<int>? requested);
        Task<bool> CancelBranchRequestAsync(int teacherId);
        Task ReviewBranchRequestAsync(int requestId, bool approve);

        // Teacher dashboard: students, graduates, sales, refunds, and earnings for logged-in teacher's courses; null if not teacher
        Task<List<CourseDto>?> GetCoursesForUserAsync(int userId);
        Task<List<EdTechApi.Business.Services.CourseAnalytics>?> GetAnalyticsForUserAsync(int userId);
        // Teacher dashboard: students and progress of a course; null if course does not belong to this teacher
        Task<List<EdTechApi.Business.Services.CourseStudentProgress>?> GetCourseStudentsForUserAsync(int userId, int courseId);
    }
}