namespace ZoesPetShop.Models
{
    public enum OrderStatus
    {
        New = 0,
        Unpaid = 1,
        Paid = 2,
        Shipped = 3,
        Delivered = 4,
        Cancelled = 5
    }
}