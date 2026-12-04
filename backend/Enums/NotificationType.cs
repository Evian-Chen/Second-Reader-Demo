namespace backend.Enums
{
    public enum NotificationType
    {
        OrderCreated = 0,  // checkout 成功
        OrderRequest,  // 對賣家送出請求，以書本為單位
        OrderRejected,  // 賣家取消該出貨請求，以書本為單位
        OrderAccepted,  // 賣家接受買家請求，以書本為單位
        OrderCompletedBySeller,
        OrderCompletedByBuyer,
        WaitlistAccepted,  // 排隊遞補成功，以書本為單位
        WaitlistCanceled,  // 正在排隊的書已經被下架（被賣出/賣家下架），以書本為單位
        CartItemExpired,
        InformPostCreaterNewComment,
        InformRootCommentCreaterNewComment,
        WelcomeMsg,
        PostLiked,  // 有人對貼文按讚（新增的值一律加在最後面，不影響既有資料）
        UserFollowed  // 有人追蹤你
    }
}