using backend.Domain.StateMachines;
using backend.Enums;
using backend.Exceptions;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Data
{
    /// <summary>
    /// 把狀態機轉換落實到資料庫的共用方法。
    /// 做法是「條件式 UPDATE」：<c>UPDATE ... SET Status = @to WHERE Id = @id AND Status = @from</c>，
    /// 受影響筆數為 0 代表別的請求已經先改了狀態 → 丟 <see cref="ConflictException"/>（409）。
    /// 這樣即使兩個請求同時進來，也只會有一個成功。
    /// </summary>
    public static class StateTransitions
    {
        /// <summary>
        /// 在交易中執行。若呼叫端已經開了交易（巢狀呼叫）就直接加入，不會再開新的
        /// （Npgsql / EF Core 不支援巢狀交易）。
        /// </summary>
        public static async Task<T> RunInTransactionAsync<T>(this ApplicationDBContext ctx, Func<Task<T>> work)
        {
            if (ctx.Database.CurrentTransaction != null) return await work();

            await using var tx = await ctx.Database.BeginTransactionAsync();
            try
            {
                var result = await work();
                await tx.CommitAsync();
                return result;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        public static Task RunInTransactionAsync(this ApplicationDBContext ctx, Func<Task> work) =>
            ctx.RunInTransactionAsync(async () =>
            {
                await work();
                return true;
            });

        /// <summary>
        /// 條件式更新 UserBook 狀態：目前狀態必須是 <paramref name="from"/>，且 from → to 是合法轉換。
        /// 成功後會重新載入已被 context 追蹤的同一筆資料（含 xmin 並發權杖），避免之後 SaveChanges 拿舊值而誤判衝突。
        /// 注意：重新載入會丟棄該 UserBook 尚未儲存的修改，呼叫前請先 SaveChanges。
        /// </summary>
        public static async Task TransitionUserBookAsync(this ApplicationDBContext ctx, Guid userBookId, UserBookStatus from, UserBookStatus to)
        {
            UserBookStateMachine.Instance.EnsureTransition(from, to);

            var now = DateTime.UtcNow;
            var affected = await ctx.UserBooks
                .Where(ub => ub.Id == userBookId && ub.UserBookStatus == from)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(ub => ub.UserBookStatus, to)
                    .SetProperty(ub => ub.UpdatedAt, now));

            if (affected == 0)
            {
                var exists = await ctx.UserBooks.AnyAsync(ub => ub.Id == userBookId);
                if (!exists) throw new NotFoundException(ErrorCodes.BookNotFound, "Book not found.");
                throw new ConflictException(ErrorCodes.BookStatusChanged, "The book status was changed by another request. Please retry.");
            }

            var tracked = ctx.ChangeTracker.Entries<UserBook>().FirstOrDefault(e => e.Entity.Id == userBookId);
            if (tracked != null) await tracked.ReloadAsync();
        }

        /// <summary>條件式更新 OrderItem 狀態（同 <see cref="TransitionUserBookAsync"/>）。</summary>
        public static async Task TransitionOrderItemAsync(this ApplicationDBContext ctx, Guid orderItemId, OrderItemStatus from, OrderItemStatus to)
        {
            OrderItemStateMachine.Instance.EnsureTransition(from, to);

            var affected = await ctx.OrderItems
                .Where(oi => oi.Id == orderItemId && oi.OrderItemStatus == from)
                .ExecuteUpdateAsync(s => s.SetProperty(oi => oi.OrderItemStatus, to));

            if (affected == 0)
                throw new ConflictException(ErrorCodes.OrderItemInvalidStatus, "The order item was changed by another request. Please retry.");

            var tracked = ctx.ChangeTracker.Entries<OrderItem>().FirstOrDefault(e => e.Entity.Id == orderItemId);
            if (tracked != null) await tracked.ReloadAsync();
        }

        /// <summary>
        /// 訂單項目狀態改變後呼叫：由所有項目的狀態重新推導訂單狀態（見 <see cref="OrderStateMachine.Derive"/>），
        /// 有變化才更新。
        /// </summary>
        public static async Task RefreshOrderStatusAsync(this ApplicationDBContext ctx, Guid orderId)
        {
            var itemStatuses = await ctx.OrderItems
                .Where(oi => oi.OrderId == orderId)
                .Select(oi => oi.OrderItemStatus)
                .ToListAsync();
            var current = await ctx.Orders
                .Where(o => o.Id == orderId)
                .Select(o => o.OrderStatus)
                .FirstAsync();

            var derived = OrderStateMachine.Derive(itemStatuses);
            if (derived == current) return;

            OrderStateMachine.Instance.EnsureTransition(current, derived);

            var now = DateTime.UtcNow;
            await ctx.Orders
                .Where(o => o.Id == orderId && o.OrderStatus == current)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.OrderStatus, derived)
                    .SetProperty(o => o.UpdatedAt, now));

            var tracked = ctx.ChangeTracker.Entries<Order>().FirstOrDefault(e => e.Entity.Id == orderId);
            if (tracked != null) await tracked.ReloadAsync();
        }
    }
}
