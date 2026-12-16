using System.ComponentModel.DataAnnotations;

namespace ZoesPetShop.Models
{
    public class CartItem
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = "";

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [Range(1, 1000)]
        public int Quantity { get; set; }
    }
}