using HypnoTech.Demo.Website.Persistence.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Demo.Website.Persistence.SqlServer;

public sealed class SqlServerDemoWebsiteDbContext : DemoWebsiteDbContext
{
    public SqlServerDemoWebsiteDbContext(
        DbContextOptions<SqlServerDemoWebsiteDbContext> options)
        : base(options)
    {
    }
}
