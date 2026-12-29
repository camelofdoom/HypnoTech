using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using HtmlAgilityPack;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.GoogleListings;
using HypnoTech.Ecommerce.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

internal static class MerchantChecks
{
    private static readonly XNamespace G = "http://base.google.com/ns/1.0";
    private const string Feed = "/merchant.xml";

    internal static async Task<XElement[]> FeedAsync(HttpClient client, CancellationToken token)
    {
        using var response = await client.GetAsync(Feed, token);
        response.EnsureSuccessStatusCode();
        Assert.True(response.Headers.CacheControl.NoStore);
        Assert.Equal("application/xml", response.Content.Headers.ContentType.MediaType);
        var rss = XElement.Parse(await response.Content.ReadAsStringAsync(token));
        Assert.Equal("http://localhost:5100/Shop", rss.Element("channel").Element("link").Value);
        return rss.Descendants("item").ToArray();
    }

    private static async Task<JsonNode> DetailAsync(HttpClient client, XElement row, string expected, CancellationToken token)
    {
        var link = new Uri(row.Element(G + "link").Value);
        Assert.Equal("localhost:5100", link.Authority);
        var page = new HtmlDocument();
        page.LoadHtml(await client.GetStringAsync(link.PathAndQuery, token));
        var visible = page.DocumentNode.SelectSingleNode("//*[@data-option-price and not(@hidden)]");
        Assert.Contains(expected, WebUtility.HtmlDecode(visible.InnerText));
        var script = Assert.Single(page.DocumentNode.SelectNodes("//head/script[@data-hypnotech-meta]"));
        return JsonNode.Parse(script.InnerText);
    }

    internal static async Task VerifyVariantAsync(HttpClient client, CatalogueQuote quote, CancellationToken token)
    {
        var rows = await FeedAsync(client, token);
        Assert.Equal(2, rows.Length);
        var row = rows.Single(x => x.Element(G + "id").Value == quote.MerchantId);
        var selection = quote.Selection;
        Assert.Equal(selection.Product.Id, row.Element(G + "item_group_id").Value);
        Assert.EndsWith("?option=" + selection.Option.Id, row.Element(G + "link").Value);
        Assert.Equal(selection.Colour, row.Element(G + "color").Value);
        Assert.Equal("new", row.Element(G + "condition").Value);
        Assert.Equal(quote.Available.Value ? "in_stock" : "out_of_stock", row.Element(G + "availability").Value);
        string Price(decimal? price) => FormattableString.Invariant($"{price:0.00} GBP");
        Assert.Equal(Price(quote.RegularPrice), row.Element(G + "price").Value);
        Assert.Equal(Price(quote.StandardDelivery), row.Element(G + "shipping").Element(G + "price").Value);

        var visible = quote.Available.Value ? FormattableString.Invariant($"£{quote.CurrentPrice:0.00}") : "Sold out";
        var group = await DetailAsync(client, row, visible, token);
        Assert.Equal("ProductGroup", (string)group["@type"]);
        Assert.Equal(selection.Product.Id, (string)group["productGroupID"]);
        Assert.Equal("https://schema.org/color", (string)Assert.Single(group["variesBy"].AsArray()));
        var variant = group["hasVariant"].AsArray().Single(v => (string)v["productID"] == quote.MerchantId);
        Assert.Equal(selection.Sku, (string)variant["sku"]);
        Assert.Equal(row.Element(G + "image_link").Value, (string)variant["image"]);
        var offer = variant["offers"];
        Assert.Equal(row.Element(G + "link").Value, (string)offer["url"]);
        Assert.Equal(quote.CurrentPrice.Value, (decimal)offer["price"]);
        Assert.Equal(quote.Currency, (string)offer["priceCurrency"]);
        Assert.Equal(quote.Available.Value ? "https://schema.org/InStock" : "https://schema.org/OutOfStock",
            (string)offer["availability"]);
        var shipping = Assert.Single(offer["shippingDetails"].AsArray());
        Assert.Equal(quote.StandardDelivery.Value, (decimal)shipping["shippingRate"]["value"]);
        Assert.Null(shipping["deliveryTime"]);
        if (quote.SaleStartsAt.HasValue)
        {
            Assert.Equal(Price(quote.CurrentPrice), row.Element(G + "sale_price").Value);
            var interval = row.Element(G + "sale_price_effective_date").Value.Split('/');
            Assert.Equal(quote.SaleStartsAt, DateTimeOffset.Parse(interval[0], CultureInfo.InvariantCulture));
            Assert.Equal(quote.SaleEndsAt, DateTimeOffset.Parse(interval[1], CultureInfo.InvariantCulture));
            Assert.Equal(quote.SaleStartsAt, (DateTimeOffset)offer["validFrom"]);
            Assert.Equal(quote.SaleEndsAt, (DateTimeOffset)offer["validThrough"]);
            Assert.Equal(quote.RegularPrice.Value, (decimal)offer["priceSpecification"]["price"]);
        }
        else
        {
            Assert.Null(row.Element(G + "sale_price"));
            Assert.Null(offer["priceSpecification"]);
        }
    }

