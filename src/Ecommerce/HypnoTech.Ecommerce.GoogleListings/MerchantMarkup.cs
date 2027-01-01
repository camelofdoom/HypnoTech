using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace HypnoTech.Ecommerce.GoogleListings;

// Return a node to PageMetadata. Phase 1 owns serialization for both HTML and partial navigation.
internal static class MerchantMarkup
{
    private const string Schema = "https://schema.org/";

    internal static JsonObject Create(MerchantProduct product, string seller)
    {
        var root = product.GroupId == null ? Variant(product.Offers.Single(), seller) : new JsonObject
        {
            ["@type"] = "ProductGroup",
            ["productGroupID"] = product.GroupId,
            ["name"] = product.Title,
            ["description"] = product.Offers[0].Quote.Selection.Product.Description,
            ["url"] = product.Url,
            ["variesBy"] = new JsonArray(product.VariesBy.Select(axis => JsonValue.Create(Schema + axis)).ToArray()),
            ["hasVariant"] = new JsonArray(product.Offers.Select(row => Variant(row, seller)).ToArray())
        };
        var brand = product.Offers[0].Quote.Selection.Brand;
        if (product.GroupId != null && !string.IsNullOrWhiteSpace(brand) &&
            product.Offers.All(row => row.Quote.Selection.Brand == brand))
        {
            root["brand"] = new JsonObject { ["@type"] = "Brand", ["name"] = brand };
        }

        root["@context"] = "https://schema.org";
        return root;
    }

    private static JsonObject Variant(MerchantOffer row, string seller)
    {
        var quote = row.Quote;
        var item = quote.Selection;
        var offer = new JsonObject
        {
            ["@type"] = "Offer",
            ["seller"] = new JsonObject { ["@type"] = "Organization", ["name"] = seller },
            ["url"] = row.Url,
            ["price"] = quote.CurrentPrice.Value,
            ["priceCurrency"] = quote.Currency,
            ["itemCondition"] = Schema + CultureInfo.InvariantCulture.TextInfo.ToTitleCase(row.Condition) + "Condition",
            ["availability"] = Schema + (quote.Available.Value ? "InStock" : "OutOfStock")
        };
        if (row.OnSale)
        {
            offer["priceSpecification"] = new JsonObject
            {
                ["@type"] = "UnitPriceSpecification",
                ["priceType"] = Schema + "StrikethroughPrice",
                ["price"] = quote.RegularPrice.Value,
                ["priceCurrency"] = quote.Currency
            };
            if (quote.SaleStartsAt.HasValue)
            {
                offer["validFrom"] = quote.SaleStartsAt.Value;
            }

            if (quote.SaleEndsAt.HasValue)
            {
                offer["validThrough"] = quote.SaleEndsAt.Value;
            }
        }

        var rates = row.Shipping.Where(rate => !rate.Market.AccountShipping)
            .Select(rate => Shipping(rate, quote.Currency)).ToArray();
        if (rates.Length > 0)
        {
            offer["shippingDetails"] = new JsonArray(rates);
        }

        var result = new JsonObject
        {
            ["@type"] = "Product",
            ["productID"] = row.Id,
            ["name"] = row.Title,
            ["description"] = item.Product.Description,
            ["url"] = row.Url,
            ["image"] = row.Image,
            ["offers"] = offer
        };
        if (!string.IsNullOrWhiteSpace(item.Brand))
        {
            result["brand"] = new JsonObject { ["@type"] = "Brand", ["name"] = item.Brand };
        }

        if (!string.IsNullOrWhiteSpace(item.Sku))
        {
            result["sku"] = item.Sku;
        }

        if (!string.IsNullOrWhiteSpace(item.Gtin))
        {
            result["gtin"] = item.Gtin;
        }

        if (!string.IsNullOrWhiteSpace(item.Mpn))
        {
            result["mpn"] = item.Mpn;
        }

        if (!string.IsNullOrWhiteSpace(item.Size))
        {
            result["size"] = item.Size;
        }

        if (!string.IsNullOrWhiteSpace(item.Colour))
        {
            result["color"] = item.Colour;
        }

        return result;
    }

    private static JsonObject Shipping(MerchantShipping rate, string currency)
    {
        var result = new JsonObject
        {
            ["@type"] = "OfferShippingDetails",
            ["shippingDestination"] = new JsonObject
            {
                ["@type"] = "DefinedRegion",
                ["addressCountry"] = rate.Market.Country
            },
            ["shippingRate"] = new JsonObject
            {
                ["@type"] = "MonetaryAmount",
                ["value"] = rate.Cost,
                ["currency"] = currency
            }
        };
        if (rate.Market.Days is { } days)
        {
            result["deliveryTime"] = new JsonObject
            {
                ["@type"] = "ShippingDeliveryTime",
                ["handlingTime"] = Range(days.MinHandling, days.MaxHandling),
                ["transitTime"] = Range(days.MinTransit, days.MaxTransit)
            };
        }

        return result;
    }

    private static JsonObject Range(int min, int max) => new()
    {
        ["@type"] = "QuantitativeValue",
        ["minValue"] = min,
        ["maxValue"] = max,
        ["unitCode"] = "DAY"
    };
}
