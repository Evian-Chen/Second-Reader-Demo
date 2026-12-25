namespace backend.Exceptions
{
    /// <summary>
    /// 穩定的錯誤碼，前端依此翻譯成使用者看得懂的多語系訊息。
    /// 新增錯誤情境時請在此加入常數，不要在 Repository 內直接寫字串。
    /// </summary>
    public static class ErrorCodes
    {
        // 通用
        public const string ValidationError = "VALIDATION_ERROR";
        public const string Unauthorized = "UNAUTHORIZED";
        public const string Forbidden = "FORBIDDEN";
        public const string InternalError = "INTERNAL_ERROR";
        public const string Conflict = "CONFLICT";
        public const string ExternalServiceError = "EXTERNAL_SERVICE_ERROR";
        public const string NotFound = "NOT_FOUND";

        // 使用者
        public const string UserNotFound = "USER_NOT_FOUND";
        public const string AccountIdTaken = "ACCOUNT_ID_TAKEN";
        public const string FollowNotFound = "FOLLOW_NOT_FOUND";
        public const string CannotFollowSelf = "CANNOT_FOLLOW_SELF";
        public const string ProfileRequired = "PROFILE_REQUIRED";
        public const string AccountIdLocked = "ACCOUNT_ID_LOCKED";
        public const string AccountIdReserved = "ACCOUNT_ID_RESERVED";
        public const string AccountProvisionFailed = "ACCOUNT_PROVISION_FAILED";

        // 書籍
        public const string BookNotFound = "BOOK_NOT_FOUND";
        public const string BookNotEditable = "BOOK_NOT_EDITABLE";
        public const string BookStatusTransitionNotAllowed = "BOOK_STATUS_TRANSITION_NOT_ALLOWED";
        public const string BookNotDeletable = "BOOK_NOT_DELETABLE";
        public const string BookNotOwner = "BOOK_NOT_OWNER";
        public const string BookIsbnNotExtracted = "BOOK_ISBN_NOT_EXTRACTED";
        public const string BookInfoNotFound = "BOOK_INFO_NOT_FOUND";
        public const string NoBookToUpload = "NO_BOOK_TO_UPLOAD";
        public const string ImageRequired = "IMAGE_REQUIRED";
        public const string ImageTooLarge = "IMAGE_TOO_LARGE";
        public const string ImageInvalid = "IMAGE_INVALID";
        public const string ImageNotFound = "IMAGE_NOT_FOUND";
        public const string BookPhotoLimit = "BOOK_PHOTO_LIMIT";
        public const string BookIsbnInvalid = "BOOK_ISBN_INVALID";
        public const string SearchKeywordTooShort = "SEARCH_KEYWORD_TOO_SHORT";

        // 購物車 / 訂單
        public const string CartEmpty = "CART_EMPTY";
        public const string CartItemNotFound = "CART_ITEM_NOT_FOUND";
        public const string CartCannotAddOwnBook = "CART_CANNOT_ADD_OWN_BOOK";
        public const string CartBookNotListed = "CART_BOOK_NOT_LISTED";
        public const string CartBookReservedByOthers = "CART_BOOK_RESERVED_BY_OTHERS";
        public const string CartWaitlistInProgress = "CART_WAITLIST_IN_PROGRESS";
        public const string CartItemExpired = "CART_ITEM_EXPIRED";
        public const string CheckoutMethodMissing = "CHECKOUT_METHOD_MISSING";
        public const string CheckoutPayMethodNotAllowed = "CHECKOUT_PAY_METHOD_NOT_ALLOWED";
        public const string CheckoutDeliveryMethodNotAllowed = "CHECKOUT_DELIVERY_METHOD_NOT_ALLOWED";
        public const string OrderNotFound = "ORDER_NOT_FOUND";
        public const string OrderItemNotFound = "ORDER_ITEM_NOT_FOUND";
        public const string OrderItemInvalidStatus = "ORDER_ITEM_INVALID_STATUS";
        public const string OrderInvalidStatus = "ORDER_INVALID_STATUS";
        public const string BookStatusChanged = "BOOK_STATUS_CHANGED";

        // 排隊
        public const string WaitlistNotFound = "WAITLIST_NOT_FOUND";
        public const string WaitlistOwnBook = "WAITLIST_OWN_BOOK";
        public const string WaitlistBookNotListed = "WAITLIST_BOOK_NOT_LISTED";  // 書不在可排隊的狀態（草稿 / 下架 / 交易中 / 已完成）
        public const string WaitlistBookAvailable = "WAITLIST_BOOK_AVAILABLE";  // 書上架中沒人預約，應直接加入購物車
        public const string WaitlistAlreadyWaiting = "WAITLIST_ALREADY_WAITING";
        public const string WaitlistRejected = "WAITLIST_REJECTED";
        public const string WaitlistInvalidStatus = "WAITLIST_INVALID_STATUS";

        // 貼文 / 留言
        public const string PostNotFound = "POST_NOT_FOUND";
        public const string PostNotOwner = "POST_NOT_OWNER";
        public const string CommentNotFound = "COMMENT_NOT_FOUND";
        public const string CommentNotOwner = "COMMENT_NOT_OWNER";
        public const string SavedNotFound = "SAVED_NOT_FOUND";

        // 通知
        public const string NotificationNotFound = "NOTIFICATION_NOT_FOUND";
    }
}