    internal static async Task VerifyCatalogueAsync(IServiceProvider services, IMongoDatabase db, HttpClient client,
        CancellationToken token)
    {
        using var head = new HttpRequestMessage(HttpMethod.Head, Feed);
        using var headers = await client.SendAsync(head, token);
        Assert.Equal(HttpStatusCode.OK, headers.StatusCode);
        Assert.Empty(await headers.Content.ReadAsStringAsync(token));
        using var post = await client.PostAsync(Feed, null, token);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, post.StatusCode);

        static MerchItem Product(string slug) => new()
        {
            Id = ObjectId.GenerateNewId().ToString(),
            Slug = slug,
            Category = "Shop",
            SubCategory = "Prints",
            ImagePath = "/Images/Demo/artwork-amber.svg",
            Name = "Lantern — " + slug,
            Description = "Été & light </script><script>unwanted()</script>",
            Price = "12.50",
            Availability = "InStock",
            MerchantListing = "Include",
            PostageProfile = "Small parcel"
        };
        var first = Product("first-edition");
        first.Gtin = "4006381333931";
        first.Mpn = "L-A";
        var second = Product("second-edition");
        var sizes = Product("sizes");
        sizes.Options =
        [
            new() { Id = ObjectId.GenerateNewId().ToString(), Name = "Small blue", Size = "S", Colour = "Blue" },
            new() { Id = ObjectId.GenerateNewId().ToString(), Name = "Large red", Size = "L", Colour = "Red" }
        ];
        var invalid = Product("invalid");
        invalid.Gtin = "4006381333932";
        MerchItem[] fixtures = [first, second, sizes, invalid];
        var collection = db.GetCollection<MerchItem>("merches");
        await collection.InsertManyAsync(fixtures, cancellationToken: token);
        var catalogue = services.GetRequiredService<MerchantCatalogue>();
        var options = services.GetRequiredService<MerchantOptions>();
        var mapping = services.GetRequiredService<IOptions<CatalogueOptions>>().Value;
        var market = options.Markets.Single();
        try
        {
            var rows = await FeedAsync(client, token);
            Assert.Equal(6, rows.Length);
            foreach (var edition in new[] { first, second })
            {
                var row = rows.Single(x => x.Element(G + "id").Value == edition.Id);
                Assert.Null(row.Element(G + "item_group_id"));
                Assert.Equal(edition.Description, row.Element(G + "description").Value);
                Assert.Equal(edition.Gtin, row.Element(G + "gtin")?.Value);
                Assert.Equal(edition.Mpn, row.Element(G + "mpn")?.Value);
                Assert.Equal("12.50 GBP", row.Element(G + "price").Value);
                var json = await DetailAsync(client, row, "£12.50", token);
                Assert.Equal("Product", (string)json["@type"]);
                Assert.Equal(edition.Description, (string)json["description"]);
                Assert.Equal(edition.Gtin, (string)json["gtin"]);
                Assert.Equal(edition.Mpn, (string)json["mpn"]);
                Assert.Equal(12.50m, (decimal)json["offers"]["price"]);
                Assert.Null(json["sku"]);
                Assert.Null(json["color"]);
            }

            var variants = rows.Where(r => r.Element(G + "item_group_id")?.Value == sizes.Id).ToArray();
            Assert.Equal(2, variants.Length);
            var group = await DetailAsync(client, variants[0], "£12.50", token);
            Assert.Equal(2, group["variesBy"].AsArray().Count);
            foreach (var row in variants)
            {
                var variant = group["hasVariant"].AsArray().Single(v => (string)v["url"] == row.Element(G + "link").Value);
                var axes = row.Elements(G + "variant_option").ToDictionary(
                    x => x.Element(G + "name").Value, x => x.Element(G + "value").Value);
                Assert.Equal((string)variant["size"], axes["size"]);
                Assert.Equal((string)variant["color"], axes["color"]);
            }

            var report = await catalogue.ReviewAsync(DateTimeOffset.UtcNow, token);
            Assert.Contains(report.Issues, x => x.ProductId == invalid.Id && x.Reason.Contains("GTIN"));
            Assert.DoesNotContain(rows, x => x.Element(G + "id").Value == invalid.Id);
            var original = report.Snapshot().ToArray();
            await collection.UpdateOneAsync(x => x.Id == sizes.Id,
                Builders<MerchItem>.Update.Set(x => x.Name, "Revised").Set(x => x.Slug, "renamed"),
                cancellationToken: token);
            var renamed = await catalogue.ReviewAsync(DateTimeOffset.UtcNow, token);
            Assert.Empty(renamed.Compare(original));
            Assert.Contains(renamed.Products, p => p.GroupId == sizes.Id && p.Url.EndsWith("/renamed"));

            MerchantSnapshot[] historic =
            [
                new(sizes.Id, sizes.Options[0].Id, "old-id", "old-group", 20m, 18m, false, new() { ["GB"] = 6m }),
                new(sizes.Id, "discontinued", "retired", "old-group", 12m, 12m, true, new())
            ];
            var changes = renamed.Compare(historic).Select(x => x.Reason).ToArray();
            Assert.Contains(changes, x => x.StartsWith("Offer ID changed"));
            Assert.Contains(changes, x => x.StartsWith("Group ID changed"));
            Assert.Contains("Missing variant", changes);
            Assert.Contains("Regular or current price changed", changes);
            Assert.Contains("Availability changed", changes);
            Assert.Contains("Shipping changed", changes);

            mapping.HistoricalMerchantId = x => x.Product.Id == first.Id || x.Product.Id == second.Id ? "duplicate" : null;
            var duplicates = await catalogue.ReviewAsync(DateTimeOffset.UtcNow, token);
            Assert.Equal(2, duplicates.Issues.Count(x => x.Reason.Contains("Duplicate merchant ID")));
            Assert.DoesNotContain(duplicates.Snapshot(), x => x.Id == "duplicate");
            mapping.HistoricalMerchantId = null;

            options.IsPublished = item => item.Id != first.Id;
            options.ExternalOnly = item => item.Id == second.Id;
            options.Markets[0] = market with { AccountShipping = true };
            options.ReturnPolicyLabel = "prints";
            var filtered = await FeedAsync(client, token);
            Assert.Equal(4, filtered.Length);
            Assert.All(filtered, row =>
            {
                Assert.Null(row.Element(G + "shipping"));
                Assert.Equal("prints", row.Element(G + "return_policy_label").Value);
            });
            foreach (var edition in new[] { first, second })
            {
                var json = await DetailAsync(client, rows.Single(x => x.Element(G + "id").Value == edition.Id),
                    "£12.50", token);
                Assert.Null(json["offers"]);
            }
            var renamedRow = filtered.First(x => x.Element(G + "item_group_id")?.Value == sizes.Id);
            var newGroup = await DetailAsync(client, renamedRow, "£12.50", token);
            Assert.Null(newGroup["hasVariant"][0]["offers"]["shippingDetails"]);
            options.PublishMarkup = false;
            Assert.Equal(4, (await FeedAsync(client, token)).Length);
            Assert.Null((await DetailAsync(client, renamedRow, "£12.50", token))["hasVariant"]);
            options.PublishMarkup = true;
            options.StoreOpen = () => false;
            using var closed = await client.GetAsync(Feed, token);
            Assert.Equal(HttpStatusCode.NotFound, closed.StatusCode);
            Assert.Empty((await catalogue.ReviewAsync(DateTimeOffset.UtcNow, token)).Products);
            Assert.Null((await DetailAsync(client, renamedRow, "£12.50", token))["hasVariant"]);
        }
        finally
        {
            mapping.HistoricalMerchantId = null;
            options.IsPublished = _ => true;
            options.ExternalOnly = _ => false;
            options.Markets[0] = market;
            options.ReturnPolicyLabel = null;
            options.PublishMarkup = true;
            options.StoreOpen = () => true;
            await collection.DeleteManyAsync(Builders<MerchItem>.Filter.In(x => x.Id, fixtures.Select(x => x.Id)), token);
        }
    }
}
