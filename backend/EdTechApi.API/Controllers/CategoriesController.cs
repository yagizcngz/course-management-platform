using EdTechApi.API.Helpers;
using EdTechApi.Business.Interfaces;
using EdTechApi.Core.DTOs;
using EdTechApi.DataAccess.Context;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EdTechApi.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CategoriesController : ControllerBase
    {
        private readonly ICategoryService _categories;
        private readonly AppDbContext _context;

        public CategoriesController(ICategoryService categories, AppDbContext context)
        {
            _categories = categories;
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll() => Ok(await _categories.GetAllAsync());

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id) =>
            await _categories.GetByIdAsync(id) is { } category ? Ok(category) : NotFound("Kategori bulunamadı.");

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost]
        public async Task<IActionResult> CreateCategory([FromBody] CategoryRequest request)
        {
            var category = await _categories.CreateAsync(request);
            return CreatedAtAction(nameof(GetById), new { id = category.Id }, category);
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] CategoryRequest request) =>
            Ok(await _categories.UpdateAsync(id, request));

        [Authorize(Roles = RoleNames.Admins)]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            await _categories.DeleteAsync(id);
            return Ok(new { message = "Kategori başarıyla silindi." });
        }

        [Authorize(Roles = RoleNames.Admins)]
        [HttpPost("seed")]
        public IActionResult SeedDefaultCategories()
        {
            // adds missing ones, updates empty/old short descriptions (list: BranchOptions.Defaults)
            var count = EdTechApi.API.Helpers.CatalogSeed.SeedCategories(_context);
            return Ok(new { message = $"{count} varsayılan kategori eklendi." });
        }
    }
}
