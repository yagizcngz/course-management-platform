using EdTechApi.Core.Constants;
using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.DataAccess.Context;
using Microsoft.EntityFrameworkCore;
using EdTechApi.Core.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EdTechApi.API.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class StudentsController : ControllerBase
    {
        private readonly IStudentService _studentService;
        private readonly AppDbContext _context;

        public StudentsController(IStudentService studentService, AppDbContext context)
        {
            _studentService = studentService;
            _context = context;
        }

        // Admin sees everyone, teacher sees only students in their own courses; students cannot see the list.
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (User.IsAdmin()) return Ok(await _studentService.GetAllStudentsAsync());
            if (!User.IsInRole(UserRoles.Teacher)) return StatusCode(403, "Öğrenci listesini görme yetkiniz yok.");
            // instructor cannot see their students' emails (same rule as instructor analytics)
            var mine = await StudentsOfMyCourses().AsNoTracking().ToListAsync();
            foreach (var s in mine) s.Email = "";
            return Ok(mine);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var student = await _studentService.GetStudentByIdAsync(id);
            if (student == null)
            {
                return NotFound("Öğrenci bulunamadı.");
            }
            var isSelf = student.UserId != null && student.UserId == User.GetUserId();
            var isMyStudent = User.IsInRole(UserRoles.Teacher) && await StudentsOfMyCourses().AnyAsync(s => s.Id == id);
            if (!User.IsAdmin() && !isSelf && !isMyStudent) return StatusCode(403, "Bu öğrenciyi görme yetkiniz yok.");
            if (!User.IsAdmin() && !isSelf)
            {
                _context.Entry(student).State = EntityState.Detached;
                student.Email = "";
            }
            return Ok(student);
        }

        private IQueryable<Student> StudentsOfMyCourses()
        {
            var userId = User.GetUserId();
            return _context.Students.Where(s => s.Enrollments.Any(e =>
                e.Course.Teacher != null && e.Course.Teacher.UserId != null && e.Course.Teacher.UserId == userId));
        }


        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost]
        public async Task<IActionResult> CreateStudent([FromBody] Student newStudent)
        {
            // Ignore relationship/system fields from body (over-posting)
            newStudent.Id = 0; newStudent.User = null; newStudent.UserId = null; newStudent.IsDeleted = false;
            newStudent.Enrollments = new List<Enrollment>();
            try
            {
                await _studentService.AddStudentAsync(newStudent);
                return CreatedAtAction(nameof(GetById), new { id = newStudent.Id }, newStudent);
            }
            catch (InvalidOperationException ex)
            {
                // Catch uniqueness error from service and forward to UI
                return BadRequest(ex.Message);
            }
        }
        
        [Authorize(Roles = RoleNames.Admins)]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateStudent(int id, [FromBody] Student updatedStudent)
        {
            var success = await _studentService.UpdateStudentAsync(id, updatedStudent);
            if (!success)
            {
                return NotFound("Öğrenci bulunamadı.");
            }
            return NoContent();
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteStudent(int id)
        {
            await _studentService.DeleteStudentsAsync(id);
            return NoContent();
        }

        // Soft-deleted students — for "Silinen Öğrenciler" card on Reports page
        [Authorize(Roles = RoleNames.Admins)]
        [HttpGet("deleted")]
        public async Task<IActionResult> GetDeletedStudents()
        {
            var deleted = await _studentService.GetDeletedStudentsAsync();
            return Ok(deleted);
        }
        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("bulk-delete")]
        public async Task<IActionResult> DeleteMultipleStudents([FromBody] List<int> ids)
        {
            if (ids == null || !ids.Any()) return BadRequest("Silinecek öğrenci seçilmedi.");

            await _studentService.DeleteStudentsAsync([.. ids]);
            return Ok();
        }
    }
}
