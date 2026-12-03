using backend.Service;
using Microsoft.Extensions.Configuration;

namespace backend.Tests.Service;

public class CartOptionsTests
{
    [Fact]
    public void Defaults_match_the_plan()
    {
        var o = new CartOptions();
        Assert.Equal(TimeSpan.FromHours(24), o.ReservationDuration);
        Assert.Equal(TimeSpan.FromMinutes(10), o.ExpiryCheckInterval);
        Assert.False(o.EnableExpiryWorker);
    }

    [Fact]
    public void Binds_timespans_and_switch_from_configuration()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Cart:ReservationDuration"] = "01:30:00",
            ["Cart:ExpiryCheckInterval"] = "00:00:30",
            ["Cart:EnableExpiryWorker"] = "true",
        }).Build();

        var o = config.GetSection(CartOptions.SectionName).Get<CartOptions>()!;

        Assert.Equal(TimeSpan.FromMinutes(90), o.ReservationDuration);
        Assert.Equal(TimeSpan.FromSeconds(30), o.ExpiryCheckInterval);
        Assert.True(o.EnableExpiryWorker);
    }

    [Fact]
    public void Shipped_appsettings_keep_the_worker_off_with_24h_reservation()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        Assert.True(File.Exists(path));
        var o = new ConfigurationBuilder().AddJsonFile(path).Build()
            .GetSection(CartOptions.SectionName).Get<CartOptions>()!;

        Assert.False(o.EnableExpiryWorker);
        Assert.Equal(TimeSpan.FromHours(24), o.ReservationDuration);
    }
}
