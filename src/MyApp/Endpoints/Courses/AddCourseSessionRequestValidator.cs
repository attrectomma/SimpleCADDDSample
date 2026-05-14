using FluentValidation;
using static MyApp.Endpoints.Courses.AddCourseSessionEndpoint;

namespace MyApp.Endpoints.Courses;

public sealed class AddCourseSessionRequestValidator : AbstractValidator<AddCourseSessionRequest>
{
    public AddCourseSessionRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(200);
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.EndDate)
            .NotEmpty()
            .GreaterThanOrEqualTo(x => x.StartDate)
            .WithMessage("EndDate must be on or after StartDate.");
    }
}
