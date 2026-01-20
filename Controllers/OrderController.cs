using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MyEcommerceAPI.Data;
using MyEcommerceAPI.DTOs;
using MyEcommerceAPI.Models;
using System.Security.Claims;

namespace MyEcommerceAPI.Controllers
{
    [ApiController]
    [Route("api/orders")]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OrdersController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> CreateOrder(OrderCreateDto dto)
        {
            var userId = int.Parse(User.FindFirstValue("id")!);

            foreach (var item in dto.Items)
            {
                var product = await _context.Products.FindAsync(item.ProductId);

                if (product == null)
                    return BadRequest($"Product {item.ProductId} not found");

                if (product.StockQuantity < item.Quantity)
                    return BadRequest($"Insufficient stock for {product.Name}");
            }

            var order = new Order
            {
                UserId = userId,
                Status = OrderStatus.Pending,
                Items = new List<OrderItem>()

            };

            decimal total = 0;

            foreach (var item in dto.Items)
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product == null)
                    return BadRequest($"Product {item.ProductId} not found");

                total += product.Price * item.Quantity;

                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    Price = product.Price
                });
            }

            order.TotalAmount = total;

            foreach (var item in order.Items)
            {
                var product = await _context.Products.FindAsync(item.ProductId);
                if (product == null)
                    return BadRequest($"Product with ID {item.ProductId} does not exist.");

                if (product.StockQuantity < item.Quantity)
                    return BadRequest($"Insufficient stock for {product.Name}. Available: {product.StockQuantity}, Requested: {item.Quantity}");
            }

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Order created successfully" });
        }

        [HttpGet("my")]
        public async Task<ActionResult> MyOrders()
        {
            var userId = int.Parse(User.FindFirstValue("id")!);

            var orders = await _context.Orders
                .Where(o => o.UserId == userId)
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .Select(o => new
                {
                    o.Id,
                    o.CreatedAt,
                    o.Status,
                    o.TotalAmount,
                    Items = o.Items.Select(i => new
                    {
                        i.Product.Name,
                        i.Quantity,
                        i.Price
                    })
                })
                .ToListAsync();

            return Ok(orders);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<ActionResult> AllOrders()
        {
            var orders = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.Items)
                .ThenInclude(i => i.Product)
                .Select(o => new
                {
                    o.Id,
                    User = o.User.Email,
                    o.Status,
                    o.CreatedAt,
                    o.TotalAmount
                })
                .ToListAsync();

            return Ok(orders);
        }

        private bool IsValidStatusTransition(OrderStatus current, OrderStatus next)
        {
            return current switch
            {
                OrderStatus.Pending => next == OrderStatus.Paid,
                OrderStatus.Paid => next == OrderStatus.Shipped,
                OrderStatus.Shipped => next == OrderStatus.Completed,
                OrderStatus.Completed => false,
                _ => false
            };
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateOrderStatus(
            int id,
            [FromBody] UpdateOrderStatusDto dto)
        {
            var order = await _context.Orders
                .Include(o => o.Items) // make sure items are loaded
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound();

            // Parse string to enum
            if (!Enum.TryParse<OrderStatus>(dto.Status.ToString(), true, out var newStatus))
                return BadRequest($"Invalid status value: {dto.Status}");

            // Optional: remove strict transition validation for now
            // order.Status = newStatus;

            // If marking as Paid, decrease stock
            if (newStatus == OrderStatus.Paid)
            {
                foreach (var item in order.Items)
                {
                    var product = await _context.Products.FindAsync(item.ProductId);
                    if (product.StockQuantity < item.Quantity)
                        return BadRequest($"Insufficient stock for {product.Name}. Cannot mark as Paid.");

                    product.StockQuantity -= item.Quantity;
                }
            }

            order.Status = newStatus;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                order.Id,
                status = order.Status.ToString()
            });
        }

    }
}
