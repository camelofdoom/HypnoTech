using System.Collections.Generic;

namespace HypnoTech.Ecommerce.Models
{
    public class MerchItem
    {
        public virtual string Id { get; set; }

        public string ImagePath { get; set; }

        public string Name { get; set; }

        public string Sku { get; set; }

        public string Gtin { get; set; }

        public string Mpn { get; set; }

        public string Brand { get; set; }

        public string Condition { get; set; }

        public string Size { get; set; }

        public string Colour { get; set; }

        public string Availability { get; set; }

        public string MerchantListing { get; set; }

        public string Description { get; set; }

        public string Category { get; set; }

        public string SubCategory { get; set; }

        public string Price { get; set; }

        public string FormatId { get; set; }

        public string PostageProfile { get; set; }

        public List<MerchOption> Options { get; set; }

        public string DownloadCodeId { get; set; }

        public string Slug { get; set; }

        public string FullUrl { get; set; }

        // Keep site policy out of stored records and shared repository instances.
        public MerchItem WithDefaults(string brand, string condition, string availability, string merchantListing)
        {
            var copy = (MerchItem)MemberwiseClone();
            if (string.IsNullOrWhiteSpace(Brand))
            {
                copy.Brand = brand;
            }

            if (string.IsNullOrWhiteSpace(Condition))
            {
                copy.Condition = condition;
            }

            if (string.IsNullOrEmpty(Availability))
            {
                copy.Availability = availability;
            }

            if (string.IsNullOrEmpty(MerchantListing))
            {
                copy.MerchantListing = merchantListing;
            }

            return copy;
        }

        public void SetFullUrl(string siteUrl)
        {
            FullUrl = $"{siteUrl}/Merch/{Slug}".ToLowerInvariant();
        }
    }
}
