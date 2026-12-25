using System.Net;
using System.Text.Json;
using backend.Data;
using backend.Enums;
using backend.Model;
using backend.Repository;
using backend.Service.Email;
using backend.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace backend.Tests.Service;

/// <summary>通知寄信：只寄重要類型、等交易成功才寄、可關閉、失敗會重試且不影響其他信。</summary>
public class NotificationEmailTests
{
    private sealed class FakeSender : IEmailSender
    {
        public List<EmailMessage> Sent { get; } = [];
        public Queue<Exception> Failures { get; } = new();
        public int Calls { get; private set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Calls++;
            if (Failures.TryDequeue(out var ex)) throw ex;
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }

    /// <summary>不真的等待，重試的間隔立即結束</summary>
    private sealed class InstantTime : TimeProvider
    {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(callback, state, dueTime == Timeout.InfiniteTimeSpan ? dueTime : TimeSpan.Zero, period);
    }

    private sealed class World : IDisposable
    {
        public TestDb Db { get; } = new();
        public FakeSender Sender { get; } = new();
        public NotificationEmailQueue Queue { get; } = new();
        public AppUser Seller, Buyer;
        private readonly ServiceProvider _provider;

        public World()
        {
            Seller = Db.AddUser("seller"); Buyer = Db.AddUser("buyer");
            _provider = new ServiceCollection()
                .AddScoped(_ => Db.NewContext())
                .AddSingleton<IEmailSender>(Sender)
                .BuildServiceProvider();
        }

        /// <summary>模擬一個請求：建立通知、（可選）儲存，結束時排入寄信</summary>
        public async Task RequestAsync(Func<MeNotificationRepository, Task> work, bool save = true)
        {
            using var ctx = Db.NewContext();
            using var outbox = new NotificationEmailOutbox(Queue);
            await work(new MeNotificationRepository(ctx, outbox));
            if (save) await ctx.SaveChangesAsync();
        }

        /// <summary>處理目前排隊中的信；沒有東西時很快結束</summary>
        public async Task DrainAsync()
        {
            var worker = new NotificationEmailWorker(Queue, _provider.GetRequiredService<IServiceScopeFactory>(),
                Options.Create(new EmailOptions { SiteUrl = "https://site.test/" }), new InstantTime(), NullLogger<NotificationEmailWorker>.Instance);
            using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
            try
            {
                await foreach (var ids in Queue.ReadAllAsync(cts.Token)) await worker.ProcessAsync(ids, CancellationToken.None);
            }
            catch (OperationCanceledException) { }
        }

        public void Dispose() { _provider.Dispose(); Db.Dispose(); }
    }

    [Fact]
    public async Task A_new_order_is_emailed_to_the_seller_with_all_books_in_one_message()
    {
        using var w = new World();
        var a = w.Db.AddUserBook(w.Seller, w.Db.AddBook("甲書"));
        var b = w.Db.AddUserBook(w.Seller, w.Db.AddBook("<b>乙</b>"));
        await w.RequestAsync(async n =>
        {
            await n.CreateOrderRequestAsync(w.Buyer, a.Id);
            await n.CreateOrderRequestAsync(w.Buyer, b.Id);
        });
        await w.DrainAsync();

        var mail = Assert.Single(w.Sender.Sent);
        Assert.Equal(w.Seller.Email, mail.To);
        Assert.Equal("你有新的訂單：《甲書》等 2 本", mail.Subject);
        Assert.Contains("@buyer", mail.Html);
        Assert.Contains("《甲書》", WebUtility.HtmlDecode(mail.Html));
        Assert.Contains("https://site.test/orders?tab=sell", mail.Html);
        Assert.DoesNotContain("<b>", mail.Html);  // 使用者輸入的內容不能變成 HTML
    }

    [Fact]
    public async Task Order_results_and_queue_promotion_are_emailed_to_the_buyer()
    {
        using var w = new World();
        var ub = w.Db.AddUserBook(w.Seller, w.Db.AddBook("某書"));
        await w.RequestAsync(n => n.CreateOrderAcceptedAsync(w.Buyer, ub.Id));
        await w.RequestAsync(n => n.CreateOrderRejectedAsync(w.Buyer, ub.Id));
        await w.RequestAsync(n => n.CreateWaitlistAcceptedAsync(w.Buyer, ub.Id));
        await w.DrainAsync();

        Assert.Equal(["賣家已接受你的訂單：《某書》", "賣家無法接受你的訂單：《某書》", "你排隊的書輪到你了：《某書》"], w.Sender.Sent.Select(m => m.Subject));
        Assert.All(w.Sender.Sent, m => Assert.Equal(w.Buyer.Email, m.To));
    }

    [Fact]
    public async Task Other_notifications_are_not_emailed()
    {
        using var w = new World();
        var ub = w.Db.AddUserBook(w.Seller);
        await w.RequestAsync(async n =>
        {
            await n.CreateWelcomeMessageAsync(w.Buyer);
            await n.CreateCartItemExpiredAsync(w.Buyer, ub.Id);
            await n.CompleteOrderItemFromBuyerAsync(w.Buyer, ub.Id);
        });
        await w.DrainAsync();
        Assert.Empty(w.Sender.Sent);
    }

