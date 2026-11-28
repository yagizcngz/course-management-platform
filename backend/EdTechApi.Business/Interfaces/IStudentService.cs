using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    public interface IStudentService
    {
        Task<Paged<StudentDto>> GetAllStudentsAsync(PageRequest page, string? q = null);
        Task<StudentDto?> GetStudentByIdAsync(int id);
        Task<StudentDto> AddStudentAsync(CreateStudentRequest request);
        Task DeleteStudentsAsync(params int[] ids);

        // Soft-deleted students, for the Reports page
        Task<List<StudentDto>> GetDeletedStudentsAsync();

        // false when there is no such student
        Task<bool> UpdateStudentAsync(int id, UpdateStudentRequest request);
    }
}
