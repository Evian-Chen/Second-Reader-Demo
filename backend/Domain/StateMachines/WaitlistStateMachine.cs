using backend.Enums;
using backend.Exceptions;

namespace backend.Domain.StateMachines
{
    /// <summary>
    /// 排隊（Waitlist）狀態轉換。
    /// <code>
    /// Waiting → Accepted（遞補成功，已加入購物車）/ Canceled（自己取消、書下架）
    /// Accepted → Canceled（離開購物車）/ Waiting（重新排隊，排到隊尾）
    /// Canceled → Waiting（重新排隊）
    /// </code>
    /// Rejected 是終態（被賣家拒絕後不可再排隊）。
    /// </summary>
    public sealed class WaitlistStateMachine : StateMachineBase<WaitlistStatus>
    {
        public static readonly WaitlistStateMachine Instance = new();

        private WaitlistStateMachine() : base(
            new Dictionary<WaitlistStatus, WaitlistStatus[]>
            {
                [WaitlistStatus.Waiting] = [WaitlistStatus.Accepted, WaitlistStatus.Canceled],
                [WaitlistStatus.Accepted] = [WaitlistStatus.Canceled, WaitlistStatus.Waiting],
                [WaitlistStatus.Canceled] = [WaitlistStatus.Waiting],
                [WaitlistStatus.Rejected] = [],
            },
            ErrorCodes.WaitlistInvalidStatus,
            "Waitlist entry")
        {
        }
    }
}
