using backend.Exceptions;

namespace backend.Domain.StateMachines
{
    /// <summary>
    /// 狀態機共用實作：以「合法轉換表」判斷。純函式，沒有任何 I/O，方便 unit test。
    /// 同狀態轉換（from == to）視為 no-op，一律合法。
    /// </summary>
    public abstract class StateMachineBase<TStatus> where TStatus : struct, Enum
    {
        private readonly Dictionary<TStatus, TStatus[]> _allowed;
        private readonly string _errorCode;
        private readonly string _entityName;

        protected StateMachineBase(Dictionary<TStatus, TStatus[]> allowed, string errorCode, string entityName)
        {
            _allowed = allowed;
            _errorCode = errorCode;
            _entityName = entityName;
        }

        public bool CanTransition(TStatus from, TStatus to)
        {
            if (EqualityComparer<TStatus>.Default.Equals(from, to)) return true;
            return _allowed.TryGetValue(from, out var targets) && targets.Contains(to);
        }

        /// <summary>非法轉換時丟 <see cref="ConflictException"/>（409）。</summary>
        public void EnsureTransition(TStatus from, TStatus to)
        {
            if (!CanTransition(from, to))
                throw new ConflictException(_errorCode, $"{_entityName} can not change from {from} to {to}.");
        }

        public IReadOnlyCollection<TStatus> NextStatuses(TStatus from) =>
            _allowed.TryGetValue(from, out var targets) ? targets : [];
    }
}
