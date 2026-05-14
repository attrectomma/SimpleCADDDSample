using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.Course;

public sealed class CourseSessionEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static object SessionRequest(string title = "Lecture 1",
        DateOnly? startDate = null, DateOnly? endDate = null)
        => new
        {
            Title = title,
            StartDate = startDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
            EndDate = endDate ?? DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))
        };

    [Fact]
    public async Task AddSession_ReturnsCreated()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<SessionDto>();
        Assert.NotNull(body);
        Assert.Equal("Lecture 1", body.Title);
    }

    [Fact]
    public async Task AddSession_DuplicateTitle_ReturnsConflict()
    {
        var courseId = await CreateCourseAsync();
        await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest("Lab 1"));

        var response = await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest("Lab 1"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AddSession_InvalidDates_ReturnsBadRequest()
    {
        var courseId = await CreateCourseAsync();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

        var response = await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions",
            SessionRequest("Lecture 1", tomorrow, yesterday));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AddSession_CourseNotFound_ReturnsNotFound()
    {
        var response = await Client.PostAsJsonAsync(
            $"/api/courses/{Guid.NewGuid()}/sessions", SessionRequest());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task RemoveSession_ReturnsNoContent()
    {
        var courseId = await CreateCourseAsync();
        var addResponse = await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest());
        var session = await addResponse.Content.ReadFromJsonAsync<SessionDto>();

        var response = await Client.DeleteAsync(
            $"/api/courses/{courseId}/sessions/{session!.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RemoveSession_SessionNotFound_ReturnsNotFound()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.DeleteAsync(
            $"/api/courses/{courseId}/sessions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task GetSessions_ReturnsList()
    {
        var courseId = await CreateCourseAsync();
        await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest("Session A"));
        await Client.PostAsJsonAsync(
            $"/api/courses/{courseId}/sessions", SessionRequest("Session B"));

        var response = await Client.GetAsync($"/api/courses/{courseId}/sessions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sessions = await response.Content.ReadFromJsonAsync<List<SessionDto>>();
        Assert.NotNull(sessions);
        Assert.Equal(2, sessions.Count);
    }

    [Fact]
    public async Task GetSessions_EmptyCourse_ReturnsEmptyList()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.GetAsync($"/api/courses/{courseId}/sessions");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sessions = await response.Content.ReadFromJsonAsync<List<SessionDto>>();
        Assert.NotNull(sessions);
        Assert.Empty(sessions);
    }

    private sealed record SessionDto(Guid Id, string Title, DateOnly StartDate, DateOnly EndDate);
}
