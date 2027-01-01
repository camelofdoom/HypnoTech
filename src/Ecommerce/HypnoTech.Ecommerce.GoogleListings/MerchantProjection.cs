using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Models.Basket;
using HypnoTech.Frontend.Metadata;
using Microsoft.AspNetCore.Routing;

namespace HypnoTech.Ecommerce.GoogleListings;

internal sealed class MerchantProjection(MerchantOptions options, PublicUrls urls, LinkGenerator links,
    List<MerchantIssue> issues)
{
    private string ProductUrl(MerchItem product, string optionId)
    {
        var path = options.ProductPath(links, product, optionId);
        if (path == null || !path.StartsWith('/') || path.Contains('#'))
        {
            return null;
        }

        return urls.Absolute(path);
    }

    internal MerchantOffer Offer(BasketItemSummary unit, CatalogueQuote[] quotes)
    {
        MerchantOffer Skip(string reason)
        {
            issues.Add(new(unit.MerchId, unit.OptionId, reason));
            return null;
        }

        var quote = quotes[0];
        var shipping = new List<MerchantShipping>();
        for (var i = 0; i < quotes.Length; i++)
        {
            var destination = quotes[i];
            var market = options.Markets[i];
            if (!destination.CanPublish)
            {
                return Skip($"{market.Country} — {destination.PublicationIssue}");
            }

            if (destination.StandardDelivery is not decimal cost || cost < 0 || decimal.Round(cost, 2) != cost)
            {
                return Skip($"Invalid standard delivery for {market.Country}");
            }

            if (destination.MerchantId != quote.MerchantId || destination.CurrentPrice != quote.CurrentPrice ||
                destination.RegularPrice != quote.RegularPrice || destination.Available != quote.Available)
            {
                return Skip("Inconsistent offer across destinations");
            }

            shipping.Add(new(market, cost));
        }

        var item = quote.Selection;
        if (!ValidId(quote.MerchantId))
        {
            return Skip("Missing or invalid merchant ID (maximum 50 characters)");
        }

        if (quote.CurrentPrice is not > 0 || quote.RegularPrice is not > 0 ||
            quote.CurrentPrice > quote.RegularPrice || decimal.Round(quote.RegularPrice.Value, 2) != quote.RegularPrice ||
            decimal.Round(quote.CurrentPrice.Value, 2) != quote.CurrentPrice)
        {
            return Skip("Invalid price");
        }

        if (quote.Available == null)
        {
            return Skip("Unknown availability");
        }

        var title = item.Option == null ? item.Product.Name : $"{item.Product.Name} - {item.Option.Name}";
        if (string.IsNullOrWhiteSpace(item.Product.Name) || string.IsNullOrWhiteSpace(item.Product.Description) ||
            item.Option != null && string.IsNullOrWhiteSpace(item.Option.Name) ||
            title.Length > 150 || item.Product.Description.Length > 5000)
        {
            return Skip("Missing or oversized title or description");
        }

        if (!ValidText(title, item.Product.Description, item.Brand, item.Sku, item.Mpn, item.Size, item.Colour))
        {
            return Skip("Invalid XML characters");
        }

        if (item.Brand?.Length > 70 || item.Mpn?.Length > 70 || item.Size?.Length > 100 || item.Colour?.Length > 100)
        {
            return Skip("Oversized product attribute");
        }

        if (!string.IsNullOrWhiteSpace(item.Gtin) && !ValidGtin(item.Gtin))
        {
            return Skip("Invalid GTIN");
        }

        var condition = item.Condition?.Trim().ToLowerInvariant();
        if (condition is not ("new" or "used" or "refurbished"))
        {
            return Skip("Missing or unknown condition");
        }

        var url = ProductUrl(item.Product, item.Option?.Id);
        var image = urls.Absolute(item.ImagePath);
        if (url == null || url.Length > 2000 || image == null || image.Length > 2000)
        {
            return Skip("Missing or invalid landing page or image URL");
        }

        return new(quote, title, url, image, condition, shipping);
    }

    internal List<MerchantProduct> Products(List<MerchantOffer> offers)
    {
        var duplicates = DuplicateValues(offers.Select(o => o.Id));
        var groups = offers.GroupBy(o => o.Quote.Selection.Product.Id).ToArray();
        var repeatedGroups = DuplicateValues(groups.Where(g => g.First().Quote.Selection.Option != null)
            .Select(g => options.GroupId(g.First().Quote.Selection.Product)));
        var products = new List<MerchantProduct>();
        foreach (var group in groups)
        {
            var product = group.First().Quote.Selection.Product;
            var variants = group.Where(row =>
            {
                if (!duplicates.Contains(row.Id))
                {
                    return true;
                }

                issues.Add(new(product.Id, row.Quote.Selection.Option?.Id, $"Duplicate merchant ID {row.Id}"));
                return false;
            }).ToArray();
            if (variants.Length == 0)
            {
                continue;
            }

            var parent = ProductUrl(product, null);
            var axes = new List<string>();
            string groupId = null;
            if (parent == null)
            {
                issues.Add(new(product.Id, null, "Missing product landing page"));
                continue;
            }
            if (product.Options is { Count: > 0 })
            {
                groupId = options.GroupId(product);
                if (!ValidId(groupId) || repeatedGroups.Contains(groupId) ||
                    variants.Any(row => string.Equals(row.Id, groupId, StringComparison.OrdinalIgnoreCase)))
                {
                    issues.Add(new(product.Id, null, "Invalid or duplicate group ID"));
                    continue;
                }

                // Keep a real group's identity when one option is withheld from publication.
                var selections = variants.Select(v => v.Quote.Selection).ToArray();
                var dimensions = selections.Length > 1 ? selections :
                    product.Options.Select(o => MerchSelection.Resolve(product, o.Id)).OfType<MerchSelection>().ToArray();
                if (Varies(dimensions.Select(v => v.Size?.Trim()).ToArray()))
                {
                    axes.Add("size");
                }

                if (Varies(dimensions.Select(v => v.Colour?.Trim()).ToArray()))
                {
                    axes.Add("color");
                }

                var keys = selections.Select(v => (axes.Contains("size") ? v.Size.Trim().ToUpperInvariant() : "",
                    axes.Contains("color") ? v.Colour.Trim().ToUpperInvariant() : ""));
                if (variants.Any(v => v.Url == parent) || variants.Select(v => v.Url).Distinct().Count() != variants.Length ||
                    keys.Distinct().Count() != variants.Length)
                {
                    issues.Add(new(product.Id, null, "Variants need distinct selected links and size or colour values"));
                    continue;
                }
                if (axes.Count == 0)
                {
                    groupId = null;
                }
            }
            products.Add(new(product.Name, parent, groupId, axes, variants));
        }
        return products;
    }

    private static bool Varies(string[] values) => values.All(v => !string.IsNullOrWhiteSpace(v))
        && values.Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1;

    private static HashSet<string> DuplicateValues(IEnumerable<string> values) =>
        values.GroupBy(v => v, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
            .Select(g => g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id.Length <= 50 &&
        id.Trim() == id && !id.Any(char.IsControl) && ValidText(id);

    internal static bool ValidText(params string[] values)
    {
        try
        {
            foreach (var value in values)
            {
                if (value != null)
                {
                    XmlConvert.VerifyXmlChars(value);
                }
            }

            return true;
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static bool ValidGtin(string value)
    {
        if (value.Length is not (8 or 12 or 13 or 14) || !value.All(char.IsAsciiDigit))
        {
            return false;
        }

        var sum = 0;
        for (var i = 0; i < value.Length; i++)
        {
            sum += (value[^(i + 1)] - '0') * (i % 2 == 0 ? 1 : 3);
        }

        return sum > 0 && sum % 10 == 0;
    }
}
