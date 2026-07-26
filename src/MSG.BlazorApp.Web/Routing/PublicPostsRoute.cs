using Microsoft.AspNetCore.Http;

namespace MSG.BlazorApp.Web.Routing;

public static class PublicPostsRoute
{
    public static bool Matches(PathString path) =>
        path == "/" || path.StartsWithSegments("/posts");
}
