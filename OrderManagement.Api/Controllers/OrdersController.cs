using Microsoft.AspNetCore.Mvc;
using OrderManagement.Api.Exceptions;
using OrderManagement.Api.Interfaces;
using OrderManagement.Api.Models.DTOs;

namespace OrderManagement.Api.Controllers
{
    [Route("api/orders")]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderRepository _orderRepository;

        public OrdersController(IOrderRepository orderRepository)
        {
            _orderRepository = orderRepository;
        }

        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] CreateOrderRequest request,
            [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
        {
            if (!ModelState.IsValid)
                throw new BadRequestException("Validasi gagal.");

            var result = await _orderRepository.CreateOrderAsync(request, idempotencyKey);
            return Ok(result);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] OrderQueryParameters query)
        {
            if (!ModelState.IsValid)
                throw new BadRequestException("Validasi gagal.");

            var result = await _orderRepository.GetOrdersAsync(query);
            return Ok(result);
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(Guid id)
        {
            if (!ModelState.IsValid)
                throw new BadRequestException("Validasi gagal.");

            var result = await _orderRepository.GetOrderByIdAsync(id);
            return Ok(result);
        }

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateOrderStatusRequest request)
        {
            if (!ModelState.IsValid)
                throw new BadRequestException("Validasi gagal.");

            var result = await _orderRepository.UpdateOrderStatusAsync(id, request);
            return Ok(result);
        }
    }
}
