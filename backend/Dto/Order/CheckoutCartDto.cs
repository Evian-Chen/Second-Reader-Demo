using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using backend.Enums;

namespace backend.Dto.Order
{
    public class CheckoutCartDto
    {
        public Dictionary<Guid, Methods> BookMethodsPair { get; set; } = new Dictionary<Guid, Methods>();

        /// <summary>給賣家的訂單備註（選填）</summary>
        [StringLength(500)]
        public string? Note { get; set; }
    }

    public class Methods
    {
        public PayMethod PaymentMethod { get; set; }
        public DeliveryMethod DeliveryMethod { get; set; }
    }
}