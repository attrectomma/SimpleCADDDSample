using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Course;

public sealed class CourseEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static object ValidCourseRequest(string title = "Intro to DDD", string? description = "A test course", int maxCapacity = 30)
        => new { Title = title, Description = description, MaxCapacity = maxCapacity };

    [Fact]
    public async Task CreateCourse_ReturnsCreated()
    {
        var response = await Client.PostAsJsonAsync("/api/courses", ValidCourseRequest());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CourseDto>();
        Assert.NotNull(body);
        Assert.NotEqual(Guid.Empty, body.Id);
        Assert.Equal("Intro to DDD", body.Title);
        Assert.Equal("A test course", body.Description);
        Assert.Equal(30, body.MaxCapacity);
    }

    [Fact]
    public async Task CreateCourse_MissingTitle_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/courses", new { Title = "", Description = "", MaxCapacity = 10 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCourse_TitleTooLong_ReturnsBadRequest()
    {
        var longTitle = new string('A', 151);
        var response = await Client.PostAsJsonAsync("/api/courses", new { Title = longTitle, Description = "", MaxCapacity = 10 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateCourse_InvalidCapacity_ReturnsBadRequest()
    {
        var response = await Client.PostAsJsonAsync("/api/courses", new { Title = "Valid", Description = "", MaxCapacity = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var response2 = await Client.PostAsJsonAsync("/api/courses", new { Title = "Valid", Description = "", MaxCapacity = 501 });
        Assert.Equal(HttpStatusCode.BadRequest, response2.StatusCode);
    }

    [Fact]
    public async Task UpdateCourse_ReturnsOk()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.PutAsJsonAsync(
            $"/api/courses/{courseId}",
            new { Title = "Updated Title", Description = "Updated desc", MaxCapacity = 50 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<CourseDto>();
        Assert.NotNull(body);
        Assert.Equal("Updated Title", body.Title);
        Assert.Equal("Updated desc", body.Description);
        Assert.Equal(50, body.MaxCapacity);
    }

    [Fact]
    public async Task UpdateCourse_CourseNotFound_ReturnsNotFound()
    {
        var response = await Client.PutAsJsonAsync(
            $"/api/courses/{Guid.NewGuid()}",
            new { Title = "X", Description = "", MaxCapacity = 10 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task UpdateCourse_InvalidBody_ReturnsBadRequest()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.PutAsJsonAsync(
            $"/api/courses/{courseId}",
            new { Title = "", Description = "", MaxCapacity = 0 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task GetCourseById_IncludesNewFields()
    {
        var createResponse = await Client.PostAsJsonAsync("/api/courses",
            ValidCourseRequest("Advanced C#", "Deep dive", 100));
        createResponse.EnsureSuccessStatusCode();
        var created = await createResponse.Content.ReadFromJsonAsync<CourseDto>();

        var getResponse = await Client.GetAsync($"/api/courses/{created!.Id}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);

        var body = await getResponse.Content.ReadFromJsonAsync<CourseDto>();
        Assert.NotNull(body);
        Assert.Equal("Advanced C#", body.Title);
        Assert.Equal("Deep dive", body.Description);
        Assert.Equal(100, body.MaxCapacity);
    }

    [Fact]
    public async Task GetCourseById_UnknownId_Returns404()
    {
        var response = await Client.GetAsync($"/api/courses/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed record CourseDto(Guid Id, string Title, string Description, int MaxCapacity);
}
