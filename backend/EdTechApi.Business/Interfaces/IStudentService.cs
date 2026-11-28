using EdTechApi.Core.Entities;

namespace EdTechApi.Business.Interfaces
{
    public interface IStudentService
    {
        Task<IEnumerable<Student>> GetAllStudentsAsync();
        Task<Student?> GetStudentByIdAsync(int id);
        Task AddStudentAsync(Student student);
        Task DeleteStudentsAsync(params int[] ids);

        // Returns list of soft-deleted students — for Reports page
        Task<IEnumerable<Student>> GetDeletedStudentsAsync();

        // Finds Student record matching logged-in user's name (same approach as first-last name
        // logic in Enrollment matching, because there is no FK between User <-> Student yet)
        Task<bool> UpdateStudentAsync(int id, Student updatedStudent);
    }
}