using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Student;

public sealed class StudentEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task RegisterStudent_Returns201WithId()
    {
        var response = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body.Id);
    }

    [Fact]
    public async Task GetStudentById_AfterRegister_Returns200WithRegisteredStatus()
    {
        var studentId = await RegisterStudentAsync();

        var getResponse = await Client.GetAsync($"/api/students/{studentId}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var body = await getResponse.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.NotNull(body);
        Assert.Equal(studentId, body.Id);
        Assert.Equal("Registered", body.Status);
        Assert.Equal("123 Main St", body.Address.Street);
        Assert.Equal("Springfield", body.Address.City);
        Assert.Equal("IL", body.Address.State);
        Assert.Equal("62701", body.Address.ZipCode);
        Assert.Equal("US", body.Address.Country);
    }

    [Fact]
    public async Task GetStudentById_UnknownId_Returns404()
    {
        var response = await Client.GetAsync($"/api/students/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ApproveStudent_AfterRegister_Returns200()
    {
        var studentId = await RegisterStudentAsync();

        var response = await Client.PostAsync($"/api/students/{studentId}/approve", null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetStudentById_AfterApproval_ReturnsApprovedStatus()
    {
        var studentId = await RegisterStudentAsync();
        await ApproveStudentAsync(studentId);

        var getResponse = await Client.GetAsync($"/api/students/{studentId}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var body = await getResponse.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.NotNull(body);
        Assert.Equal("Approved", body.Status);
    }

    [Fact]
    public async Task ApproveStudent_UnknownId_Returns404()
    {
        var response = await Client.PostAsync($"/api/students/{Guid.NewGuid()}/approve", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task ApproveStudent_AlreadyApproved_Returns409()
    {
        var studentId = await RegisterStudentAsync();
        await ApproveStudentAsync(studentId);

        var response = await Client.PostAsync($"/api/students/{studentId}/approve", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}