    [Fact]
    public async Task A_notification_that_was_not_saved_is_not_emailed()
    {
        using var w = new World();
        var ub = w.Db.AddUserBook(w.Seller);
        await w.RequestAsync(n => n.CreateOrderRequestAsync(w.Buyer, ub.Id), save: false);
        await w.DrainAsync();
        Assert.Empty(w.Sender.Sent);
    }

    [Fact]
    public async Task Users_who_opted_out_or_have_no_real_address_get_no_email()
    {
        using var w = new World();
        var ub = w.Db.AddUserBook(w.Seller);
        using (var ctx = w.Db.NewContext())
        {
            ctx.AppUsers.Single(u => u.Id == w.Seller.Id).EmailNotificationsEnabled = false;
            ctx.AppUsers.Single(u => u.Id == w.Buyer.Id).Email = "user_x@no-email.invalid";
            ctx.SaveChanges();
        }
        await w.RequestAsync(async n =>
        {
            await n.CreateOrderRequestAsync(w.Buyer, ub.Id);
            await n.CreateOrderAcceptedAsync(w.Buyer, ub.Id);
        });
        await w.DrainAsync();
        Assert.Equal(0, w.Sender.Calls);
    }

    [Fact]
    public async Task Temporary_failures_are_retried_and_permanent_ones_do_not_block_the_next_email()
    {
        using var w = new World();
        var ub = w.Db.AddUserBook(w.Seller);
        w.Sender.Failures.Enqueue(new EmailSendException("busy", transient: true));
        w.Sender.Failures.Enqueue(new HttpRequestException("network"));
        await w.RequestAsync(n => n.CreateOrderRequestAsync(w.Buyer, ub.Id));
        await w.DrainAsync();
        Assert.Equal((3, 1), (w.Sender.Calls, w.Sender.Sent.Count));

        w.Sender.Failures.Enqueue(new EmailSendException("bad key", transient: false));
        await w.RequestAsync(async n =>
        {
            await n.CreateOrderRequestAsync(w.Buyer, ub.Id);
            await n.CreateOrderAcceptedAsync(w.Buyer, ub.Id);
        });
        await w.DrainAsync();
        Assert.Equal((5, 2), (w.Sender.Calls, w.Sender.Sent.Count));
    }

    [Fact]
    public async Task Without_email_settings_notifications_still_work()
    {
        // 正式環境還沒設定金鑰時，outbox 不會註冊
        using var db = new TestDb();
        var user = db.AddUser();
        using var provider = new ServiceCollection().AddScoped(_ => db.NewContext()).AddScoped<MeNotificationRepository>().BuildServiceProvider();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<MeNotificationRepository>().CreateWelcomeMessageAsync(user);
        await scope.ServiceProvider.GetRequiredService<ApplicationDBContext>().SaveChangesAsync();
        Assert.Single(db.NotificationsFor(user));
    }

    private sealed class CapturingHandler(HttpStatusCode status) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Request = request;
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new HttpResponseMessage(status) { Content = new StringContent("""{"code":"x"}""") };
        }
    }

    private static BrevoEmailSender Brevo(CapturingHandler handler) => new(new HttpClient(handler),
        Options.Create(new EmailOptions { BrevoApiKey = "test-key", FromAddress = "from@example.com", FromName = "黑白冊" }));

    [Fact]
    public async Task Brevo_request_has_the_documented_shape()
    {
        var handler = new CapturingHandler(HttpStatusCode.Created);
        await Brevo(handler).SendAsync(new EmailMessage("to@example.com", "主旨", "<p>內容</p>"), default);

        Assert.Equal((HttpMethod.Post, "https://api.brevo.com/v3/smtp/email"), (handler.Request!.Method, handler.Request.RequestUri!.ToString()));
        Assert.Equal("test-key", handler.Request.Headers.GetValues("api-key").Single());
        var json = JsonDocument.Parse(handler.Body).RootElement;
        Assert.Equal("from@example.com", json.GetProperty("sender").GetProperty("email").GetString());
        Assert.Equal("to@example.com", json.GetProperty("to")[0].GetProperty("email").GetString());
        Assert.Equal(("主旨", "<p>內容</p>"), (json.GetProperty("subject").GetString(), json.GetProperty("htmlContent").GetString()));
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.BadGateway, true)]
    public async Task Brevo_errors_say_whether_to_retry(HttpStatusCode status, bool transient)
    {
        var ex = await Assert.ThrowsAsync<EmailSendException>(() => Brevo(new CapturingHandler(status)).SendAsync(new EmailMessage("a@b.c", "s", "h"), default));
        Assert.Equal(transient, ex.Transient);
        Assert.DoesNotContain("test-key", ex.Message);
    }
}
