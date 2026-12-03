namespace backend.Interface
{
    public interface ICartExpiryService
    {
        /// <summary>
        /// 處理目前已逾期的購物車項目：每一筆各自一個交易，釋放並遞補下一位排隊者，失敗只記 log 並跳過。
        /// </summary>
        /// <returns>成功處理的筆數</returns>
        Task<int> ProcessExpiredAsync(CancellationToken cancellationToken = default);
    }
}
