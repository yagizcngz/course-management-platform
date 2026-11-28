using EdTechApi.Core.Exceptions;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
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

        public Task<List<StudentDto>> GetAllStudentsAsync() =>
            _context.Students.AsNoTracking().Select(StudentDto.FromEntity).ToListAsync();

        public Task<StudentDto?> GetStudentByIdAsync(int id) =>
            _context.Students.AsNoTracking().Where(s => s.Id == id).Select(StudentDto.FromEntity).FirstOrDefaultAsync();

        public async Task<StudentDto> AddStudentAsync(CreateStudentRequest request)
        {
            // The unique index also covers soft-deleted students, so the check must see them too.
            if (await _context.Students.IgnoreQueryFilters().AnyAsync(s => s.StudentNumber == request.StudentNumber))
                throw new ConflictException("Bu öğrenci numarası sistemde zaten kayıtlı. Lütfen farklı bir numara giriniz.");

            var student = new Student
            {
                FirstName = request.FirstName.Trim(),
                LastName = request.LastName.Trim(),
                Email = request.Email.Trim(),
                StudentNumber = request.StudentNumber,
                AboutMe = request.AboutMe,
                ProfilePictureUrl = request.ProfilePictureUrl
            };
            _context.Students.Add(student);
            await _context.SaveChangesAsync();
            return StudentDto.From(student);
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

        public Task<List<StudentDto>> GetDeletedStudentsAsync() =>
            _context.Students.IgnoreQueryFilters().AsNoTracking().Where(s => s.IsDeleted).Select(StudentDto.FromEntity).ToListAsync();

        public async Task<bool> UpdateStudentAsync(int id, UpdateStudentRequest request)
        {
            var student = await _context.Students.FindAsync(id);
            if (student == null) return false;

            student.FirstName = request.FirstName.Trim();
            student.LastName = request.LastName.Trim();
            student.Email = request.Email.Trim();
            student.AboutMe = request.AboutMe;
            student.ProfilePictureUrl = request.ProfilePictureUrl;
            // StudentNumber and CreatedAt stay fixed
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
