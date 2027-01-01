using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using HypnoTech.Demo.Models;
using HypnoTech.Demo.Website.Dal;
using HypnoTech.Frontend.Attributes;
using HypnoTech.Frontend.Controllers;
using Microsoft.AspNetCore.Mvc;

namespace HypnoTech.Demo.Website.Controllers;

public sealed class ArticlesController : SpaController
{
    private readonly IArticleRepository _articles;

    public ArticlesController(IArticleRepository articles)
    {
        _articles = articles;
    }

    [NavigationLink("articles")]
    public async Task<IActionResult> Index()
    {
        var articles = await _articles.GetAllAsync(HttpContext.RequestAborted);
        const int pageSize = 10;
        var page = 1;
        if (Request.Query.TryGetValue("page", out var input) &&
            (input.Count != 1 || !int.TryParse(input[0], NumberStyles.None, CultureInfo.InvariantCulture, out page) ||
             page < 1 || (page > 1 && (page - 1L) * pageSize >= articles.Count)))
        {
            return NotFound();
        }
        var sorted = articles.OrderByDescending(item => item.PublishedAt).ToList();
        ViewData["Page"] = page;
        ViewData["HasNext"] = page * (long)pageSize < sorted.Count;
        return AjaxPartialView(sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList());
    }

    [HttpGet("articles/{slug}")]
    public async Task<IActionResult> Details(string slug)
    {
        var article = await _articles.GetBySlugAsync(slug, HttpContext.RequestAborted);
        return article == null ? NotFound() : AjaxPartialView(article);
    }
}
