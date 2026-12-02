using System;
using backend.Exceptions;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Error;
using backend.Dto.Order;
using backend.Interface;
using backend.Model;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace backend.Controller
{
    [Route("/api/me/order")]
    [ProducesErrorResponseType(typeof(ApiErrorResponse))]
    [ApiController]
    public class MeOrderController : ControllerBase
    {
        private readonly IMeOrderRepository _orderRepo;
        public MeOrderController(IMeOrderRepository orderRepo)
        {
            _orderRepo = orderRepo;
        }
        private AppUser user => HttpContext.Items["AppUser"] as AppUser ?? throw new UnauthorizedException();

        /// <summary>
        /// 取得所有歷史訂單
        /// </summary>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpGet]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<List<OrderDto>?>> GetAll()
        {
            var orderDtos = await _orderRepo.GetAllOrderAsync(user) ?? [];
            return Ok(orderDtos);
        }

        /// <summary>
        /// 取得特定一筆訂單
        /// </summary>
        /// <param name="id"></param>
        /// <returns></returns>
        /// <exception cref="UnauthorizedAccessException"></exception>
        [HttpGet("{id:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<OrderDto>> GetOrderById([FromRoute] Guid id)
        {
            var orderDto = await _orderRepo.GetOrderByIdAsync(user, id)
                ?? throw new NotFoundException(ErrorCodes.OrderNotFound, "Order not found.");
            return Ok(orderDto);
        }

        [HttpPost("{orderItemId:guid}/complete")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<OrderItemDto>> CompleteOrderItemById([FromRoute] Guid orderItemId)
        {
            // 已經拿到麥加出貨的書了
            var item = await _orderRepo.CompleteOrderItemByIdAsync(user, orderItemId)
                ?? throw new NotFoundException(ErrorCodes.OrderItemNotFound, "Order item not found.");
            return Ok(item);
        }

        [HttpGet("item/{orderItemId:guid}")]
        [Authorize]
        [ProducesResponseType(StatusCodes.Status404NotFound)]
        [ProducesResponseType(StatusCodes.Status200OK)]
        public async Task<ActionResult<OrderItemDto>> GetOrderItemById([FromRoute] Guid orderItemId)
        {
            var item = await _orderRepo.GetOrderItemByIdAsync(user, orderItemId)
                ?? throw new NotFoundException(ErrorCodes.OrderItemNotFound, "Order item not found.");
            return Ok(item);
        }
    }
}