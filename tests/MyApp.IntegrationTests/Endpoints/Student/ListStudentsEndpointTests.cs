using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Student;

public sealed class ListStudentsEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ListStudents_ReturnsPagedResult()
    {
        await RegisterStudentAsync();
        await RegisterStudentAsync();

        var response = await Client.GetAsync("/api/students?page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedStudentResponse>();
        Assert.NotNull(body);
        Assert.True(body.TotalCount >= 2);
        Assert.Equal(1, body.Page);
        Assert.Equal(10, body.PageSize);
        Assert.NotEmpty(body.Items);
    }

    [Fact]
    public async Task ListStudents_DefaultsPaging_WhenNoParams()
    {
        await RegisterStudentAsync();

        var response = await Client.GetAsync("/api/students");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedStudentResponse>();
        Assert.NotNull(body);
        Assert.Equal(1, body.Page);
        Assert.Equal(10, body.PageSize);
    }

    [Fact]
    public async Task ListStudents_RespectsPageSize()
    {
        for (var i = 0; i < 3; i++)
            await RegisterStudentAsync();

        var response = await Client.GetAsync("/api/students?page=1&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedStudentResponse>();
        Assert.NotNull(body);
        Assert.Equal(2, body.Items.Count);
        Assert.True(body.TotalCount >= 3);
    }

    [Fact]
    public async Task ListStudents_ClampsPageSizeToMax50()
    {
        var response = await Client.GetAsync("/api/students?pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedStudentResponse>();
        Assert.NotNull(body);
        Assert.Equal(50, body.PageSize);
    }

    private sealed record StudentListItemDto(Guid Id, string Status, string City, string Country);
    private sealed record PagedStudentResponse(List<StudentListItemDto> Items, int Page, int PageSize, int TotalCount);
}
