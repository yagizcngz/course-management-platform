using EdTechApi.Core.Entities;

namespace EdTechApi.Business.Interfaces
{
    public interface ITeacherService
    {
        Task<IEnumerable<Teacher>> GetAllTeachersAsync();
        Task<Teacher?> GetTeacherByIdAsync(int id);
        Task AddTeacherAsync(Teacher teacher);
        Task<bool> UpdateTeacherAsync(int id, Teacher updatedTeacher);
        Task DeleteTeacherAsync(int id);

        // Returns list of soft-deleted teachers — for Reports page
        Task<IEnumerable<Teacher>> GetDeletedTeachersAsync();

        // Branch change request: requested by teacher (replaces old pending), admin approves or rejects.
        // Errors: KeyNotFoundException (not found), ArgumentException (invalid branch), InvalidOperationException (rule).
        Task<EdTechApi.Business.Services.BranchRequestView?> GetLatestBranchRequestAsync(int teacherId);
        Task<List<EdTechApi.Business.Services.BranchRequestView>> GetBranchRequestsAsync(bool pendingOnly);
        Task<EdTechApi.Business.Services.BranchRequestView> RequestBranchChangeAsync(int teacherId, string? requested);
        Task<bool> CancelBranchRequestAsync(int teacherId);
        Task ReviewBranchRequestAsync(int requestId, bool approve);

        // Teacher dashboard: students, graduates, sales, refunds, and earnings for logged-in teacher's courses; null if not teacher
        Task<List<EdTechApi.Business.Services.CourseAnalytics>?> GetAnalyticsForUserAsync(int userId);
        // Teacher dashboard: students and progress of a course; null if course does not belong to this teacher
        Task<List<EdTechApi.Business.Services.CourseStudentProgress>?> GetCourseStudentsForUserAsync(int userId, int courseId);
    }
}