using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;

namespace EdTechApi.Business.Interfaces
{
    // Badge data for the own profile and public profile cards
    public interface IProfileStatsService
    {
        Task<LearningStats?> LearningAsync(int? studentId);
        Task<TeachingStats?> TeachingAsync(Teacher? teacher);
        Task<SocialStats> SocialAsync(int userId);
    }
}
