using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Student;

public sealed class RegisterStudentValidationTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task RegisterStudent_NullBody_Returns400()
    {
        var response = await Client.PostAsync("/api/students", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_EmptyStreet_Returns400()
    {
        var request = new { Street = "", City = "NYC", ZipCode = "10001", Country = "US" };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_StreetExceeds200Chars_Returns400()
    {
        var request = new
        {
            Street = new string('A', 201),
            City = "NYC",
            ZipCode = "10001",
            Country = "US"
        };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_InvalidZipCode_Returns400()
    {
        var request = new { Street = "123 Main", City = "NYC", ZipCode = "!@#$%", Country = "US" };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_InvalidCountryCode_Returns400()
    {
        var request = new { Street = "123 Main", City = "NYC", ZipCode = "10001", Country = "USA" };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_LowercaseCountryCode_Returns400()
    {
        var request = new { Street = "123 Main", City = "NYC", ZipCode = "10001", Country = "us" };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_NullState_Returns201()
    {
        var request = new { Street = "123 Main", City = "NYC", State = (string?)null, ZipCode = "10001", Country = "US" };

        var response = await Client.PostAsJsonAsync("/api/students", request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RegisterStudent_ValidRequest_Returns201()
    {
        var response = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
