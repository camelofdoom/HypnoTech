using System;
using HypnoTech.Common.Services;
using HypnoTech.Common.StaticWebAssets;
using HypnoTech.Frontend.Ajax;
using HypnoTech.Frontend.Caching;
using HypnoTech.Frontend.HostedServices;
using HypnoTech.Frontend.Metadata;
using HypnoTech.Frontend.Discovery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Net.Http.Headers;
using HypnoTech.Common.Security;
using HypnoTech.Frontend.Attributes;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;

namespace HypnoTech.Frontend.Startup
{
    public static class StartupExtensions
    {
        public static IServiceCollection AddPageMetadata(this IServiceCollection services, Action<PageMetadataOptions> configure)
        {
            services.Configure(configure);
            services.TryAddSingleton<PublicUrls>();
            services.TryAddSingleton<PageMetadataResolver>();
            return services;
        }

        public static void UseHypnoTech(this IServiceCollection services, IWebHostEnvironment env)
        {
            services.AddTransient<IUploadedFilesService, UploadedFilesService>();
            services.TryAddSingleton<IActionResultExecutor<AjaxPartialViewResult>, AjaxPartialViewResultExecutor>();
            services.AddScoped<ApiAuthorizeAttribute>();
            StaticFiles.RegisterStaticFiles(env);
            SiteAssetManifest.Register(env);
            services.AddHostedService<NavBarCacheHostedService>();

            services.AddMvc();
        }

        public static void ConfigureHypnoTech(this IApplicationBuilder app, IWebHostEnvironment env, IConfiguration config)
            => app.ConfigureHypnoTech(env, config, null);

        public static void ConfigureHypnoTech(this IApplicationBuilder app, IWebHostEnvironment env,
            IConfiguration config, Action<IEndpointRouteBuilder> mapEndpoints)
        {
            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                app.UseStaticFiles();
            }
            else
            {
                app.UseExceptionHandler("/Error/500");

                app.UseHsts();

                app.UseStaticFiles(new StaticFileOptions
                {
                    OnPrepareResponse = context =>
                    {
                        context.Context.Response.Headers[HeaderNames.CacheControl] = "public,max-age=31536000";
                    }
                });
            }

            app.UseCookiePolicy(new CookiePolicyOptions
            {
                CheckConsentNeeded = context => false,
                HttpOnly = HttpOnlyPolicy.Always,
                Secure = CookieSecurePolicy.Always,
                MinimumSameSitePolicy = Microsoft.AspNetCore.Http.SameSiteMode.Strict
            });

            app.UseSecureResponseHeaders(config);

            app.UseStatusCodePagesWithReExecute("/Error/{0}");

            if (app.ApplicationServices.GetService<DiscoveryOptions>() != null)
            {
                app.UsePublicDiscovery();
            }

            app.UseRouting();
            app.UseEndpoints(endpoints =>
            {
                mapEndpoints?.Invoke(endpoints);
                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");
            });

        }
    }
}
