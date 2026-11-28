using System.Collections.Generic;
using System.Threading.Tasks;
using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    public interface IAnnouncementService
    {
        Task<IEnumerable<AnnouncementDto>> GetActiveAnnouncementsAsync();
        Task<AnnouncementDto> AddAnnouncementAsync(string title, string content);
        // Unpublishes announcement (row is not deleted); false if not found
        Task<bool> RemoveAnnouncementAsync(int id);
    }
}
