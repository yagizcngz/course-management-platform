using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using FluentValidation;

namespace EdTechApi.Business.ValidationRules
{
    // The picture URL is checked in the controller (PictureUrl), which knows the API's own origin.
    public class UpdateStudentRequestValidator : AbstractValidator<UpdateStudentRequest>
    {
        public UpdateStudentRequestValidator()
        {
            RuleFor(s => s.FirstName).NotEmpty().WithMessage("Öğrenci adı boş bırakılamaz.");
            RuleFor(s => s.LastName).NotEmpty().WithMessage("Öğrenci soyadı boş bırakılamaz.");
            RuleFor(s => s.Email).Must(EmailRule.IsValid).WithMessage(EmailRule.Error);
        }
    }

    public class CreateStudentRequestValidator : AbstractValidator<CreateStudentRequest>
    {
        public CreateStudentRequestValidator()
        {
            Include(new UpdateStudentRequestValidator());
            RuleFor(s => s.StudentNumber)
                .NotEmpty().WithMessage("Öğrenci numarası boş bırakılamaz.")
                .Length(9).WithMessage("Öğrenci numarası tam 9 haneli olmalıdır.");
        }
    }
}
