using System.Text.RegularExpressions;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using EdTechApi.Core.Entities;
using EdTechApi.Core.Exceptions;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;

namespace EdTechApi.Business.Services
{
    public class AccountService : IAccountService
    {
        public const int MinPasswordLength = 8; // registration and password change use the same rule
        private const int MinTeacherBio = 40;
        public const int MaxTeacherBio = 2000;

        private readonly AppDbContext _context;

        public AccountService(AppDbContext context)
        {
            _context = context;
        }

        // Letters, digits, _ . - and 3-30 characters. "@" forbidden: since login is also by email, if someone else's email
        // becomes a username, two accounts will match the same input.
        public static string? UsernameError(string? username) =>
            Regex.IsMatch(username ?? "", @"^[\p{L}\p{N}_.\-]{3,30}$") ? null : "Geçerli bir kullanıcı adı giriniz.";

        public async Task<User> CreateAsync(NewAccount account)
        {
            if (account.Role is not (UserRoles.Student or UserRoles.Teacher or UserRoles.Admin))
                throw new DomainException("Geçersiz rol.");
            if (string.IsNullOrWhiteSpace(account.FirstName) || string.IsNullOrWhiteSpace(account.LastName))
                throw new DomainException("Ad ve soyad zorunludur.");
            await ValidateAsync(account);
            account = account with
            {
                FirstName = account.FirstName.Trim(), LastName = account.LastName.Trim(), Username = (account.Username ?? "").Trim(),
                Email = (account.Email ?? "").Trim()
            };
            // a teacher's branches are optional here, but each one picked must be a category
            var branches = account.Role == UserRoles.Teacher && account.CategoryIds is { Count: > 0 }
                ? await CategoryLookup.ByIdsAsync(_context, account.CategoryIds)
                : new List<Category>();
            return await SaveAsync(account, null, null, branches);
        }

        public async Task<User> RegisterAsync(NewAccount account, bool applyAsTeacher, IReadOnlyList<int>? categoryIds, string? aboutMe)
        {
            account = account with { Role = UserRoles.Student, CategoryIds = null };
            await ValidateAsync(account);
            if (!applyAsTeacher) return await SaveAsync(account, null, null, null);

            // the branches must be existing categories, the bio as long as a short resume
            var branches = await CategoryLookup.ByIdsAsync(_context, categoryIds);
            aboutMe = aboutMe?.Trim();
            if (string.IsNullOrEmpty(aboutMe) || aboutMe.Length < MinTeacherBio)
                throw new DomainException($"Eğitmen başvurusu için en az {MinTeacherBio} karakterlik bir özgeçmiş yazın.");
            if (aboutMe.Length > MaxTeacherBio)
                throw new DomainException($"Özgeçmiş en fazla {MaxTeacherBio} karakter olabilir.");
            return await SaveAsync(account, aboutMe, new TeacherApplication { CategoryIds = branches.Select(c => c.Id).ToList(), AboutMe = aboutMe }, null);
        }

        private async Task ValidateAsync(NewAccount account)
        {
            if (!EmailRule.IsValid(account.Email))
                throw new DomainException(EmailRule.Error);
            if (string.IsNullOrWhiteSpace(account.Username))
                throw new DomainException("Kullanıcı adı zorunludur.");
            if (UsernameError(account.Username) is { } usernameError)
                throw new DomainException(usernameError);
            if ((account.Password ?? "").Length < MinPasswordLength)
                throw new DomainException($"Şifre en az {MinPasswordLength} karakter olmalıdır.");
            if (await _context.Users.AnyAsync(u => u.Username == account.Username))
                throw new DomainException("Bu kullanıcı adı zaten alınmış.");
            if (await _context.Users.AnyAsync(u => u.Email == account.Email))
                throw new DomainException("Bu e-posta adresi zaten kullanımda.");
        }

        // The login and its role's profile (student or teacher) are created in a single transaction
        private async Task<User> SaveAsync(NewAccount account, string? aboutMe, TeacherApplication? application, List<Category>? branches)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            var user = new User
            {
                Username = account.Username,
                Password = BCrypt.Net.BCrypt.HashPassword(account.Password),
                Role = account.Role,
                FirstName = account.FirstName,
                LastName = account.LastName,
                Email = account.Email,
                AboutMe = aboutMe
            };
            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            if (account.Role == UserRoles.Student)
            {
                var student = new Student { FirstName = account.FirstName, LastName = account.LastName, Email = account.Email, UserId = user.Id };
                _context.Students.Add(student);
                await _context.SaveChangesAsync();
                student.StudentNumber = MemberNumber.For(student.Id);
                if (application != null)
                {
                    application.UserId = user.Id;
                    _context.TeacherApplications.Add(application);
                }
                await _context.SaveChangesAsync();
            }
            else if (account.Role == UserRoles.Teacher)
            {
                var teacher = new Teacher
                {
                    FirstName = account.FirstName, LastName = account.LastName, Email = account.Email, UserId = user.Id,
                    Categories = branches ?? new List<Category>()
                };
                _context.Teachers.Add(teacher);
                await _context.SaveChangesAsync();
                teacher.TeacherNumber = MemberNumber.For(teacher.Id);
                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            return user;
        }
    }
}
