namespace backend.Enums
{
    public enum OrderStatus
    {
        // 純媒合平台，不處理金流；付款與交付由買賣雙方線下完成。
        PendingSellerConfirm = 1,   // 買家 checkout 後，仍有訂單項目尚未完成
        Completed,                  // 所有訂單項目都已完成
        Canceled                    // 所有訂單項目都被拒絕 / 取消
    }

}