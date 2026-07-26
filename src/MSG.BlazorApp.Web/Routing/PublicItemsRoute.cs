using Microsoft.AspNetCore.Http;

namespace MSG.BlazorApp.Web.Routing;

public static class PublicItemsRoute
{
    public static bool Matches(PathString path) => path.StartsWithSegments("/items");

    public static bool IsCacheable(PathString path) => path == "/items" || path == "/items/";
}
