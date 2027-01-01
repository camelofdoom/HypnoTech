using System;
using System.Collections.Generic;
using HypnoTech.Ecommerce.Models;
using Microsoft.AspNetCore.Routing;

namespace HypnoTech.Ecommerce.GoogleListings;

public sealed class MerchantOptions
{
    public bool PublishMarkup { get; set; }
    public string FeedPath { get; set; }
    public string Seller { get; set; }
    public string ShopPath { get; set; }
    public List<MerchantMarket> Markets { get; } = [];
    public string ReturnPolicyLabel { get; set; }
    public Func<bool> StoreOpen { get; set; } = () => true;
    public Func<MerchItem, bool> IsPublished { get; set; } = _ => true;
    public Func<MerchItem, bool> ExternalOnly { get; set; } = _ => false;
    public Func<MerchItem, string> GroupId { get; set; } = item => item.Id;
    public Func<LinkGenerator, MerchItem, string, string> ProductPath { get; set; }
}

// Account-managed shipping suppresses per-item shipping overrides. Checkout still needs a real rate.
public sealed record MerchantMarket(string Country, string Service = null, bool AccountShipping = false,
    DeliveryDays Days = null);

public sealed record DeliveryDays(int MinHandling, int MaxHandling, int MinTransit, int MaxTransit);
