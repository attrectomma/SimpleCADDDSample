using FluentValidation;
using static MyApp.Endpoints.Courses.CreateCourseEndpoint;

namespace MyApp.Endpoints.Courses;

public sealed class CreateCourseRequestValidator : AbstractValidator<CreateCourseRequest>
{
    public CreateCourseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(2000);
        RuleFor(x => x.MaxCapacity).InclusiveBetween(1, 500);
    }
}
