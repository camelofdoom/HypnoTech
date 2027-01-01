using System;
using HypnoTech.Common.Emails;
using HypnoTech.Common.Emails.MailingLists;
using HypnoTech.Common.Dal.EntityFrameworkCore;
using HypnoTech.Common.Dal.MongoDb;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.Demo.Website.Persistence.EntityFrameworkCore;
using HypnoTech.Demo.Website.Persistence.MongoDb;
using HypnoTech.Demo.Website.Persistence.PostgreSql;
using HypnoTech.Demo.Website.Persistence.SqlServer;
using HypnoTech.Demo.Website.Services;
using HypnoTech.Ecommerce.Dal.EntityFrameworkCore;
using HypnoTech.Ecommerce.Dal.MongoDb;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Services;
using HypnoTech.Ecommerce.Frontend.Startup;
using HypnoTech.Ecommerce.GoogleListings;
using HypnoTech.EntityFrameworkCore.PostgreSql;
using HypnoTech.EntityFrameworkCore.SqlServer;
using HypnoTech.Frontend.Metadata;
using HypnoTech.Frontend.Startup;
using HypnoTech.Media.Dal.EntityFrameworkCore;
using HypnoTech.Media.Dal.MongoDb;
using HypnoTech.Media.Frontend;
using HypnoTech.MongoDb;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Demo.Website;

public sealed class Startup
{
    public Startup(IConfiguration configuration, IWebHostEnvironment environment)
    {
        Configuration = configuration;
        Environment = environment;
    }

    public IConfiguration Configuration { get; }

    public IWebHostEnvironment Environment { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        DemoModelMappings.Map();

        services.AddHttpContextAccessor();
        services.UseHypnoTech(Environment);
        services.AddPageMetadata(options =>
        {
            options.UseTitleRules(DemoSeo.Titles);
            options.Defaults = new PageMetadata
            {
                Description = "Lantern House is the fictional public example for the HypnoTech CMS, media and ecommerce engine."
            };
        });
        services.AddMediaFrontend<DemoAudioTrackEnrichmentService>(Configuration);
        services.AddEcommerce(Configuration, catalogue => catalogue
            .WithDefaultBrand("Lantern House")
            .WithDefaultCondition(ProductCondition.New));
        if (Configuration["Demo:MailingListOrigin"] is string origin)
        {
            services.AddMailingList("lantern", "news", new Uri(origin),
                "Email me occasional release and artist news from Lantern House. I can unsubscribe at any time.");
            services.AddCheckoutMailingList("/mailing-list/privacy");
        }
        services.AddGoogleListings(options =>
        {
            options.Seller = "Lantern House";
            options.ShopPath = "/Shop";
            options.PublishMarkup = Configuration.GetValue<bool>("GoogleListings:PublishMarkup");
            options.FeedPath = Configuration["GoogleListings:FeedPath"];
            options.Markets.Add(new("GB", "Standard post"));
            options.ProductPath = (links, product, option) =>
                links.GetPathByAction("Details", "Shop", new { slug = product.Slug, option });
        });
        services.AddDemoDiscovery(Configuration);
        services.AddScoped<CheckoutConfiguration, DemoPaymentSafety>();

        switch (Configuration.GetValue("Demo:Provider", "MongoDb"))
        {
            case "MongoDb":
                DemoMongoModelMappings.Map();
                services.Configure<MongoOptions>(Configuration.GetSection("Mongo"));
                services.AddTransient<IArticleRepository, MongoArticleRepository>();
                services.AddTransient<IArtistRepository, MongoArtistRepository>();
                services.AddTransient<IEventRepository, MongoEventRepository>();
                services.UseMongoDbForCommon(Configuration);
                services.UseMongoDbForEcommerce(Configuration);
                services.UseMongoDbForMedia(Configuration);
                break;

            case "PostgreSql":
                var postgresConnectionString = Configuration.GetConnectionString("PostgreSql") ??
                                               throw new InvalidOperationException(
                                                   "ConnectionStrings:PostgreSql is required for the PostgreSQL demo provider.");
                services.AddHypnoTechPostgreSql<PostgreSqlDemoWebsiteDbContext>(
                    postgresConnectionString,
                    configureLifecycle: lifecycle =>
                    {
                        // The Admin owns the schema and runs migrations before seeding.
                        lifecycle.ApplyMigrationsAtStartup = false;
                        lifecycle.SeedAtStartup = false;
                    });
                services.AddTransient<IArticleRepository, EntityFrameworkCoreArticleRepository>();
                services.AddTransient<IArtistRepository, EntityFrameworkCoreArtistRepository>();
                services.AddTransient<IEventRepository, EntityFrameworkCoreEventRepository>();
                services.UseEntityFrameworkCoreForCommon();
                services.UseEntityFrameworkCoreForEcommerce();
                services.UseEntityFrameworkCoreForMedia(Configuration);
                break;

            case "SqlServer":
                var sqlServerConnectionString = Configuration.GetConnectionString("SqlServer") ??
                                                throw new InvalidOperationException(
                                                    "ConnectionStrings:SqlServer is required for the SQL Server demo provider.");
                services.AddHypnoTechSqlServer<SqlServerDemoWebsiteDbContext>(
                    sqlServerConnectionString,
                    configureLifecycle: lifecycle =>
                    {
                        // The Admin owns the schema and runs migrations before seeding.
                        lifecycle.ApplyMigrationsAtStartup = false;
                        lifecycle.SeedAtStartup = false;
                    });
                services.AddTransient<IArticleRepository, EntityFrameworkCoreArticleRepository>();
                services.AddTransient<IArtistRepository, EntityFrameworkCoreArtistRepository>();
                services.AddTransient<IEventRepository, EntityFrameworkCoreEventRepository>();
                services.UseEntityFrameworkCoreForCommon();
                services.UseEntityFrameworkCoreForEcommerce();
                services.UseEntityFrameworkCoreForMedia(Configuration);
                break;

            default:
                throw new InvalidOperationException(
                    "Demo:Provider must be MongoDb, PostgreSql, or SqlServer.");
        }
    }

    public void Configure(IApplicationBuilder app)
    {
        app.Use(async (context, next) =>
        {
            if (DemoPaymentSafety.IsRealPaymentPath(context.Request.Path) &&
                !CheckoutConfiguration.PaypalEnabled((await context.RequestServices
                    .GetRequiredService<CheckoutConfiguration>().GetAsync(context.RequestAborted)).Paypal))
            {
                context.Response.StatusCode = StatusCodes.Status410Gone;
                await context.Response.WriteAsync(
                    "Real payment routes are disabled in the public HypnoTech demo. No payment was attempted.");
                return;
            }

            await next();
        });

        app.UseGoogleMerchantFeed();
        app.ConfigureHypnoTech(Environment, Configuration, endpoints =>
        {
            if (Configuration["Demo:MailingListOrigin"] != null)
            {
                endpoints.MapMailingListUnsubscribe();
                endpoints.MapGet("/mailing-list/privacy", () =>
                    "The demo stores your email, opt-in time and checkbox wording after payment. " +
                    "Use the unsubscribe link in an update to remove your entry.");
            }
        });
    }

}
