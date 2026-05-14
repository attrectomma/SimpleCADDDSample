using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Course;

public sealed class ListCoursesEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task ListCourses_ReturnsPagedResult()
    {
        await CreateCourseAsync();
        await CreateCourseAsync();

        var response = await Client.GetAsync("/api/courses?page=1&pageSize=10");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedCourseResponse>();
        Assert.NotNull(body);
        Assert.True(body.TotalCount >= 2);
        Assert.Equal(1, body.Page);
        Assert.Equal(10, body.PageSize);
        Assert.NotEmpty(body.Items);
    }

    [Fact]
    public async Task ListCourses_DefaultsPaging_WhenNoParams()
    {
        await CreateCourseAsync();

        var response = await Client.GetAsync("/api/courses");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedCourseResponse>();
        Assert.NotNull(body);
        Assert.Equal(1, body.Page);
        Assert.Equal(10, body.PageSize);
    }

    [Fact]
    public async Task ListCourses_RespectsPageSize()
    {
        for (var i = 0; i < 3; i++)
            await CreateCourseAsync();

        var response = await Client.GetAsync("/api/courses?page=1&pageSize=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedCourseResponse>();
        Assert.NotNull(body);
        Assert.Equal(2, body.Items.Count);
        Assert.True(body.TotalCount >= 3);
    }

    [Fact]
    public async Task ListCourses_ClampsPageSizeToMax50()
    {
        var response = await Client.GetAsync("/api/courses?pageSize=100");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<PagedCourseResponse>();
        Assert.NotNull(body);
        Assert.Equal(50, body.PageSize);
    }

    private sealed record CourseListItemDto(Guid Id, string Title, int MaxCapacity);
    private sealed record PagedCourseResponse(List<CourseListItemDto> Items, int Page, int PageSize, int TotalCount);
}
