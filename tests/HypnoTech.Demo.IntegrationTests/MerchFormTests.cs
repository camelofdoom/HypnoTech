using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using HypnoTech.Cms.Forms.Controls;
using HypnoTech.Ecommerce.Frontend.Models;
using HypnoTech.Ecommerce.Frontend.Startup;
using Microsoft.Extensions.Options;
using HypnoTech.Cms;
using HypnoTech.Cms.FormMemberImplementations;
using HypnoTech.Ecommerce.Models;
using HypnoTech.Ecommerce.Startup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class MerchFormTests : IDisposable
{
    private readonly List<ModelFolder> _folders = FileUploadFolderCache.Mappings;
    private readonly FormClassMapping _previousProduct = FormClassMapping.GetMapping<MerchItem>();
    private readonly FormClassMapping _previousCategory = FormClassMapping.GetMapping<MerchCategoryType>();
    private readonly IConfiguration _configuration = new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string> { ["ecommerce:enabled"] = "true" }).Build();

    public MerchFormTests()
    {
        FileUploadFolderCache.Mappings = [];
        FormClassMapping.Maps.Remove(typeof(MerchItem));
        FormClassMapping.Maps.Remove(typeof(MerchCategoryType));
    }

    public void Dispose()
    {
        FileUploadFolderCache.Mappings = _folders;
        FormClassMapping.Maps.Remove(typeof(MerchItem));
        FormClassMapping.Maps.Remove(typeof(MerchCategoryType));
        if (_previousProduct != null)
        {
            FormClassMapping.RegisterClassMapping(_previousProduct);
        }

        if (_previousCategory != null)
        {
            FormClassMapping.RegisterClassMapping(_previousCategory);
        }
    }

    [Fact]
    public void Registration_keeps_the_existing_merch_fields_and_option_keys()
    {
        new ServiceCollection().AddEcommerceAdmin(_configuration);

        var product = FormClassMapping.GetMapping<MerchItem>();
        Assert.Equal("Merch", product.ControllerName);
        string[] original = ["Id", "Name", "Description", "Price", "ImagePath", "Category", "SubCategory",
            "PostageProfile", "DownloadCodeId", "Options", "Slug"];
        Assert.Equal(original, product.MemberMappings.Select(m => m.MemberName));
        var options = Assert.Single(product.MemberMappings.OfType<ListInputMapping<MerchOption>>());
        Assert.Equal(["Id", "Name"], options.MemberMappings.Select(m => m.MemberName));
        Assert.True(options.MemberMappings.First().IsId);
        Assert.True(options.MemberMappings.ElementAt(1).IsRequired);
        var control = Assert.IsType<ListInputFormControl<MerchOption>>(options.GetControl(new MerchItem
        {
            Options = [new() { Id = "v1", Name = "Large", Sku = "private", Price = "10" }]
        }));
        Assert.Equal("""[{"id":"v1","name":"Large"}]""", JsonSerializer.Serialize(control.EditorItems));
        Assert.Equal("""{"id":null,"name":null}""", JsonSerializer.Serialize(control.EditorTemplateItem));
    }

    [Fact]
    public void Admin_fields_are_independent_and_labels_are_configurable()
    {
        new ServiceCollection().AddEcommerceAdmin(_configuration, fields => fields
            .WithBarcode("EAN").WithSoldOut().WithVariantColour().WithVariantPrice());

        var product = FormClassMapping.GetMapping<MerchItem>();
        Assert.Equal("EAN", product.MemberMappings.Single(m => m.MemberName == "Gtin").DisplayText);
        Assert.DoesNotContain(product.MemberMappings, m => m.MemberName is "Colour" or "Brand" or "Sku");
        var availability = Assert.Single(product.MemberMappings.OfType<StaticSelectListInputMapping>());
        Assert.True(availability.IsCheckbox);
        Assert.Equal(["InStock", "SoldOut"], availability.Values.Select(item => item.Value));
        var options = Assert.Single(product.MemberMappings.OfType<ListInputMapping<MerchOption>>());
        Assert.Equal(["Id", "Name", "Colour", "Price"], options.MemberMappings.Select(m => m.MemberName));
    }

    [Fact]
    public void Storefront_defaults_are_explicit_and_never_change_the_source_catalogue()
    {
        var services = new ServiceCollection();
        services.AddEcommerce(_configuration, settings => settings
            .WithDefaultBrand("Demo").WithDefaultCondition(ProductCondition.New)
            .WithDefaultAvailability(ProductAvailability.InStock).WithDefaultMerchantListing(true));
        using var provider = services.BuildServiceProvider();
        var settings = provider.GetRequiredService<IOptions<CatalogueOptions>>().Value;
        var product = new MerchItem { Id = "test", Price = "10.00" };

        var legacy = MerchSelection.Resolve(new CatalogueOptions().ApplyDefaults(product), null);
        Assert.Null(legacy.Available);
        Assert.True(legacy.CanBuy);
        Assert.False(legacy.Listed);
        var effective = MerchSelection.Resolve(settings.ApplyDefaults(product), null);
        Assert.True(effective.Available);
        Assert.True(effective.Listed);
        Assert.Equal("Demo", effective.Brand);
        Assert.Equal("New", effective.Condition);
        Assert.Null(product.Brand);
        Assert.Null(product.Condition);
        Assert.Null(product.Availability);
        Assert.Null(product.MerchantListing);

        product.Brand = "Artist";
        product.Condition = "Used";
        product.Availability = "SoldOut";
        product.MerchantListing = "Exclude";
        product.Options = [new() { Id = "v1", Brand = "Guest" }];
        var variant = MerchSelection.Resolve(settings.ApplyDefaults(product), "v1");
        Assert.Equal("Guest", variant.Brand);
        Assert.Equal("Used", variant.Condition);
        Assert.False(variant.CanBuy);
        Assert.False(variant.Listed);
    }
}
