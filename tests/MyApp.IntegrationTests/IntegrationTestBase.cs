using System.Net.Http.Json;
using Xunit;

namespace MyApp.IntegrationTests;

public abstract class IntegrationTestBase(IntegrationTestWebAppFactory factory)
    : IClassFixture<IntegrationTestWebAppFactory>
{
    protected IntegrationTestWebAppFactory Factory { get; } = factory;
    protected readonly HttpClient Client = factory.CreateClient();

    protected static object ValidAddressRequest => new
    {
        Street = "123 Main St",
        City = "Springfield",
        State = "IL",
        ZipCode = "62701",
        Country = "US"
    };

    protected async Task<Guid> RegisterStudentAsync()
    {
        var response = await Client.PostAsJsonAsync("/api/students", ValidAddressRequest);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        return body!.Id;
    }

    protected async Task ApproveStudentAsync(Guid studentId)
    {
        var response = await Client.PostAsync($"/api/students/{studentId}/approve", null);
        response.EnsureSuccessStatusCode();
    }

    protected async Task<Guid> CreateAndApproveStudentAsync()
    {
        var id = await RegisterStudentAsync();
        await ApproveStudentAsync(id);
        return id;
    }

    protected async Task SubscribeAsync(Guid studentId, Guid courseId)
    {
        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{courseId}", null);
        response.EnsureSuccessStatusCode();
    }

    protected async Task<Guid> CreateCourseAsync(int maxCapacity = 30)
    {
        var response = await Client.PostAsJsonAsync("/api/courses", new
        {
            Title = $"Course {Guid.NewGuid().ToString("N")[..8]}",
            Description = "Test course",
            MaxCapacity = maxCapacity
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<IdResponse>();
        return body!.Id;
    }

    protected sealed record IdResponse(Guid Id);
    protected sealed record StudentResponse(Guid Id, string Status, AddressDto Address);
    protected sealed record AddressDto(string Street, string City, string? State, string ZipCode, string Country);
}
