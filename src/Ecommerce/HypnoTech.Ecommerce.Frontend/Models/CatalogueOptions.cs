using System;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Frontend.Models;

public enum ProductCondition { New, Used, Refurbished }
public enum ProductAvailability { InStock, SoldOut }

public sealed class CatalogueOptions
{
    private string _brand;
    private string _condition;
    private string _availability;
    private string _listing;

    // Return null to use the stable product / option ID for new entries.
    public Func<MerchSelection, string> HistoricalMerchantId { get; set; }

    public CatalogueOptions WithDefaultBrand(string brand)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(brand);
        _brand = brand.Trim();
        return this;
    }

    public CatalogueOptions WithDefaultCondition(ProductCondition condition)
    {
        if (!Enum.IsDefined(condition))
        {
            throw new ArgumentOutOfRangeException(nameof(condition));
        }

        _condition = condition.ToString();
        return this;
    }

    public CatalogueOptions WithDefaultAvailability(ProductAvailability availability)
    {
        if (!Enum.IsDefined(availability))
        {
            throw new ArgumentOutOfRangeException(nameof(availability));
        }

        _availability = availability.ToString();
        return this;
    }

    public CatalogueOptions WithDefaultMerchantListing(bool include)
    {
        _listing = include ? "Include" : "Exclude";
        return this;
    }

    public MerchItem ApplyDefaults(MerchItem product) =>
        _brand == null && _condition == null && _availability == null && _listing == null
            ? product : product?.WithDefaults(_brand, _condition, _availability, _listing);
}
