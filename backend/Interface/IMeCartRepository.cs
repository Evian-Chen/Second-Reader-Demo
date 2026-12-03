using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using backend.Dto.Cart;
using backend.Dto.Order;
using backend.Model;

namespace backend.Interface
{
    public interface IMeCartRepository
    {
        Task<CartDto> GetCartAsync(AppUser user);
        /// <param name="fromWaitlistOrPromotion">略過「有排隊者則不可手動加購物車」檢查（遞補、結帳、背景工作）</param>
        Task<CartItemListingDto?> AddItemToCartByIdAsync(AppUser user, Guid userBookId, bool fromWaitlistOrPromotion = false);
        Task<CartItemListingDto?> DeleteItemFromCartByIdAsync(AppUser user, Guid userBookId);
        Task<OrderDto> CreateOrderAsync(AppUser user, CheckoutCartDto checkoutDto);
        Task<CartDto?> DeleteAllCartAsync(AppUser user);
        /// <summary>
        /// 釋放一本書並遞補（買家移除 / 清空購物車 / 逾期 / 賣家拒絕共用）：
        /// 若它還在某個購物車就先移除並轉回 Listed；書在架上時，有人排隊就把它加入第一位等待者的購物車
        /// （新的保留期限）並通知，沒人排隊就維持 Listed。可在呼叫端的交易內使用（會加入該交易）。
        /// </summary>
        /// <returns>遞補成功時為新購物車項目，否則 null</returns>
        Task<CartItemListingDto?> ReleaseOrPromoteAsync(Guid userBookId);
    }
}