using System.ComponentModel.DataAnnotations;

namespace MyEcommerceAPI.DTOs
{
    public class OrderCreateDto
    {
        [Required]
        public List<OrderItemCreateDto> Items { get; set; } = new();
    }

    public class OrderItemCreateDto
    {
        [Required]
        public int ProductId { get; set; }
        [Required]
        public int Quantity { get; set; }
        [Required]
        public decimal Price { get; set; }
    }
}