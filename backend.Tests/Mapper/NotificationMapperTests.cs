using backend.Enums;
using backend.Mapper;
using backend.Model;
using Xunit;

namespace backend.Tests.Mapper;

public class NotificationMapperTests
{
    [Fact]
    public void Params_json_is_exposed_as_an_object()
    {
        var dto = new Notification
        {
            NotificationType = NotificationType.OrderRequest,
            ParamsJson = "{\"orderItemId\":\"abc\",\"bookTitle\":\"B\"}",
        }.ToDtoFromModel();

        Assert.Equal("abc", (string?)dto.Params["orderItemId"]);
        Assert.Equal("B", (string?)dto.Params["bookTitle"]);
    }

    [Fact]
    public void A_notification_without_an_actor_is_from_the_system()
    {
        Assert.Equal(backend.Util.Accounts.System, new Notification().ToDtoFromModel().ActorAccountId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    public void Bad_or_empty_params_become_an_empty_object(string json)
    {
        var dto = new Notification { ParamsJson = json }.ToDtoFromModel();
        Assert.Empty(dto.Params);
    }
}
