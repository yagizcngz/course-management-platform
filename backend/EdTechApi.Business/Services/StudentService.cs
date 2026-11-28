using EdTechApi.Core.Exceptions;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Entities;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class StudentService : IStudentService
    {
        private readonly AppDbContext _context;

        public StudentService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Student>> GetAllStudentsAsync()
        {
            return await _context.Students.AsNoTracking().ToListAsync();
        }

        public async Task<Student?> GetStudentByIdAsync(int id)
        {
            return await _context.Students.FindAsync(id);
        }

        public async Task AddStudentAsync(Student student)
        {
            // The unique index also covers soft-deleted students, so the check must see them too.
            bool isNumberExist = await _context.Students.IgnoreQueryFilters().AnyAsync(s => s.StudentNumber == student.StudentNumber);
            
            if (isNumberExist)
            {
                // Throw an exception if present, which the Controller will catch
                throw new ConflictException("Bu öğrenci numarası sistemde zaten kayıtlı. Lütfen farklı bir numara giriniz.");
            }

            await _context.Students.AddAsync(student);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteStudentsAsync(params int[] ids)
        {
            // Student record is soft-deleted, not hard-deleted: row remains in DB,
            // only marked IsDeleted=true. That way the Reports page can show actual
            // deleted-student count. Single SaveChanges: either all are deleted or none.
            foreach (var id in ids)
            {
                var student = await _context.Students.FindAsync(id);
                if (student == null) continue;
                student.IsDeleted = true;
                student.DeletedAt = DateTime.UtcNow;

                // Associated login account is closed (AccountRetirement): username is released, wallet history remains.
                if (student.UserId.HasValue)
                {
                    var user = await _context.Users.FindAsync(student.UserId.Value);
                    if (user != null)
                    {
                        student.UserId = null;
                        await AccountRetirement.RetireAsync(_context, user);
                    }
                }
            }
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<Student>> GetDeletedStudentsAsync()
        {
            return await _context.Students
                .IgnoreQueryFilters()
                .Where(s => s.IsDeleted)
                .ToListAsync();
        }

            public async Task<bool> UpdateStudentAsync(int id, Student updatedStudent)
{
    var student = await _context.Students.FindAsync(id);
    if (student == null)
    {
        return false;
    }

    student.FirstName = updatedStudent.FirstName;
    student.LastName = updatedStudent.LastName;
    student.Email = updatedStudent.Email;
    student.AboutMe = updatedStudent.AboutMe;
    student.ProfilePictureUrl = updatedStudent.ProfilePictureUrl;
    // Intentionally not touching StudentNumber and CreatedAt — these must remain fixed

    await _context.SaveChangesAsync();
    return true;
}
    }
}