using Epsilon.Host.WebApi;
using Epsilon.Host.WebApi.Options;
using Microsoft.AspNetCore.Http;

namespace Epsilon.UnitTest;

public class CanvasUserSessionAccessorTests
{
    [Fact]
    public async Task GetSession_OutsideOfRequest_ReturnsNull()
    {
        var accessor = new CanvasUserSessionAccessor(new HttpContextAccessor(), Microsoft.Extensions.Options.Options.Create(new CanvasOptions()));

        Assert.Null(await accessor.GetSessionAsync());
    }
}
