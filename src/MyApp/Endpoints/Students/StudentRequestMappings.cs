using MyApp.Domain.Students;
using static MyApp.Endpoints.Students.RegisterStudentEndpoint;
using static MyApp.Endpoints.Students.UpdateStudentAddressEndpoint;

namespace MyApp.Endpoints.Students;

public static class StudentRequestMappings
{
    extension(RegisterStudentRequest request)
    {
        public Address ToAddress() => new(
            Street.From(request.Street),
            City.From(request.City),
            request.State is not null ? State.From(request.State) : null,
            ZipCode.From(request.ZipCode),
            Country.From(request.Country));
    }

    extension(UpdateStudentAddressRequest request)
    {
        public Address ToAddress() => new(
            Street.From(request.Street),
            City.From(request.City),
            request.State is not null ? State.From(request.State) : null,
            ZipCode.From(request.ZipCode),
            Country.From(request.Country));
    }
}
