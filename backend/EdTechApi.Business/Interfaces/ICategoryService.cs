using EdTechApi.Core.DTOs;

namespace EdTechApi.Business.Interfaces
{
    // Errors: NotFoundException, DomainException (duplicate name, category still in use)
    public interface ICategoryService
    {
        Task<List<CategoryDto>> GetAllAsync();
        Task<CategoryDto?> GetByIdAsync(int id);
        Task<CategoryDto> CreateAsync(CategoryRequest request);
        Task<CategoryDto> UpdateAsync(int id, CategoryRequest request);
        Task DeleteAsync(int id);
    }
}
