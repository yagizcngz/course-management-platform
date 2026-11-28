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

        public Task<Paged<StudentDto>> GetAllStudentsAsync(PageRequest page, string? q = null) =>
            Matching(_context.Students.AsNoTracking(), q).OrderBy(s => s.Id).Select(StudentDto.FromEntity).ToPagedAsync(page);

        // Search box of the student lists: full name, number or e-mail contains the text (the column collation decides case).
        public static IQueryable<Student> Matching(IQueryable<Student> students, string? q)
        {
            q = q?.Trim();
            return string.IsNullOrEmpty(q) ? students : students.Where(s =>
                (s.FirstName + " " + s.LastName).Contains(q) || s.StudentNumber.Contains(q) || s.Email.Contains(q));
        }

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

                // the login account is closed: username released, wallet history kept
                await AccountRetirement.RetireAccountOfAsync(_context, student.UserId);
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
