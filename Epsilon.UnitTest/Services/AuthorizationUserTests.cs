using System.Globalization;
using Bogus;
using Epsilon.Abstractions;
using Epsilon.Abstractions.Services;
using Epsilon.Services;
using Moq;

namespace Epsilon.UnitTest.Services;

public class AuthorizationUserTests
{
    private readonly Mock<IFilterService> _mockFilterService;
    private readonly Mock<ICanvasUserSessionAccessor> _mockSessionAccessor;
    private readonly AuthorizationUser _authorizationUser;
    private static readonly Faker s_faker = new Faker();

    public AuthorizationUserTests()
    {
        _mockFilterService = new Mock<IFilterService>();
        _mockSessionAccessor = new Mock<ICanvasUserSessionAccessor>();
        _authorizationUser = new AuthorizationUser(_mockSessionAccessor.Object, _mockFilterService.Object);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HasCurrentUserAccessToUser_ReturnTrue(bool isTeacher)
    {
        // Arrange
        var users = TestDataGenerator.GenerateRestUser().Generate(10);
        var user = s_faker.PickRandom(users);

        _mockFilterService.Setup(static fs => fs.GetAccessibleStudents()).ReturnsAsync(users);
        _mockSessionAccessor.Setup(static sa => sa.GetSessionAsync()).ReturnsAsync(new CanvasUserSession(0, user.Id, isTeacher));

        // Act
        var result = await _authorizationUser.HasCurrentUserAccessToUser(user.Id.ToString(CultureInfo.InvariantCulture));

        // Assert
        Assert.True(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task HasCurrentUserAccessToUser_ReturnFalse(bool isTeacher)
    {
        // Arrange
        var users = TestDataGenerator.GenerateRestUser().Generate(10);
        var requestedUser = TestDataGenerator.GenerateRestUser().Generate();
        var currentUser = TestDataGenerator.GenerateRestUser().Generate();

        _mockFilterService.Setup(static fs => fs.GetAccessibleStudents()).ReturnsAsync(users);
        _mockSessionAccessor.Setup(static sa => sa.GetSessionAsync()).ReturnsAsync(new CanvasUserSession(0, currentUser.Id, isTeacher));

        // Act
        var result = await _authorizationUser.HasCurrentUserAccessToUser(requestedUser.Id.ToString(CultureInfo.InvariantCulture));

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task WithoutSession_HasNoAccess()
    {
        _mockSessionAccessor.Setup(static sa => sa.GetSessionAsync()).ReturnsAsync(() => null);

        Assert.False(await _authorizationUser.HasCurrentUserAccessToUser("101"));
        Assert.False(await _authorizationUser.IsCurrentUserTeacher());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsCurrentUserTeacher_FollowsTheSession(bool isTeacher)
    {
        _mockSessionAccessor.Setup(static sa => sa.GetSessionAsync()).ReturnsAsync(new CanvasUserSession(0, 1, isTeacher));

        Assert.Equal(isTeacher, await _authorizationUser.IsCurrentUserTeacher());
    }
}