using System.Threading.Channels;
using backend.Enums;

namespace backend.Service.Email
{
    /// <summary>等待寄信的通知。只放在記憶體：寄信前主機剛好重啟會漏寄，站內通知不受影響。</summary>
    public class NotificationEmailQueue
    {
        private readonly Channel<IReadOnlyList<Guid>> _channel = Channel.CreateBounded<IReadOnlyList<Guid>>(
            new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

        public void Enqueue(IReadOnlyList<Guid> notificationIds) => _channel.Writer.TryWrite(notificationIds);
        public IAsyncEnumerable<IReadOnlyList<Guid>> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);
    }

    /// <summary>
    /// 收集同一個請求（或背景工作的一輪）建立的通知，等 scope 結束才排入寄信。
    /// 這時交易都已經結束：寄信前會用 Id 從資料庫重新讀取，被 rollback 的通知讀不到，就不會寄出。
    /// </summary>
    public sealed class NotificationEmailOutbox(NotificationEmailQueue queue) : IDisposable
    {
        private readonly List<Guid> _ids = [];

        public void Add(NotificationType type, Guid notificationId)
        {
            if (NotificationEmailTemplate.Supports(type)) _ids.Add(notificationId);
        }

        public void Dispose()
        {
            if (_ids.Count == 0) return;
            queue.Enqueue([.. _ids]);
            _ids.Clear();
        }
    }
}
