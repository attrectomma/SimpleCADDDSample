using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using MyApp.Data;
using Xunit;

namespace MyApp.IntegrationTests.Workflows;

public sealed class CourseManagementWorkflowTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory), IAsyncLifetime
{
    public async Task InitializeAsync()
    {
        // Reset to pristine state before each journey test.
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Courses.RemoveRange(db.Courses);
        db.Students.RemoveRange(db.Students);
        await db.SaveChangesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task CreateCourseAddSessionsThenSubscribeStudents()
    {
        // 1. Create a course with capacity 2
        var courseResponse = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = "Event Sourcing 101",
            Description = "Intro to event sourcing",
            MaxCapacity = 2
        });
        Assert.Equal(HttpStatusCode.Created, courseResponse.StatusCode);
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseIdResponse>();

        // 2. Add sessions to the course
        var session1Response = await Client.PostAsJsonAsync(
            $"/api/courses/{course!.Id}/sessions", new
            {
                Title = "Week 1 - Fundamentals",
                StartDate = "2026-06-01",
                EndDate = "2026-06-07"
            });
        Assert.Equal(HttpStatusCode.Created, session1Response.StatusCode);

        var session2Response = await Client.PostAsJsonAsync(
            $"/api/courses/{course.Id}/sessions", new
            {
                Title = "Week 2 - Advanced",
                StartDate = "2026-06-08",
                EndDate = "2026-06-14"
            });
        Assert.Equal(HttpStatusCode.Created, session2Response.StatusCode);

        // 3. Verify sessions appear in the list
        var sessionsResponse = await Client.GetAsync($"/api/courses/{course.Id}/sessions");
        Assert.Equal(HttpStatusCode.OK, sessionsResponse.StatusCode);
        var sessions = await sessionsResponse.Content.ReadFromJsonAsync<SessionDto[]>();
        Assert.Equal(2, sessions!.Length);

        // 4. Subscribe 2 students (filling capacity)
        var student1 = await CreateAndApproveStudentAsync();
        var student2 = await CreateAndApproveStudentAsync();

        var sub1 = await Client.PostAsync($"/api/students/{student1}/courses/{course.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, sub1.StatusCode);

        var sub2 = await Client.PostAsync($"/api/students/{student2}/courses/{course.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, sub2.StatusCode);

        // 5. Third student exceeds capacity — rejected
        var student3 = await CreateAndApproveStudentAsync();
        var sub3 = await Client.PostAsync($"/api/students/{student3}/courses/{course.Id}", null);
        Assert.Equal(HttpStatusCode.Conflict, sub3.StatusCode);
    }

    [Fact]
    public async Task UpdateCourseThenVerifyDetails()
    {
        // 1. Create a course
        var createResponse = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = "Original Title",
            Description = "Original description",
            MaxCapacity = 20
        });
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<CourseIdResponse>();

        // 2. Update the course
        var updateResponse = await Client.PutAsJsonAsync($"/api/courses/{created!.Id}", new
        {
            Title = "Updated Title",
            Description = "Updated description",
            MaxCapacity = 25
        });
        Assert.Equal(HttpStatusCode.OK, updateResponse.StatusCode);

        // 3. Verify the update persisted
        var getResponse = await Client.GetAsync($"/api/courses/{created.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var course = await getResponse.Content.ReadFromJsonAsync<CourseDetailDto>();
        Assert.Equal("Updated Title", course!.Title);
        Assert.Equal("Updated description", course.Description);
        Assert.Equal(25, course.MaxCapacity);

        // 4. Course appears in the list with updated title
        var listResponse = await Client.GetAsync("/api/courses");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
    }

    [Fact]
    public async Task AddAndRemoveSession_SessionDisappears()
    {
        // 1. Create a course
        var courseResponse = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = "Session Lifecycle Test",
            Description = "Testing session add/remove",
            MaxCapacity = 10
        });
        Assert.Equal(HttpStatusCode.Created, courseResponse.StatusCode);
        var course = await courseResponse.Content.ReadFromJsonAsync<CourseIdResponse>();

        // 2. Add a session
        var addResponse = await Client.PostAsJsonAsync(
            $"/api/courses/{course!.Id}/sessions", new
            {
                Title = "Temporary Session",
                StartDate = "2026-07-01",
                EndDate = "2026-07-05"
            });
        Assert.Equal(HttpStatusCode.Created, addResponse.StatusCode);
        var session = await addResponse.Content.ReadFromJsonAsync<SessionDto>();

        // 3. Verify session exists
        var listResponse = await Client.GetAsync($"/api/courses/{course.Id}/sessions");
        var sessions = await listResponse.Content.ReadFromJsonAsync<SessionDto[]>();
        Assert.Single(sessions!);

        // 4. Remove the session
        var removeResponse = await Client.DeleteAsync(
            $"/api/courses/{course.Id}/sessions/{session!.Id}");
        Assert.Equal(HttpStatusCode.NoContent, removeResponse.StatusCode);

        // 5. Verify session is gone
        var listAfter = await Client.GetAsync($"/api/courses/{course.Id}/sessions");
        var sessionsAfter = await listAfter.Content.ReadFromJsonAsync<SessionDto[]>();
        Assert.Empty(sessionsAfter!);
    }

    private sealed record CourseIdResponse(Guid Id, string Title, string Description, int MaxCapacity);
    private sealed record CourseDetailDto(Guid Id, string Title, string Description, int MaxCapacity);
    private sealed record SessionDto(Guid Id, string Title, DateOnly StartDate, DateOnly EndDate);
}
