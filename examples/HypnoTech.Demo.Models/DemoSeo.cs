using HypnoTech.Common.Search;
using HypnoTech.Media.Models;

namespace HypnoTech.Demo.Models;

// One policy shared by the website and the editor. Content types only supply their source fields.
public static class DemoSeo
{
    public static readonly TitleRules Titles = new("Lantern House");
    public static readonly ImageDetails[] PreviewImages =
    [
        new("/Images/Demo/artwork-amber.svg", "Amber artwork"),
        new("/Images/Demo/artwork-indigo.svg", "Indigo artwork")
    ];

    public static readonly SearchContent<Article> Articles = new(a => a.Title,
        a => SearchText.Clean(a.Summary) ?? a.Body);
}
