using backend.Dto.Notification;
using backend.Model;
using Newtonsoft.Json.Linq;

namespace backend.Mapper
{
    public static class NotificationMapper
    {
        public static NotificationDto ToDtoFromModel(this Notification notification, string? actorAccountId = null)
        {
            JObject p;
            try { p = JObject.Parse(string.IsNullOrWhiteSpace(notification.ParamsJson) ? "{}" : notification.ParamsJson); }
            catch (Newtonsoft.Json.JsonException) { p = new JObject(); }

            return new NotificationDto
            {
                Id = notification.Id,
                NotificationType = notification.NotificationType,
                ActorAccountId = actorAccountId ?? notification.Actor?.AccountId ?? Util.Accounts.System,  // 查詢時需 Include(Actor)
                Params = p,
                CreatedAt = notification.CreatedAt,
                ReadAt = notification.ReadAt,
                UnRead = notification.UnRead
            };
        }
    }
}
