using System.ComponentModel.DataAnnotations;

namespace ZoesPetShop.Models
{
    public class Order
    {
        public int Id { get; set; }

        [Required, StringLength(40)]
        public string OrderNumber { get; set; } = "";

        [Required]
        public string UserId { get; set; } = "";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public OrderStatus Status { get; set; } = OrderStatus.New;

        [Required, StringLength(100)]
        public string ShippingFullName { get; set; } = "";

        [Required, StringLength(20)]
        public string ShippingPhone { get; set; } = "";

        [Required, StringLength(200)]
        public string ShippingStreet { get; set; } = "";

        [Required, StringLength(100)]
        public string ShippingCity { get; set; } = "";

        [Required, StringLength(20)]
        public string ShippingPostalCode { get; set; } = "";

        [Required, StringLength(50)]
        public string DeliveryMethod { get; set; } = "";

        public decimal DeliveryCost { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Total { get; set; }

        public string? StripeSessionId { get; set; }
        public string? StripePaymentIntentId { get; set; }
        public bool StockDeducted { get; set; }

        public ICollection<OrderItem> Items { get; set; } = new List<OrderItem>();
    }
}