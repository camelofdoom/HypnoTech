using HypnoTech.Demo.Admin.Persistence.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace HypnoTech.Demo.Admin.Persistence.SqlServer;

public sealed class SqlServerDemoAdminDbContext : DemoAdminDbContext
{
    public SqlServerDemoAdminDbContext(
        DbContextOptions<SqlServerDemoAdminDbContext> options)
        : base(options)
    {
    }
}
