using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace backend.Service.Email
{
    public record EmailMessage(string To, string Subject, string Html);

    public interface IEmailSender
    {
        Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
    }

    /// <summary>寄送失敗；<see cref="Transient"/> 代表稍後重試可能會成功</summary>
    public class EmailSendException(string message, bool transient) : Exception(message)
    {
        public bool Transient { get; } = transient;
    }

    /// <summary>
    /// 透過 Brevo 的 HTTP API 寄信（Render 免費方案封鎖 SMTP 連接埠，不能用 SMTP）。
    /// </summary>
    public class BrevoEmailSender(HttpClient http, IOptions<EmailOptions> options) : IEmailSender
    {
        public const string Endpoint = "https://api.brevo.com/v3/smtp/email";

        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            var o = options.Value;
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
            {
                Content = JsonContent.Create(new
                {
                    sender = new { email = o.FromAddress, name = o.FromName },
                    to = new[] { new { email = message.To } },
                    subject = message.Subject,
                    htmlContent = message.Html,
                }),
            };
            request.Headers.Add("api-key", o.BrevoApiKey);

            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) return;

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new EmailSendException(
                $"Brevo responded {(int)response.StatusCode}: {body[..Math.Min(body.Length, 300)]}",
                transient: response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500);
        }
    }

    /// <summary>開發 / 測試用：把信存成檔案，不寄出</summary>
    public class PickupEmailSender(IOptions<EmailOptions> options) : IEmailSender
    {
        public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(options.Value.PickupDirectory);
            var path = Path.Combine(options.Value.PickupDirectory, $"{Guid.NewGuid()}.json");
            // 先寫暫存檔再改名，讀的人才不會讀到一半的內容
            await File.WriteAllTextAsync(path + ".tmp", JsonSerializer.Serialize(message, JsonSerializerOptions.Web), cancellationToken);
            File.Move(path + ".tmp", path);
        }
    }
}
