namespace HypnoTech.Ecommerce.Models
{
    public class MerchOption
    {
        public virtual string Id { get; set; }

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

        public string ImagePath { get; set; }

        public string Price { get; set; }
    }
}
