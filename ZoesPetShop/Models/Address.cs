using System.ComponentModel.DataAnnotations;

namespace ZoesPetShop.Models
{
    public class Address
    {
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = "";

        [Required, StringLength(100)]
        [Display(Name = "Full Name")]
        public string FullName { get; set; } = "";

        [Required, Phone, StringLength(20)]
        public string Phone { get; set; } = "";

        [Required, StringLength(200)]
        [Display(Name = "Street & Number")]
        public string Street { get; set; } = "";

        [Required, StringLength(100)]
        public string City { get; set; } = "";

        [Required, StringLength(20)]
        [Display(Name = "Postal Code")]
        public string PostalCode { get; set; } = "";

        [Display(Name = "Default Address")]
        public bool IsDefault { get; set; }
    }
}