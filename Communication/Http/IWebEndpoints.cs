using Microsoft.AspNetCore.Routing;
using Plus.Utilities.DependencyInjection;

namespace Plus.Communication.Http;

/// <summary>Routes a plugin adds to the web server, mapped once when it starts.</summary>
[Singleton]
public interface IWebEndpoints
{
    void Map(IEndpointRouteBuilder app);
}
