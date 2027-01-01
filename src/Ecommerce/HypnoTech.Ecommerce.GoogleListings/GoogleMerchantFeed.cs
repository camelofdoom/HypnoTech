using System;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;

namespace HypnoTech.Ecommerce.GoogleListings;

public static class GoogleMerchantFeed
{
    private static readonly XNamespace G = "http://base.google.com/ns/1.0";

    public static XElement Create(MerchantReport report, MerchantOptions options, string shopUrl) =>
        new("rss", new XAttribute("version", "2.0"), new XAttribute(XNamespace.Xmlns + "g", G),
            new XElement("channel",
                new XElement("title", options.Seller),
                new XElement("link", shopUrl),
                new XElement("description", options.Seller),
                from product in report.Products
                from row in product.Offers
                select Item(product, row, options.ReturnPolicyLabel)));

    private static XElement Item(MerchantProduct product, MerchantOffer row, string policy)
    {
        var quote = row.Quote;
        var item = quote.Selection;
        string Price(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture) + " " + quote.Currency;
        var xml = new XElement("item",
            Field("id", row.Id), Field("title", row.Title), Field("description", item.Product.Description),
            Field("link", row.Url), Field("image_link", row.Image),
            Field("brand", item.Brand), Field("gtin", item.Gtin), Field("mpn", item.Mpn),
            Field("condition", row.Condition), Field("availability", quote.Available.Value ? "in_stock" : "out_of_stock"),
            Field("price", Price(quote.RegularPrice.Value)), Field("color", item.Colour), Field("size", item.Size),
            Field("return_policy_label", policy));

        if (product.GroupId != null)
        {
            xml.Add(Field("item_group_id", product.GroupId), Field("item_group_title", product.Title));
            foreach (var axis in product.VariesBy)
            {
                xml.Add(new XElement(G + "variant_option", Field("name", axis),
                    Field("value", axis == "size" ? item.Size : item.Colour)));
            }
        }
        if (row.OnSale)
        {
            xml.Add(Field("sale_price", Price(quote.CurrentPrice.Value)));
            if (quote.SaleStartsAt is { } start && quote.SaleEndsAt is { } end)
            {
                xml.Add(Field("sale_price_effective_date", $"{Timestamp(start)}/{Timestamp(end)}"));
            }
        }
        foreach (var rate in row.Shipping.Where(r => !r.Market.AccountShipping))
        {
            var shipping = new XElement(G + "shipping", Field("country", rate.Market.Country),
                Field("service", rate.Market.Service), Field("price", Price(rate.Cost)));
            if (rate.Market.Days is { } days)
            {
                shipping.Add(new XElement(G + "min_handling_time", days.MinHandling),
                    new XElement(G + "max_handling_time", days.MaxHandling),
                    new XElement(G + "min_transit_time", days.MinTransit),
                    new XElement(G + "max_transit_time", days.MaxTransit));
            }

            xml.Add(shipping);
        }
        return xml;
    }

    private static XElement Field(string key, string value) =>
        string.IsNullOrWhiteSpace(value) ? null : new XElement(G + key, value);

    private static string Timestamp(DateTimeOffset value) =>
        value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
}
