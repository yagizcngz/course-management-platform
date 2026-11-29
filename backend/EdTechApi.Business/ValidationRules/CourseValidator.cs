using EdTechApi.Core.Constants;
using EdTechApi.Core.DTOs;
using FluentValidation;

namespace EdTechApi.Business.ValidationRules
{
    // Field rules; the category list and the teacher (filled in by the controller for teachers) are checked in CourseService.
    public class CourseValidator : AbstractValidator<CourseRequest>
    {
        public CourseValidator()
        {
            RuleFor(c => c.Title).NotEmpty().WithMessage("Kurs başlığı boş bırakılamaz.");
            RuleFor(c => c.Title).MaximumLength(200).WithMessage("Kurs başlığı en fazla 200 karakter olabilir.");
            RuleFor(c => c.Description).MaximumLength(20000).WithMessage("Kurs açıklaması en fazla 20000 karakter olabilir.");
            RuleFor(c => c.ImageUrl).Must(u => SafeUrl.IsAllowed(u, "/uploads/")).WithMessage(SafeUrl.Error);
            RuleFor(c => c.MaxCapacity).GreaterThan(0).WithMessage("Kurs kapasitesi 0'dan büyük olmalıdır.");
            RuleFor(c => c.Price).GreaterThanOrEqualTo(0).WithMessage("Kurs ücreti negatif olamaz.");
            RuleFor(c => c.CategoryId).GreaterThan(0).WithMessage("Kurs kategorisi seçilmelidir.");
            RuleFor(c => c.Level).Must(l => string.IsNullOrWhiteSpace(l) || l is "Beginner" or "Intermediate" or "Advanced")
                .WithMessage("Geçersiz seviye. Beginner, Intermediate veya Advanced olmalı.");
            RuleFor(c => c.Topic).Must(t => (t?.Trim().Length ?? 0) <= 60).WithMessage("Konu en fazla 60 karakter olabilir.");
        }
    }
}
