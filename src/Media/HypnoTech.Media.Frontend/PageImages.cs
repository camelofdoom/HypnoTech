using System.Collections.Generic;
using HypnoTech.Common.Search;
using HypnoTech.Media.Models;

namespace HypnoTech.Media.Frontend;

public sealed record PageImages(ImageDetails Hero, ImageDetails Share);

public static class PageImageExtensions
{
    public static PageImages Images(this ISeoPage page, string path, IEnumerable<ImageDetails> choices)
    {
        var seo = page.Seo;
        var hero = new ImageDetails(path, seo?.Decorative == true ? "" : seo?.ImageAlt,
            seo?.Caption, seo?.Width, seo?.Height);
        return new(hero, hero.ForSharing(choices, seo?.SocialImagePath, seo?.SocialAlt));
    }
}
