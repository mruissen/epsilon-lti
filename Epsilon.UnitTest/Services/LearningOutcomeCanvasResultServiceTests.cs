using System.Net.Http.Json;
using Epsilon.Abstractions.Services;
using Epsilon.Services;
using Moq;
using Tpcly.Canvas.Abstractions.Rest;

namespace Epsilon.UnitTest.Services;

public class LearningOutcomeCanvasResultServiceTests
{
    private readonly Mock<IEpsilonCanvasHttpClient> _mockCanvasClient = new Mock<IEpsilonCanvasHttpClient>();
    private readonly Mock<ICanvasRestApi> _mockCanvasRest = new Mock<ICanvasRestApi>();
    private readonly Mock<ILearningDomainService> _mockLearningDomainService = new Mock<ILearningDomainService>();
    private readonly LearningOutcomeCanvasResultService _learningOutcomeCanvasResultService;


    public LearningOutcomeCanvasResultServiceTests()
    {
        _learningOutcomeCanvasResultService = new LearningOutcomeCanvasResultService(_mockCanvasClient.Object, _mockCanvasRest.Object, _mockLearningDomainService.Object);
    }

    [Fact]
    public async Task SearchUsers_ReturnsTheUsersOfTheAccount()
    {
        //Arrange
        var users = TestDataGenerator.GenerateRestUser().Generate(2);
        _mockCanvasRest.Setup(static m => m.Accounts.GetUsers(1, "query")).ReturnsAsync(users);
        //Act
        var result = await _learningOutcomeCanvasResultService.SearchUsers(1, "query");
        //Assert
        Assert.Same(users, result);
    }

    [Fact]
    public async Task GetSubmissions_ReturnsSubmissionsWithResultForEveryCriterion()
    {
        //Arrange
        var outcomes = TestDataGenerator.GenerateRandomLearningDomainOutcome(TestDataGenerator.GenerateRandomLearningDomain().Generate()).Generate(80);
        var canvasResponse = TestDataGeneratorCanvasResponse.GenerateCanvasSubmissionsResult(outcomes).Generate();
        _mockLearningDomainService.Setup(static m => m.GetOutcomes()).ReturnsAsync(outcomes);
        using var response = new HttpResponseMessage { Content = JsonContent.Create(new { data = canvasResponse, }), };
        _mockCanvasClient.Setup(static m => m.Request(HttpMethod.Post, "graphql", It.IsAny<HttpContent>())).ReturnsAsync(response);
        //Act
        var results = await _learningOutcomeCanvasResultService.GetSubmissions("101").ToListAsync();
        //Assert
        Assert.NotNull(results);
        Assert.Equal(40, results.Count);
        Assert.Equal(80, outcomes.Count);

        foreach (var submission in results)
        {
            foreach (var criteria in submission.Criteria)
            {
                Assert.Contains(submission.Results, r => r.Outcome.Id == criteria.Id);
                Assert.NotNull(criteria.MasteryPoints);
            }
        }
    }
}