using System.Net;
using System.Text.Json;
using Epsilon.UnitTest.Api.Support;

namespace Epsilon.UnitTest.Api;

/// <summary>
/// In development the API can be used without an LTI launch, as the user from the settings.
/// </summary>
public sealed class DevelopmentApiTests : IDisposable
{
    private readonly EpsilonApi _api = new EpsilonApi { Environment = "Development", OverrideUser = TestData.Alice, };

    [Fact]
    public async Task WithoutToken_UsesTheUserFromTheSettingsAsTeacher()
    {
        _api.Canvas.CourseEnrollmentPages.Add(new[] { TestData.CourseEnrollment(TestData.Bob), TestData.CourseEnrollment(TestData.Alice), });
        using var client = _api.CreateAnonymousClient();

        var response = await client.GetAsync("/api/filter/accessible-students");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var students = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(new[] { "Alice", "Bob", }, students.RootElement.EnumerateArray().Select(static s => s.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task SwaggerUi_IsAvailable()
    {
        using var client = _api.CreateAnonymousClient();

        var response = await client.GetAsync("/swagger/index.html");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    public void Dispose()
    {
        _api.Dispose();
    }
}
