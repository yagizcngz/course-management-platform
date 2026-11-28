using EdTechApi.Core.DTOs;
using FluentValidation;

namespace EdTechApi.Business.ValidationRules
{
    public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
    {
        public CategoryRequestValidator()
        {
            RuleFor(c => c.Name).NotEmpty().WithMessage("Kategori adı boş olamaz.");
        }
    }
}
