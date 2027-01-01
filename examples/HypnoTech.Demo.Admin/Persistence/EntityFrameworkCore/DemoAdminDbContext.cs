using HypnoTech.Cms.EntityFrameworkCore;
using System.Text.Json;
using HypnoTech.Common.Search;
using HypnoTech.Common.Dal.EntityFrameworkCore;
using HypnoTech.Demo.Models;
using HypnoTech.Ecommerce.Dal.EntityFrameworkCore;
using HypnoTech.Media.Dal.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Demo.Admin.Persistence.EntityFrameworkCore;

public abstract class DemoAdminDbContext : DbContext
{
    protected DemoAdminDbContext(DbContextOptions options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.AddHypnoTechCommonModel();
        modelBuilder.AddHypnoTechPublicRoutes();
        modelBuilder.AddHypnoTechMailingLists();
        modelBuilder.AddHypnoTechEcommerceModel();
        modelBuilder.AddHypnoTechMediaModel();
        modelBuilder.AddHypnoTechCmsModel();
        modelBuilder.Entity<Article>().Property(article => article.Seo)
            .HasConversion(value => JsonSerializer.Serialize(value, JsonSerializerOptions.Default),
                json => JsonSerializer.Deserialize<SeoFields>(json, JsonSerializerOptions.Default));
    }

}
