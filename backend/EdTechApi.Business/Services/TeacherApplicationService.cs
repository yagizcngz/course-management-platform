using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class TeacherApplicationService : ITeacherApplicationService
    {
        private readonly AppDbContext _context;

        public TeacherApplicationService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<List<TeacherApplicationDto>> GetAllAsync() =>
            await _context.TeacherApplications.AsNoTracking()
                .OrderBy(a => a.Status != RequestStatus.Pending).ThenByDescending(a => a.CreatedAt)
                .Select(a => new TeacherApplicationDto(a.Id, a.UserId, a.User.Username, a.User.FirstName + " " + a.User.LastName,
                    a.User.Email, a.Branch, a.AboutMe, a.Status, a.CreatedAt))
                .ToListAsync();

        public async Task ApproveAsync(int id)
        {
            var app = await PendingAsync(id);

            // two saves are needed for the new profile number; a failure in between leaves no partial approval
            await using var tx = await _context.Database.BeginTransactionAsync();
            var user = app.User;
            if (user.Role == UserRoles.Student) user.Role = UserRoles.Teacher;
            if (string.IsNullOrWhiteSpace(user.AboutMe)) user.AboutMe = app.AboutMe;

            // a previously deleted teacher profile is restored, otherwise one is created from the application
            var teacher = await _context.Teachers.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.UserId == user.Id);
            if (teacher == null)
            {
                teacher = new Teacher
                {
                    FirstName = user.FirstName, LastName = user.LastName, Email = user.Email, UserId = user.Id,
                    Branch = app.Branch, AboutMe = app.AboutMe, ProfilePictureUrl = user.ProfilePictureUrl,
                    CreatedAt = DateTime.UtcNow
                };
                _context.Teachers.Add(teacher);
                await _context.SaveChangesAsync();
                teacher.TeacherNumber = MemberNumber.For(teacher.Id);
            }
            else
            {
                teacher.IsDeleted = false;
                teacher.DeletedAt = null;
                if (string.IsNullOrWhiteSpace(teacher.Branch)) teacher.Branch = app.Branch;
                if (string.IsNullOrWhiteSpace(teacher.AboutMe)) teacher.AboutMe = app.AboutMe;
            }

            // an account has one role: the student profile made at sign-up is retired and unlinked, otherwise deleting
            // the account (deleting the teacher also removes the User) hits the Students -> Users foreign key
            foreach (var s in await _context.Students.IgnoreQueryFilters().Where(s => s.UserId == user.Id).ToListAsync())
            {
                s.UserId = null;
                s.IsDeleted = true;
                s.DeletedAt ??= DateTime.UtcNow;
            }

            Decide(app, RequestStatus.Approved);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();
        }

        public async Task RejectAsync(int id)
        {
            Decide(await PendingAsync(id), RequestStatus.Rejected);
            await _context.SaveChangesAsync();
        }

        private async Task<TeacherApplication> PendingAsync(int id)
        {
            var app = await _context.TeacherApplications.Include(a => a.User).FirstOrDefaultAsync(a => a.Id == id)
                ?? throw new NotFoundException("Başvuru bulunamadı.");
            if (app.Status != RequestStatus.Pending) throw new DomainException("Başvuru zaten sonuçlandırılmış.");
            return app;
        }

        private static void Decide(TeacherApplication app, string status)
        {
            app.Status = status;
            app.ReviewedAt = DateTime.UtcNow;
        }
    }
}
