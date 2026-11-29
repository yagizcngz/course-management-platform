using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using FluentValidation;

namespace EdTechApi.Business.ValidationRules
{
    // Branch ids are checked against the categories in TeacherService; the picture URL in the controller (PictureUrl).
    public class TeacherRequestValidator : AbstractValidator<TeacherRequest>
    {
        public TeacherRequestValidator()
        {
            RuleFor(t => t.FirstName).NotEmpty().WithMessage("Öğretmen adı boş bırakılamaz.");
            RuleFor(t => t.LastName).NotEmpty().WithMessage("Öğretmen soyadı boş bırakılamaz.");
            RuleFor(t => t.Email).Must(EmailRule.IsValid).WithMessage(EmailRule.Error);
            RuleFor(t => t.CategoryIds).NotEmpty().WithMessage("En az bir branş seçin.");
        }
    }
}
