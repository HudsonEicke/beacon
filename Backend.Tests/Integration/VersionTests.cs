using System.Net;
using System.Net.Http.Json;
using Backend.Tests.Helpers;

namespace Backend.Tests.Integration;

public class VersionTests : IntegrationTestBase
{
    public VersionTests(TestWebApplicationFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Version_WithoutToken_ReturnsBuildVersion()
    {
        //act
        HttpResponseMessage response = await client.GetAsync("/version", CancellationToken);
        VersionResult? result = await response.Content.ReadFromJsonAsync<VersionResult>(CancellationToken);

        //assert: builds outside a release keep the csproj default
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("dev", result?.version);
    }
}
