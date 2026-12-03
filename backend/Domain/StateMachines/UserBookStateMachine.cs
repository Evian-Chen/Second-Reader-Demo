using backend.Enums;
using backend.Exceptions;

namespace backend.Domain.StateMachines
{
    /// <summary>
    /// 上架書籍（UserBook）的狀態轉換。
    /// <code>
    /// Drafted ⇄ Listed ⇄ Delisted（賣家自行切換）；Drafted → Delisted
    /// Listed → Reserved（加入購物車）→ WaitForConfirmation（結帳）→ InProgress（賣家接受）→ Completed（買家確認收貨）
    /// Reserved → Listed（移出購物車 / 逾期）；WaitForConfirmation → Listed（賣家拒絕）
    /// </code>
    /// </summary>
    public sealed class UserBookStateMachine : StateMachineBase<UserBookStatus>
    {
        public static readonly UserBookStateMachine Instance = new();

        /// <summary>賣家可自行編輯 / 切換的狀態；其餘狀態屬於交易流程，只能由購物車與訂單動作改變。</summary>
        public static readonly UserBookStatus[] SellerControlledStatuses =
            [UserBookStatus.Drafted, UserBookStatus.Listed, UserBookStatus.Delisted];

        private UserBookStateMachine() : base(
            new Dictionary<UserBookStatus, UserBookStatus[]>
            {
                [UserBookStatus.Drafted] = [UserBookStatus.Listed, UserBookStatus.Delisted],
                [UserBookStatus.Listed] = [UserBookStatus.Drafted, UserBookStatus.Delisted, UserBookStatus.Reserved],
                [UserBookStatus.Delisted] = [UserBookStatus.Drafted, UserBookStatus.Listed],
                [UserBookStatus.Reserved] = [UserBookStatus.Listed, UserBookStatus.WaitForConfirmation],
                [UserBookStatus.WaitForConfirmation] = [UserBookStatus.Listed, UserBookStatus.InProgress],
                [UserBookStatus.InProgress] = [UserBookStatus.Completed],
                [UserBookStatus.Completed] = [],
            },
            ErrorCodes.BookStatusTransitionNotAllowed,
            "Book listing")
        {
        }

        public static bool IsSellerControlled(UserBookStatus status) => SellerControlledStatuses.Contains(status);
    }
}
