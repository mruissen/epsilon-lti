using System.Globalization;
using System.Net.Http.Json;
using Bogus;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;
using Epsilon.Services;
using Moq;
using Tpcly.Canvas.Abstractions.GraphQl;
using Enrollment = Epsilon.Abstractions.Enrollment;

namespace Epsilon.UnitTest.Services;

public class FilterServiceTests
{
    private readonly IFilterService _filterService;
    private readonly Mock<ICanvasUserSessionAccessor> _mockSessionAccessor = new Mock<ICanvasUserSessionAccessor>();
    private readonly Mock<ICanvasGraphQlApi> _mockCanvasGraphQl = new Mock<ICanvasGraphQlApi>();
    private readonly Mock<IEpsilonCanvasHttpClient> _mockCanvasRest = new Mock<IEpsilonCanvasHttpClient>();
    private static readonly Faker s_faker = new Faker();

    public FilterServiceTests()
    {
        _filterService = new FilterService(_mockSessionAccessor.Object, _mockCanvasGraphQl.Object, _mockCanvasRest.Object);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetAccessibleStudents_ReturnsValidStudentsListOfCurrentCourse(bool isTeacher)
    {
        // Arrange
        var users = TestDataGenerator.GenerateRestUser().Generate(10);
        var teacher = TestDataGenerator.GenerateRestUser().Generate();
        var enrollments = users.Concat(users.Take(3))
                               .Select(static user => new Enrollment(s_faker.Random.Int(1), user, "StudentEnrollment"))
                               .Append(new Enrollment(s_faker.Random.Int(1), teacher, "TeacherEnrollment"));
        var currentUser = isTeacher
            ? teacher
            : users[0];
        using var response = new HttpResponseMessage { Content = JsonContent.Create(s_faker.Random.Shuffle(enrollments)), };
        _mockSessionAccessor.Setup(static m => m.GetSessionAsync()).ReturnsAsync(new CanvasUserSession(1, currentUser.Id, isTeacher));
        _mockCanvasRest.Setup(static m => m.Request(HttpMethod.Get, It.IsAny<string>(), null)).ReturnsAsync(response);

        // Act
        var students = await _filterService.GetAccessibleStudents();

        // Assert: a teacher gets every student once and by name, a student only gets themselves.
        var expected = isTeacher
            ? users.OrderBy(static u => u.Name).ToList()
            : new[] { currentUser, }.ToList();
        Assert.Equal(expected, students);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetParticipatedTerms_ReturnsValidStudentsParticipatedTerms(bool isTeacher)
    {
        // Arrange
        var currentCourse = SetupCurrentCourse(isTeacher);
        _mockCanvasGraphQl.Setup(static m => m.Query(It.IsAny<string>(), It.IsAny<IDictionary<string, object>>()))
                          .ReturnsAsync(TestDataGeneratorCanvasResponse.GenerateUsersParticipatedTerms(currentCourse).Generate());

        // Act
        var terms = (await _filterService.GetParticipatedTerms("101")).ToList();

        // Assert: the term of the current course is the newest one, and terms are unique.
        Assert.Equal(currentCourse.Term!.Id, terms[0].Id);
        Assert.Equal(terms.Count, terms.DistinctBy(static t => t.Id).Count());
        Assert.Equal(terms.OrderByDescending(static t => t.StartAt), terms);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetParticipatedTerms_ReturnsNoTerms(bool isTeacher)
    {
        // Arrange
        SetupCurrentCourse(isTeacher);
        _mockCanvasGraphQl.Setup(static m => m.Query(It.IsAny<string>(), It.IsAny<IDictionary<string, object>>()))
                          .ReturnsAsync(new GraphQlSchema(null, null, new LegacyNode(null)));

        // Act
        var terms = await _filterService.GetParticipatedTerms("101");

        // Assert
        Assert.Empty(terms);
    }

    private Course SetupCurrentCourse(bool isTeacher)
    {
        var courseId = s_faker.Random.Int(1, 1000);
        _mockSessionAccessor.Setup(static m => m.GetSessionAsync()).ReturnsAsync(new CanvasUserSession(courseId, s_faker.Random.Int(1, 20), isTeacher));

        return new Course(courseId.ToString(CultureInfo.InvariantCulture), "Current", TestDataGeneratorCanvasResponse.GenerateEnrollmentTerms().Generate(), null, null);
    }
}
