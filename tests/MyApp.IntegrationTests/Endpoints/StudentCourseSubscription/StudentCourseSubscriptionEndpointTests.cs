using System.Net;
using Xunit;

namespace MyApp.IntegrationTests.Endpoints.StudentCourseSubscription;

public sealed class StudentCourseSubscriptionEndpointTests(IntegrationTestWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    [Fact]
    public async Task SubscribeApprovedStudentToCourse_Returns204()
    {
        var studentId = await CreateAndApproveStudentAsync();
        var courseId = await CreateCourseAsync();

        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{courseId}", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task SubscribeDuplicate_Returns409()
    {
        var studentId = await CreateAndApproveStudentAsync();
        var courseId = await CreateCourseAsync();

        await Client.PostAsync($"/api/students/{studentId}/courses/{courseId}", null);

        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{courseId}", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task SubscribeRegisteredStudent_Returns404()
    {
        var studentId = await RegisterStudentAsync();
        var courseId = await CreateCourseAsync();

        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{courseId}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SubscribeStudentToCourse_UnknownStudent_Returns404()
    {
        var courseId = await CreateCourseAsync();

        var response = await Client.PostAsync(
            $"/api/students/{Guid.NewGuid()}/courses/{courseId}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task SubscribeStudentToCourse_UnknownCourse_Returns404()
    {
        var studentId = await CreateAndApproveStudentAsync();

        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{Guid.NewGuid()}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Subscribe_StudentLimit_FourthCourse_Returns409()
    {
        var studentId = await CreateAndApproveStudentAsync();

        for (int i = 0; i < 3; i++)
        {
            var cid = await CreateCourseAsync();
            var r = await Client.PostAsync($"/api/students/{studentId}/courses/{cid}", null);
            Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        }

        var fourthCourse = await CreateCourseAsync();
        var response = await Client.PostAsync(
            $"/api/students/{studentId}/courses/{fourthCourse}", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Subscribe_CourseLimit_FourthStudent_Returns409()
    {
        var courseId = await CreateCourseAsync(maxCapacity: 3);

        for (int i = 0; i < 3; i++)
        {
            var sid = await CreateAndApproveStudentAsync();
            var r = await Client.PostAsync($"/api/students/{sid}/courses/{courseId}", null);
            Assert.Equal(HttpStatusCode.NoContent, r.StatusCode);
        }

        var fourthStudent = await CreateAndApproveStudentAsync();
        var response = await Client.PostAsync(
            $"/api/students/{fourthStudent}/courses/{courseId}", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Subscribe_ConcurrentRequests_CourseLimit_OnlyOneSucceeds()
    {
        var courseId = await CreateCourseAsync(maxCapacity: 3);

        var s1 = await CreateAndApproveStudentAsync();
        var s2 = await CreateAndApproveStudentAsync();
        await SubscribeAsync(s1, courseId);
        await SubscribeAsync(s2, courseId);

        var contestants = new List<Guid>();
        for (int i = 0; i < 4; i++)
            contestants.Add(await CreateAndApproveStudentAsync());

        var tasks = contestants.Select(sid =>
            Client.PostAsync($"/api/students/{sid}/courses/{courseId}", null));

        var responses = await Task.WhenAll(tasks);

        var successes = responses.Count(r => r.StatusCode == HttpStatusCode.NoContent);
        var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(1, successes);
        Assert.Equal(3, conflicts);
    }

    [Fact]
    public async Task Subscribe_ConcurrentRequests_StudentLimit_OnlyOneSucceeds()
    {
        var studentId = await CreateAndApproveStudentAsync();

        var c1 = await CreateCourseAsync();
        var c2 = await CreateCourseAsync();
        await SubscribeAsync(studentId, c1);
        await SubscribeAsync(studentId, c2);

        var contestants = new List<Guid>();
        for (int i = 0; i < 4; i++)
            contestants.Add(await CreateCourseAsync());

        var tasks = contestants.Select(cid =>
            Client.PostAsync($"/api/students/{studentId}/courses/{cid}", null));

        var responses = await Task.WhenAll(tasks);

        var successes = responses.Count(r => r.StatusCode == HttpStatusCode.NoContent);
        var conflicts = responses.Count(r => r.StatusCode == HttpStatusCode.Conflict);

        Assert.Equal(1, successes);
        Assert.Equal(3, conflicts);
    }
}
