namespace ZoesPetShop.Models
{
    public class DeliveryOption
    {
        public string Code { get; init; } = "";
        public string Name { get; init; } = "";
        public string Description { get; init; } = "";
        public decimal Cost { get; init; }
    }

    public static class DeliveryOptions
    {
        public static readonly IReadOnlyList<DeliveryOption> All = new List<DeliveryOption>
        {
            new()
            {
                Code = "standard",
                Name = "Standard Courier",
                Description = "Delivery in 2-4 business days",
                Cost = 19.99m
            },
            new()
            {
                Code = "express",
                Name = "Express Courier",
                Description = "Next business day delivery",
                Cost = 34.99m
            },
            new()
            {
                Code = "locker",
                Name = "EasyBox Locker Pickup",
                Description = "Pick up 24/7 from nearest locker",
                Cost = 12.99m
            }
        };

        public static DeliveryOption? GetByCode(string? code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return null;
            }

            return All.FirstOrDefault(o =>
                o.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}