using backend.Data;
using backend.Dto.Order;
using backend.Model;
using Microsoft.EntityFrameworkCore;

namespace backend.Repository
{
    /// <summary>把交易對方的聯絡方式填進訂單項目；只有成立過買賣（ContactGrant）的對象才會填。</summary>
    public static class OrderContacts
    {
        public static async Task FillContactsAsync(this ApplicationDBContext context, Guid viewerId,
            IReadOnlyCollection<(OrderItemDto Item, Guid CounterpartId)> rows)
        {
            if (rows.Count == 0) return;
            var ids = rows.Select(r => r.CounterpartId).Distinct().ToList();

            var contacts = await context.AppUsers.AsNoTracking()
                .Where(u => ids.Contains(u.Id) && context.ContactGrants.Any(g =>
                    (g.UserAId == viewerId && g.UserBId == u.Id) || (g.UserBId == viewerId && g.UserAId == u.Id)))
                .Select(u => new { u.Id, u.AccountId, u.InstagramAccount, u.ThreadsAccount })
                .ToDictionaryAsync(u => u.Id);

            foreach (var (item, counterpartId) in rows)
            {
                if (!contacts.TryGetValue(counterpartId, out var c)) continue;
                item.Contact = new OrderContactDto
                {
                    AccountId = c.AccountId,
                    InstagramAccount = c.InstagramAccount ?? string.Empty,
                    ThreadsAccount = c.ThreadsAccount ?? string.Empty,
                };
            }
        }
    }
}
