using FluentValidation;
using static MyApp.Endpoints.Students.UpdateStudentAddressEndpoint;

namespace MyApp.Endpoints.Students;

public sealed class UpdateStudentAddressRequestValidator : AbstractValidator<UpdateStudentAddressRequest>
{
    public UpdateStudentAddressRequestValidator()
    {
        RuleFor(x => x.Street).NotEmpty().MaximumLength(200);
        RuleFor(x => x.City).NotEmpty().MaximumLength(100);
        RuleFor(x => x.State).MaximumLength(100);
        RuleFor(x => x.ZipCode)
            .NotEmpty()
            .MaximumLength(20)
            .Matches(@"^[A-Za-z0-9\s\-]+$")
            .WithMessage("ZipCode must contain only letters, digits, spaces, or hyphens.");
        RuleFor(x => x.Country)
            .NotEmpty()
            .Length(2)
            .Matches(@"^[A-Z]{2}$")
            .WithMessage("Country must be a valid ISO 3166-1 alpha-2 code (e.g., 'US', 'DE').");
    }
}
