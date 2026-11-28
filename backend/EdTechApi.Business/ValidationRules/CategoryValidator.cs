using EdTechApi.Core.DTOs;
using FluentValidation;

namespace EdTechApi.Business.ValidationRules
{
    public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
    {
        // also the column length (AppDbContext)
        public const int MaxNameLength = 100;

        public CategoryRequestValidator()
        {
            RuleFor(c => c.Name).NotEmpty().WithMessage("Kategori adı boş olamaz.");
            RuleFor(c => c.Name).Must(n => (n?.Trim().Length ?? 0) <= MaxNameLength)
                .WithMessage("Kategori adı en fazla 100 karakter olabilir.");
        }
    }
}
