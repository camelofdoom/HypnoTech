using HypnoTech.Cms.Areas.Settings.Controllers;
using HypnoTech.Cms.Mvc;
using HypnoTech.Common.Security;
using Microsoft.Extensions.DependencyInjection;

namespace HypnoTech.Cms.Startup;

public static class MailingListManagementExtensions
{
    public static IMvcBuilder AddMailingListManagement(this IMvcBuilder mvc)
    {
        RoleStore.RegisterSettingsRole(MailingListsController.Permission);
        mvc.ConfigureApplicationPartManager(manager =>
            manager.FeatureProviders.Add(new MailingListControllerFeatureProvider()));
        mvc.Services.AddTransient<MailingListsController>();
        mvc.Services.PostConfigure<CmsOptions>(options =>
        {
            options.SettingsPages ??= [];
            options.SettingsPages.Add(new AdminSettingsLink
            {
                Page = "MailingLists",
                Text = "Mailing lists",
                Icon = "fa fa-envelope",
                Role = MailingListsController.Permission
            });
        });
        return mvc;
    }
}
