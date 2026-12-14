using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Messaging_App.Controllers;

[ApiController]
[Route("version")]
public class VersionController : ControllerBase
{
    //set at build time from the release tag; see InformationalVersion in Messaging_App.csproj
    private static readonly string AppVersion = typeof(VersionController).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    [HttpGet]
    public ActionResult<VersionResult> GetVersion()
    {
        VersionResult result = new VersionResult();
        result.version = AppVersion;

        return Ok(result);
    }
}
