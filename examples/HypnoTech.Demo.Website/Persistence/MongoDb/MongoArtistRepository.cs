using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.MongoDb;
using Microsoft.Extensions.Options;

namespace HypnoTech.Demo.Website.Persistence.MongoDb;

internal sealed class MongoArtistRepository : BaseMongoRepository, IArtistRepository
{
    public MongoArtistRepository(IOptions<MongoOptions> options)
        : base(options, "demoArtists")
    {
    }

    public Task<ICollection<Artist>> GetAllAsync(CancellationToken cancellationToken = default) =>
        GetAllAsync<Artist>(cancellationToken: cancellationToken);
}
