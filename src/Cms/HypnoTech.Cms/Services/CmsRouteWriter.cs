using System;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Cms.Contracts.Interfaces;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Dal.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Cms.Services;

public sealed record CmsSlugPolicy<T>(RouteScope Scope, Func<T, string> Slug, Action<T, string> SetSlug)
{
    public Func<T, bool> IsPublished { get; init; } = _ => true;
    public Func<T, string> ReviewedSlug { get; init; } = _ => null;
    public Func<T, bool> Regenerate { get; init; } = _ => false;
}

public static class CmsRouteRegistration
{
    public static IServiceCollection AddCmsRoutes<T>(this IServiceCollection services, CmsSlugPolicy<T> policy)
        where T : class
    {
        services.AddSingleton(policy);
        services.AddTransient<CmsRouteWriter<T>>();
        return services;
    }
}

public sealed class CmsRouteWriter<T>(IPublicRouteRepository store, CmsSlugPolicy<T> policy) where T : class
{
    internal Task SaveAsync(ICmsRepository<T> repository, T model, bool insert, CancellationToken cancellationToken) =>
        new PublicRoutes(store).UpdateAsync(policy.Scope, async (batch, token) =>
        {
            await ImportExistingAsync(repository, batch, token);
            var mapping = FormClassMapping.GetMapping<T>();
            var id = insert ? Guid.NewGuid().ToString("N") : mapping.GetId(model);
            var reviewed = policy.ReviewedSlug(model);
            var mode = reviewed != null ? SlugMode.Manual :
                insert || policy.Regenerate(model) ? SlugMode.Generate : SlugMode.Preserve;
            var prefix = policy.Scope.Prefix + "/";
            var route = batch.Set(new(id, prefix + (reviewed ?? policy.Slug(model)), mode, policy.IsPublished(model)));
            policy.SetSlug(model, route.Path[prefix.Length..]);
            if (insert)
            {
                await repository.AddAsync(model, token);
                batch.AssignInsertedId(id, mapping.GetId(model));
            }
            else
            {
                await repository.EditAsync(model, token);
            }
        }, cancellationToken);

    internal Task RemoveAsync(ICmsRepository<T> repository, string id, CancellationToken cancellationToken) =>
        new PublicRoutes(store).UpdateAsync(policy.Scope, async (batch, token) =>
        {
            await ImportExistingAsync(repository, batch, token);
            batch.Retire(id);
            await repository.RemoveAsync(id, token);
        }, cancellationToken);

    private async Task ImportExistingAsync(ICmsRepository<T> repository, RouteBatch batch, CancellationToken token)
    {
        if (batch.Entries.Count != 0)
        {
            return;
        }
        // First write adopts the exact stored slugs, including hand-edited legacy values.
        var mapping = FormClassMapping.GetMapping<T>();
        foreach (var row in await repository.GetAllAsync<object>(cancellationToken: token))
        {
            batch.Set(new(mapping.GetId(row), policy.Scope.Prefix + "/" + policy.Slug(row),
                SlugMode.Manual, policy.IsPublished(row)));
        }
    }
}
