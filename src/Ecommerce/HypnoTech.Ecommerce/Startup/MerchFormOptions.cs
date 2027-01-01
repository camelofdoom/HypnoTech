using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using HypnoTech.Cms;
using HypnoTech.Cms.FormMemberImplementations;
using HypnoTech.Ecommerce.Models;

namespace HypnoTech.Ecommerce.Startup;

/// <summary>Choose optional controls independently for products and their options.</summary>
public sealed class MerchFormOptions
{
    private readonly List<Action<FormClassMapping<MerchItem>>> _products = [];
    private readonly List<Action<ListInputMapping<MerchOption>>> _variants = [];

    public MerchFormOptions WithSku(string label = "SKU") => Product(p => p.Sku, label);
    public MerchFormOptions WithBarcode(string label = "Barcode") => Product(p => p.Gtin, label);
    public MerchFormOptions WithMpn(string label = "Manufacturer part number") => Product(p => p.Mpn, label);
    public MerchFormOptions WithBrand(string label = "Brand") => Product(p => p.Brand, label);
    public MerchFormOptions WithCondition(string label = "Condition") => Product(p => p.Condition, label);
    public MerchFormOptions WithSize(string label = "Size") => Product(p => p.Size, label);
    public MerchFormOptions WithColour(string label = "Colour") => Product(p => p.Colour, label);

    public MerchFormOptions WithVariantSku(string label = "SKU") => Variant(p => p.Sku, label);
    public MerchFormOptions WithVariantBarcode(string label = "Barcode") => Variant(p => p.Gtin, label);
    public MerchFormOptions WithVariantMpn(string label = "Manufacturer part number") => Variant(p => p.Mpn, label);
    public MerchFormOptions WithVariantBrand(string label = "Brand") => Variant(p => p.Brand, label);
    public MerchFormOptions WithVariantCondition(string label = "Condition") => Variant(p => p.Condition, label);
    public MerchFormOptions WithVariantSize(string label = "Size") => Variant(p => p.Size, label);
    public MerchFormOptions WithVariantColour(string label = "Colour") => Variant(p => p.Colour, label);
    public MerchFormOptions WithVariantImage(string label = "Image path") => Variant(p => p.ImagePath, label);

    public MerchFormOptions WithAvailability(string label = "Availability")
    {
        _products.Add(map => map.MapStaticSelectListInputMember(p => p.Availability)
            .SetListOptions([new("Use site default", ""), new("In stock", "InStock"), new("Sold out", "SoldOut")])
            .WithDisplayText(label));
        return this;
    }

    public MerchFormOptions WithSoldOut(string label = "Sold out")
    {
        _products.Add(map => map.MapStaticSelectListInputMember(p => p.Availability)
            .AsCheckbox("SoldOut", "InStock").WithDisplayText(label));
        return this;
    }

    public MerchFormOptions WithVariantAvailability(string label = "Sold out")
    {
        _variants.Add(map => map.MapStaticSelectListMemberMapping(p => p.Availability)
            .AsCheckbox("SoldOut", "").WithDisplayText(label));
        return this;
    }

    public MerchFormOptions WithMerchantListing(string label = "Merchant listing")
    {
        _products.Add(map => map.MapStaticSelectListInputMember(p => p.MerchantListing)
            .SetListOptions([new("Use site default", ""), new("Include", "Include"), new("Exclude", "Exclude")])
            .WithDisplayText(label));
        return this;
    }

    public MerchFormOptions WithVariantMerchantListing(string label = "Merchant listing")
    {
        _variants.Add(map => map.MapStaticSelectListMemberMapping(p => p.MerchantListing)
            .SetListOptions([new("Inherit", ""), new("Exclude", "Exclude")]).WithDisplayText(label));
        return this;
    }

    public MerchFormOptions WithVariantPrice(string label = "Price override (GBP)")
    {
        _variants.Add(map => map.MapTextInputMember(p => p.Price).WithDisplayText(label)
            .WithCustomStringValidator(value => string.IsNullOrWhiteSpace(value) ||
                MerchSelection.ParseOverride(value).HasValue ? null :
                "Enter a positive option price such as 12.50 or leave it blank to use the product price."));
        return this;
    }

    private MerchFormOptions Product(Expression<Func<MerchItem, string>> field, string label)
    {
        _products.Add(map => map.MapTextInputMember(field).WithDisplayText(label));
        return this;
    }

    private MerchFormOptions Variant(Expression<Func<MerchOption, string>> field, string label)
    {
        _variants.Add(map => map.MapTextInputMember(field).WithDisplayText(label));
        return this;
    }

    internal void MapProduct(FormClassMapping<MerchItem> map) => _products.ForEach(add => add(map));
    internal void MapVariants(ListInputMapping<MerchOption> map) => _variants.ForEach(add => add(map));

    internal static void PreserveHiddenValues(FormClassMapping<MerchItem> map)
    {
        string[] shared = [nameof(MerchItem.Sku), nameof(MerchItem.Gtin), nameof(MerchItem.Mpn),
            nameof(MerchItem.Brand), nameof(MerchItem.Condition), nameof(MerchItem.Size), nameof(MerchItem.Colour),
            nameof(MerchItem.Availability), nameof(MerchItem.MerchantListing)];
        var variants = map.MemberMappings.OfType<ListInputMapping<MerchOption>>().Single();
        var productFields = shared.Except(map.MemberMappings.Select(m => m.MemberName))
            .Select(name => typeof(MerchItem).GetProperty(name)).ToArray();
        var optionFields = shared.Append(nameof(MerchOption.ImagePath)).Append(nameof(MerchOption.Price))
            .Except(variants.MemberMappings.Select(m => m.MemberName))
            .Select(name => typeof(MerchOption).GetProperty(name)).ToArray();

        if (productFields.Length == 0 && optionFields.Length == 0)
        {
            return;
        }

        // A CMS save replaces the whole record. Never accept hidden metadata from the browser.
        map.PreserveStoredValues((posted, stored) =>
        {
            foreach (var field in productFields)
            {
                field.SetValue(posted, stored == null ? null : field.GetValue(stored));
            }
            foreach (var option in posted.Options ?? [])
            {
                var original = string.IsNullOrEmpty(option.Id) ? null :
                    stored?.Options?.FirstOrDefault(o => o.Id == option.Id);
                foreach (var field in optionFields)
                {
                    field.SetValue(option, original == null ? null : field.GetValue(original));
                }
            }
        });
    }
}
