using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;

namespace EdTechApi.Business.Interfaces
{
    // Creates logins together with their student or teacher profile. Broken rules throw DomainException.
    public interface IAccountService
    {
        // Admin panel: a student, teacher or admin account; names are required
        Task<User> CreateAsync(NewAccount account);
        // Public sign-up: always a student. A teacher applicant also files an application for admin approval.
        Task<User> RegisterAsync(NewAccount account, bool applyAsTeacher, IReadOnlyList<int>? categoryIds, string? aboutMe);
    }
}
