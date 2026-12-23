using System.Net;
using System.Text.Json;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

/// <summary>
/// Base for tests that call the API over HTTP. Every test gets its own API instance, so tests can't influence each other.
/// </summary>
public abstract class ApiTest : IDisposable
{
    protected ApiTest()
    {
        Api.Canvas.CourseEnrollmentPages.Add(new[]
        {
            TestData.CourseEnrollment(TestData.Bob),
            TestData.CourseEnrollment(TestData.Teacher, "TeacherEnrollment"),
            TestData.CourseEnrollment(TestData.Alice),
        });
    }

    protected EpsilonApi Api { get; } = new EpsilonApi();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Api.Dispose();
        }
    }

    protected static async Task AssertStatus(HttpStatusCode expected, HttpResponseMessage response)
    {
        Assert.True(
            expected == response.StatusCode,
            $"Expected {(int)expected} but got {(int)response.StatusCode}: {response.Headers.WwwAuthenticate} {await response.Content.ReadAsStringAsync()}");
    }

    protected static async Task<JsonElement> ReadJson(HttpResponseMessage response)
    {
        await AssertStatus(HttpStatusCode.OK, response);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }
}
