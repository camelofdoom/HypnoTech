using System.Globalization;
using System.Linq;

namespace HypnoTech.Ecommerce.Models;

// Resolve the option within its parent. An unreviewed product remains purchasable on upgrade.
public sealed class MerchSelection
{
    public MerchItem Product { get; }
    public MerchOption Option { get; }
    public bool? Available { get; }
    public decimal? Price { get; }
    public bool CanBuy { get; }
    public bool Listed => Product.MerchantListing == "Include" && string.IsNullOrWhiteSpace(Option?.MerchantListing);
    public string MerchantId => Option == null ? Product.Id : $"{Product.Id}:{Option.Id}";

    // Variant identifiers must never silently identify the parent instead.
    public string Sku => Option == null ? Product.Sku : Option.Sku;
    public string Gtin => Option == null ? Product.Gtin : Option.Gtin;
    public string Mpn => Option == null ? Product.Mpn : Option.Mpn;
    public string Brand => Shared(Option?.Brand, Product.Brand);
    public string Condition => Shared(Option?.Condition, Product.Condition);
    public string Colour => Shared(Option?.Colour, Product.Colour);
    public string Size => Shared(Option?.Size, Product.Size);
    public string ImagePath => Shared(Option?.ImagePath, Product.ImagePath);

    private static string Shared(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value;

    private MerchSelection(MerchItem product, MerchOption option)
    {
        Product = product;
        Option = option;
        var inherited = option?.Availability is null or "" or "InStock";
        Available = (product.Availability, option?.Availability) switch
        {
            ("SoldOut", _) or (_, "SoldOut") => false,
            ("InStock", _) when inherited => true,
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(option?.Price))
        {
            Price = ParseOverride(option.Price);
        }
        else if (decimal.TryParse(product.Price, out var price) && price >= 0)
        {
            // Existing product prices use the host culture, as in the CMS money input.
            Price = price;
        }

        // Unknown non-empty values need review and cannot enable buying.
        CanBuy = Price.HasValue && inherited && product.Availability is null or "" or "InStock";
    }

    public static decimal? ParseOverride(string value) =>
        decimal.TryParse(value?.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price) &&
        price > 0 && decimal.Round(price, 2) == price ? price : null;

    public static MerchSelection Resolve(MerchItem product, string optionId)
    {
        if (product == null)
        {
            return null;
        }
        if (product.Options is not { Count: > 0 })
        {
            return string.IsNullOrEmpty(optionId) ? new MerchSelection(product, null) : null;
        }
        if (string.IsNullOrWhiteSpace(optionId))
        {
            return null;
        }
        var option = product.Options.FirstOrDefault(value => value.Id == optionId);
        return option == null ? null : new MerchSelection(product, option);
    }
}
