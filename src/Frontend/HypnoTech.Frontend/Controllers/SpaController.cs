using System;
using System.Linq;
using HypnoTech.Frontend.Ajax;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace HypnoTech.Frontend.Controllers
{
    public abstract class SpaController : Controller
    {
        public ActionResult AjaxPartialView()
        {
            return AjaxPartialView(ControllerContext.ActionDescriptor.ActionName);
        }

        public ActionResult AjaxPartialView(string viewName)
        {
            return AjaxPartialView(null, viewName);
        }

        public ActionResult AjaxPartialView(object viewModel)
        {
            return AjaxPartialView(viewModel, ControllerContext.ActionDescriptor.ActionName);
        }

        public ActionResult AjaxPartialView(object viewModel, string viewName)
        {
            const string partialHeader = "X-Partial-Request";
            var vary = Response.Headers.GetCommaSeparatedValues(HeaderNames.Vary);
            if (!vary.Contains("*") && !vary.Contains(partialHeader, StringComparer.OrdinalIgnoreCase))
            {
                Response.Headers.AppendCommaSeparatedValues(HeaderNames.Vary, partialHeader);
            }
            if (Request.Headers.ContainsKey(partialHeader))
            {
                return new AjaxPartialViewResult(this, viewModel, viewName);
            }

            return View(viewName, viewModel);
        }
    }
}
