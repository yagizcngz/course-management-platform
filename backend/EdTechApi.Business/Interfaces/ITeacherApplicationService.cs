using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    // Teacher applications filed at sign-up; only admins list and decide them
    public interface ITeacherApplicationService
    {
        // pending first, newest first
        Task<Paged<TeacherApplicationDto>> GetAllAsync(PageRequest page, string? q = null);
        // Makes the applicant a teacher: role, teacher profile (restored or new, numbered), student profile retired
        Task ApproveAsync(int id);
        Task RejectAsync(int id);
    }
}
