using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Student;

public sealed class UpdateStudentAddressTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task UpdateAddress_RegisteredStudent_Returns204()
    {
        var studentId = await RegisterStudentAsync();

        var newAddress = new { Street = "456 Oak Ave", City = "Chicago", State = "IL", ZipCode = "60601", Country = "US" };
        var response = await Client.PutAsJsonAsync($"/api/students/{studentId}/address", newAddress);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAddress_ApprovedStudent_Returns204()
    {
        var studentId = await CreateAndApproveStudentAsync();

        var newAddress = new { Street = "789 Pine Rd", City = "Austin", State = "TX", ZipCode = "73301", Country = "US" };
        var response = await Client.PutAsJsonAsync($"/api/students/{studentId}/address", newAddress);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAddress_InvalidData_Returns400()
    {
        var studentId = await RegisterStudentAsync();

        var invalidAddress = new { Street = "", City = "Chicago", ZipCode = "60601", Country = "US" };
        var response = await Client.PutAsJsonAsync($"/api/students/{studentId}/address", invalidAddress);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAddress_UnknownStudent_Returns404()
    {
        var newAddress = new { Street = "456 Oak Ave", City = "Chicago", State = "IL", ZipCode = "60601", Country = "US" };
        var response = await Client.PutAsJsonAsync($"/api/students/{Guid.NewGuid()}/address", newAddress);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateAddress_GetReturnsUpdatedAddress()
    {
        var studentId = await RegisterStudentAsync();

        var newAddress = new { Street = "456 Oak Ave", City = "Chicago", State = "IL", ZipCode = "60601", Country = "US" };
        await Client.PutAsJsonAsync($"/api/students/{studentId}/address", newAddress);

        var getResponse = await Client.GetAsync($"/api/students/{studentId}");
        var body = await getResponse.Content.ReadFromJsonAsync<StudentResponse>();

        Assert.NotNull(body);
        Assert.Equal("456 Oak Ave", body.Address.Street);
        Assert.Equal("Chicago", body.Address.City);
        Assert.Equal("IL", body.Address.State);
        Assert.Equal("60601", body.Address.ZipCode);
        Assert.Equal("US", body.Address.Country);
    }

    [Fact]
    public async Task UpdateAddress_NullState_Returns204()
    {
        var studentId = await RegisterStudentAsync();

        var newAddress = new { Street = "456 Oak Ave", City = "Berlin", State = (string?)null, ZipCode = "10115", Country = "DE" };
        var response = await Client.PutAsJsonAsync($"/api/students/{studentId}/address", newAddress);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
