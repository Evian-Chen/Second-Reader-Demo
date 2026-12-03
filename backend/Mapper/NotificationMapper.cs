using backend.Dto.Notification;
using backend.Model;
using Newtonsoft.Json.Linq;

namespace backend.Mapper
{
    public static class NotificationMapper
    {
        public static NotificationDto ToDtoFromModel(this Notification notification)
        {
            JObject p;
            try { p = JObject.Parse(string.IsNullOrWhiteSpace(notification.ParamsJson) ? "{}" : notification.ParamsJson); }
            catch (Newtonsoft.Json.JsonException) { p = new JObject(); }

            return new NotificationDto
            {
                Id = notification.Id,
                NotificationType = notification.NotificationType,
                ActorAccountId = notification.ActorAccountId,
                Params = p,
                CreatedAt = notification.CreatedAt,
                ReadAt = notification.ReadAt,
                UnRead = notification.UnRead
            };
        }
    }
}
