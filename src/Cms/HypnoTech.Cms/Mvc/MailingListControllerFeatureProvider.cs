using System.Collections.Generic;
using System.Reflection;
using HypnoTech.Cms.Areas.Settings.Controllers;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace HypnoTech.Cms.Mvc;

internal sealed class MailingListControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
{
    public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
    {
        feature.Controllers.Add(typeof(MailingListsController).GetTypeInfo());
    }
}
