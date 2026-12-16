namespace ZoesPetShop.Models
{
    public class CheckoutViewModel
    {
        // 1 = Adresa, 2 = Metoda de livrare, 3 = Sumar & Plata
        public int Step { get; set; } = 1;

        public List<Address> Addresses { get; set; } = new();
        public int? SelectedAddressId { get; set; }
        public Address? SelectedAddress { get; set; }

        public IReadOnlyList<DeliveryOption> DeliveryMethods { get; set; } = DeliveryOptions.All;
        public string SelectedDeliveryCode { get; set; } = "standard";
        public DeliveryOption? SelectedDelivery { get; set; }

        public CartViewModel Cart { get; set; } = new();

        public decimal Subtotal => Cart.Total;
        public decimal DeliveryCost => SelectedDelivery?.Cost ?? 0m;
        public decimal Total => Subtotal + DeliveryCost;
    }
}