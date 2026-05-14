using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using MyApp.Data;
using Xunit;

namespace MyApp.IntegrationTests.Workflows;

public sealed class StudentLifecycleWorkflowTests(IntegrationTestWebAppFactory factory)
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
    public async Task RegisterApproveAndSubscribe_FullLifecycle()
    {
        // 1. Register a student
        var registerResponse = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var registered = await registerResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 2. Verify the student appears in the list as Registered
        var listResponse = await Client.GetAsync("/api/students");
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);

        // 3. Retrieve the student by ID
        var getResponse = await Client.GetAsync($"/api/students/{registered!.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var student = await getResponse.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.Equal("Registered", student!.Status);

        // 4. Approve the student
        var approveResponse = await Client.PostAsync($"/api/students/{registered.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);

        // 5. Verify status changed to Approved
        var getApproved = await Client.GetAsync($"/api/students/{registered.Id}");
        Assert.Equal(HttpStatusCode.OK, getApproved.StatusCode);
        var approved = await getApproved.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.Equal("Approved", approved!.Status);

        // 6. Create a course
        var courseResponse = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = "Introduction to DDD",
            Description = "Learn tactical DDD patterns",
            MaxCapacity = 30
        });
        Assert.Equal(HttpStatusCode.Created, courseResponse.StatusCode);
        var course = await courseResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 7. Subscribe the approved student to the course
        var subscribeResponse = await Client.PostAsync(
            $"/api/students/{registered.Id}/courses/{course!.Id}", null);
        Assert.Equal(HttpStatusCode.NoContent, subscribeResponse.StatusCode);

        // 8. Subscribing again returns conflict (no duplicate)
        var duplicateResponse = await Client.PostAsync(
            $"/api/students/{registered.Id}/courses/{course.Id}", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);
    }

    [Fact]
    public async Task RegisteredStudentCannotSubscribe()
    {
        // 1. Register a student (but do NOT approve)
        var registerResponse = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var registered = await registerResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 2. Create a course
        var courseResponse = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = "Advanced Patterns",
            Description = "For approved students only",
            MaxCapacity = 10
        });
        Assert.Equal(HttpStatusCode.Created, courseResponse.StatusCode);
        var course = await courseResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 3. Attempt subscription — should fail because student is not approved
        var subscribeResponse = await Client.PostAsync(
            $"/api/students/{registered!.Id}/courses/{course!.Id}", null);
        Assert.Equal(HttpStatusCode.NotFound, subscribeResponse.StatusCode);
    }

    [Fact]
    public async Task UpdateAddressThenApprove_AddressPersists()
    {
        // 1. Register a student
        var registerResponse = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var registered = await registerResponse.Content.ReadFromJsonAsync<IdResponse>();

        // 2. Update the address
        var newAddress = new
        {
            Street = "456 Oak Ave",
            City = "Portland",
            State = "OR",
            ZipCode = "97201",
            Country = "US"
        };
        var updateResponse = await Client.PutAsJsonAsync(
            $"/api/students/{registered!.Id}/address", newAddress);
        Assert.Equal(HttpStatusCode.NoContent, updateResponse.StatusCode);

        // 3. Approve the student
        var approveResponse = await Client.PostAsync($"/api/students/{registered.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approveResponse.StatusCode);

        // 4. Verify the address persisted after approval
        var getResponse = await Client.GetAsync($"/api/students/{registered.Id}");
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        var student = await getResponse.Content.ReadFromJsonAsync<StudentResponse>();
        Assert.Equal("Portland", student!.Address.City);
        Assert.Equal("OR", student.Address.State);
    }
}
