namespace HypnoTech.Common.Dal.Routing;

// A scope's current paths and aliases change together, even on standalone MongoDB.
public sealed record RouteSnapshot(string Scope, long Version, bool Pending, string Data)
{
    public static RouteSnapshot Empty(string scope) => new(scope, 0, false, "[]");
}
