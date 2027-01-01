using System;
using System.Linq;
using System.Net.Mail;
using System.Text;
using System.Threading.Tasks;
using HypnoTech.Cms.Areas.Settings.ViewModels;
using HypnoTech.Cms.Services.Interfaces;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Emails.MailingLists;
using HypnoTech.Common.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SkiaSharp;

namespace HypnoTech.Cms.Areas.Settings.Controllers;

[Area("Settings")]
[RoleAuthorize(Permission)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
internal sealed class MailingListsController(
    MailingListService service, IAccountRepository accounts) : Controller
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

    [HttpGet]
    public IActionResult Compose() => View(new MailingListUpdate());

    [HttpPost]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage([FromForm] IFormFile files, [FromServices] ICmsImageUploadService images)
    {
        if (files == null || files.Length == 0)
        {
            return Ok(new { error = "Choose a JPEG or PNG image." });
        }

        await using var stream = files.OpenReadStream();
        using var codec = SKCodec.Create(stream);
        if (codec?.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png) ||
            (long)codec.Info.Width * codec.Info.Height > 40000000)
        {
            return Ok(new { error = "Choose a JPEG or PNG up to 40 megapixels." });
        }

        var extension = codec.EncodedFormat == SKEncodedImageFormat.Jpeg ? "jpg" : "png";
        await using var content = files.OpenReadStream();
        var image = new FormFile(content, 0, files.Length, "files", $"{Guid.NewGuid():N}.{extension}");
        var uploaded = await images.AddMeasuredImageAsync(image, "MailingList", 1200, 1200, HttpContext.RequestAborted);
        return Ok(new { url = uploaded.Path });
    }

    [HttpPost]
    public async Task<IActionResult> Review([FromForm] MailingListUpdate update, [FromForm] bool sendTest)
    {
        if (!ModelState.IsValid)
        {
            return View("Compose", update);
        }

        var token = HttpContext.RequestAborted;
        try
        {
            if (!sendTest)
            {
                ViewData["EmailPreview"] = await service.PreviewAsync(update.Subject, update.Message, token);
                ViewData["Count"] = await service.CountAsync(token);
                return View(update);
            }

            var editor = await accounts.GetUserByNameAsync(User.Identity.Name, token);
            if (!MailAddress.TryCreate(editor?.Email, out var address) || address.Address != editor.Email)
            {
                ModelState.AddModelError("", "Set a valid email address in My Account to receive a test.");
                return View("Compose", update);
            }

            await service.SendTestAsync(address.Address, update.Subject, update.Message, token);
            ViewData["TestResult"] = $"Test sent to {address.Address}.";
        }
        catch (FormatException)
        {
            ModelState.AddModelError("", "Check the message contains text or an uploaded image.");
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            ModelState.AddModelError("", "Could not prepare the update. Check the email template and delivery settings.");
        }
        return View("Compose", update);
    }

    [HttpPost]
    public async Task<IActionResult> Send([FromForm] MailingListUpdate update, [FromForm] bool confirm)
    {
        if (!confirm || !ModelState.IsValid)
        {
            return View("Compose", update);
        }

        try
        {
            var result = await service.SendToAllAsync(update.Subject, update.Message, HttpContext.RequestAborted);
            TempData["MailingListResult"] = $"Sent {result.Sent}. Skipped {result.Skipped}. Failed {result.Failed}.";
            return RedirectToAction(nameof(Index));
        }
        catch (FormatException)
        {
            ModelState.AddModelError("", "Check the message contains text or an uploaded image.");
            return View("Compose", update);
        }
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
