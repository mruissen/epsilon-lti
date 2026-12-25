using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Web;

namespace Epsilon.UnitTest.Api.Support;

/// <summary>
/// Stands in for every outgoing HTTP call of the API and answers with the JSON that Canvas would return.
/// An unexpected call fails, so nothing can reach the network.
/// </summary>
public sealed class FakeCanvas : HttpMessageHandler
{
    private const int SubmissionPageSize = 100;

    private readonly LtiPlatform _platform;

    public FakeCanvas(LtiPlatform platform)
    {
        _platform = platform;
    }

    /// <summary>Pages with the enrollments of the course the user launched from.</summary>
    public IList<object[]> CourseEnrollmentPages { get; } = new List<object[]>();

    /// <summary>Enrollments with terms by student id, the answer to the terms query.</summary>
    public IDictionary<string, object[]> Terms { get; } = new Dictionary<string, object[]>();

    /// <summary>Enrollments with submissions by student id, the answer to the submissions query.</summary>
    public IDictionary<string, object[]> Submissions { get; } = new Dictionary<string, object[]>();

    /// <summary>Users that can be found through the account search.</summary>
    public IList<TestUser> Users { get; } = new List<TestUser>();

    /// <summary>When set, all Canvas calls are answered with this status.</summary>
    public HttpStatusCode? Failure { get; set; }

    public ConcurrentQueue<RecordedRequest> Requests { get; } = new ConcurrentQueue<RecordedRequest>();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        if (uri.AbsoluteUri == LtiPlatform.JwkSetUrl)
        {
            return Json(_platform.GetJwks());
        }

        var body = request.Content == null
            ? string.Empty
            : await request.Content.ReadAsStringAsync(cancellationToken);
        Requests.Enqueue(new RecordedRequest(uri, request.Headers.Authorization?.ToString(), body));

        if (Failure != null)
        {
            return new HttpResponseMessage(Failure.Value);
        }

        return uri.AbsolutePath switch
        {
            "/api/graphql" => GraphQl(body),
            "/api/v1/accounts/1/users" => SearchUsers(uri),
            var path when path == $"/api/v1/courses/{TestData.CourseId}/enrollments" => CourseEnrollments(uri),
            _ => throw new InvalidOperationException($"Unexpected call to {uri}"),
        };
    }

    private HttpResponseMessage GraphQl(string body)
    {
        using var document = JsonDocument.Parse(body);
        var query = document.RootElement.GetProperty("query").GetString()!;
        var variables = document.RootElement.GetProperty("variables");
        var studentId = variables.GetProperty("studentIds").GetString()!;
        if (query.Contains("GetUserTerms", StringComparison.Ordinal))
        {
            return Json(JsonSerializer.Serialize(new { data = new { legacyNode = Terms.TryGetValue(studentId, out var terms) ? new { enrollments = terms, } : null, }, }));
        }

        var enrollments = Submissions.TryGetValue(studentId, out var found)
            ? JsonSerializer.SerializeToNode(found)!.AsArray()
            : null;

        if (query.Contains("GetNextSubmissions", StringComparison.Ordinal))
        {
            var courseId = variables.GetProperty("courseId").GetString();
            var course = enrollments!.Select(static e => e!["course"]).First(c => c?["_id"]?.GetValue<string>() == courseId)!.DeepClone();
            TakePage(course, int.Parse(variables.GetProperty("after").GetString()!, CultureInfo.InvariantCulture));

            return Json(new JsonObject { ["data"] = new JsonObject { ["course"] = course, }, }.ToJsonString());
        }

        foreach (var enrollment in enrollments ?? [])
        {
            TakePage(enrollment!["course"], 0);
        }

        var user = enrollments == null
            ? null
            : new JsonObject { ["enrollments"] = enrollments, };

        return Json(new JsonObject { ["data"] = new JsonObject { ["legacyNode"] = user, }, }.ToJsonString());
    }

    private static void TakePage(JsonNode? course, int start)
    {
        if (course?["submissionsConnection"] is not JsonObject connection)
        {
            return;
        }

        var nodes = connection["nodes"]!.AsArray();
        var end = start + SubmissionPageSize;
        connection["pageInfo"] = new JsonObject { ["hasNextPage"] = nodes.Count > end, ["endCursor"] = end.ToString(CultureInfo.InvariantCulture), };
        connection["nodes"] = new JsonArray(nodes.Skip(start).Take(SubmissionPageSize).Select(static n => n!.DeepClone()).ToArray());
    }

    private HttpResponseMessage SearchUsers(Uri uri)
    {
        var term = HttpUtility.ParseQueryString(uri.Query)["search_term"]!;
        var found = Users.Where(u => u.Name.Contains(term, StringComparison.OrdinalIgnoreCase));

        return Json(JsonSerializer.Serialize(found.Select(static u => u.ToCanvas())));
    }

    private HttpResponseMessage CourseEnrollments(Uri uri)
    {
        var page = int.Parse(HttpUtility.ParseQueryString(uri.Query)["page"] ?? "1", CultureInfo.InvariantCulture);
        var response = Json(JsonSerializer.Serialize(CourseEnrollmentPages[page - 1]));

        // Canvas always links to the current page, and only links to a next page when there is one.
        var address = uri.GetLeftPart(UriPartial.Path);
        var link = $"<{address}?page={page}>; rel=\"current\"";
        if (page < CourseEnrollmentPages.Count)
        {
            link += $",<{address}?page={page + 1}>; rel=\"next\"";
        }

        response.Headers.TryAddWithoutValidation("link", link);
        return response;
    }

    private static HttpResponseMessage Json(string content)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content, Encoding.UTF8, "application/json"), };
    }
}

public record RecordedRequest(Uri Uri, string? Authorization, string Body);

public record TestUser(int Id, string Name, string LoginId)
{
    public object ToCanvas()
    {
        return new { id = Id, name = Name, login_id = LoginId, };
    }
}
