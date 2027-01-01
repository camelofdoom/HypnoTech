using System.Linq;
using System.Text;
using System.Threading.Tasks;
using HypnoTech.Cms.Areas.Settings.ViewModels;
using HypnoTech.Common.Emails.MailingLists;
using HypnoTech.Common.Security;
using Microsoft.AspNetCore.Mvc;

namespace HypnoTech.Cms.Areas.Settings.Controllers;

[Area("Settings")]
[RoleAuthorize(Permission)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
internal sealed class MailingListsController(MailingListService service) : Controller
{
    internal const string Permission = "mailinglists";

    [HttpGet]
    public Task<IActionResult> Index() => Search(null);

    [HttpPost]
    public async Task<IActionResult> Search([FromForm] string search, [FromForm] int page = 1)
    {
        const int size = 50;
        if (page < 1 || page > int.MaxValue / size || search?.Length > 254)
        {
            return BadRequest();
        }

        var token = HttpContext.RequestAborted;
        var count = await service.CountAsync(token);
        var rows = await service.SearchAsync(search, (page - 1) * size, size + 1, token);
        return View("Index", new MailingListViewModel(search, count, rows.Take(size).ToList(), page, rows.Count > size));
    }

    [HttpPost]
    public async Task<IActionResult> Unsubscribe([FromForm] string token)
    {
        await service.UnsubscribeAsync(token, HttpContext.RequestAborted);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Export()
    {
        var subscribers = await service.SearchAsync(null, 0, int.MaxValue, HttpContext.RequestAborted);
        var csv = new StringBuilder("email\r\n");
        foreach (var subscriber in subscribers)
        {
            var address = subscriber.Email;
            csv.Append('"');
            if (address[0] is '=' or '+' or '-' or '@')
            {
                csv.Append('\'');
            }
            csv.Append(address.Replace("\"", "\"\"")).Append("\"\r\n");
        }
        return File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "subscribers.csv");
    }
}
