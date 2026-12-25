using backend.Util;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace backend.Tests.Util;

public class DatabaseUrlTests
{
    [Fact]
    public void Postgres_url_is_converted_to_a_connection_string()
    {
        var cs = DatabaseUrl.ToNpgsqlConnectionString("postgresql://alice:s3cret@db.example.com:6543/mydb?sslmode=require");
        var b = new NpgsqlConnectionStringBuilder(cs);

        Assert.Equal("db.example.com", b.Host);
        Assert.Equal(6543, b.Port);
        Assert.Equal("mydb", b.Database);
        Assert.Equal("alice", b.Username);
        Assert.Equal("s3cret", b.Password);
        Assert.Equal(SslMode.Require, b.SslMode);
    }

    [Fact]
    public void Default_port_is_5432_and_postgres_scheme_is_accepted()
    {
        var b = new NpgsqlConnectionStringBuilder(DatabaseUrl.ToNpgsqlConnectionString("postgres://u:p@host/db"));
        Assert.Equal(5432, b.Port);
        Assert.Equal("host", b.Host);
    }

    [Fact]
    public void Percent_encoded_credentials_are_decoded()
    {
        var b = new NpgsqlConnectionStringBuilder(
            DatabaseUrl.ToNpgsqlConnectionString("postgresql://us%40er:p%3Ass%2Fw@host/db"));
        Assert.Equal("us@er", b.Username);
        Assert.Equal("p:ss/w", b.Password);
    }

    [Fact]
    public void Password_containing_a_colon_is_kept_whole()
    {
        // 密碼經過 percent-encoding 後仍可能含有 ':'（未編碼時 Uri 會以第一個冒號分隔）
        var b = new NpgsqlConnectionStringBuilder(DatabaseUrl.ToNpgsqlConnectionString("postgresql://u:a:b@host/db"));
        Assert.Equal("u", b.Username);
        Assert.Equal("a:b", b.Password);
    }

    [Theory]
    [InlineData("disable", SslMode.Disable)]
    [InlineData("prefer", SslMode.Prefer)]
    [InlineData("verify-ca", SslMode.VerifyCA)]
    [InlineData("verify-full", SslMode.VerifyFull)]
    [InlineData("require", SslMode.Require)]
    [InlineData("something-else", SslMode.Require)]
    public void Ssl_mode_is_parsed(string value, SslMode expected)
    {
        var b = new NpgsqlConnectionStringBuilder(
            DatabaseUrl.ToNpgsqlConnectionString($"postgresql://u:p@host/db?sslmode={value}"));
        Assert.Equal(expected, b.SslMode);
    }

    [Fact]
    public void Missing_ssl_mode_defaults_to_require()
    {
        var b = new NpgsqlConnectionStringBuilder(DatabaseUrl.ToNpgsqlConnectionString("postgresql://u:p@host/db"));
        Assert.Equal(SslMode.Require, b.SslMode);
    }

    [Fact]
    public void Channel_binding_is_applied_only_when_required()
    {
        var on = new NpgsqlConnectionStringBuilder(
            DatabaseUrl.ToNpgsqlConnectionString("postgresql://u:p@host/db?channel_binding=require"));
        var off = new NpgsqlConnectionStringBuilder(DatabaseUrl.ToNpgsqlConnectionString("postgresql://u:p@host/db"));
        Assert.Equal(ChannelBinding.Require, on.ChannelBinding);
        Assert.NotEqual(ChannelBinding.Require, off.ChannelBinding);
    }

    [Fact]
    public void An_existing_npgsql_connection_string_is_returned_unchanged()
    {
        const string cs = "Host=localhost;Database=x;Username=u;Password=p";
        Assert.Equal(cs, DatabaseUrl.ToNpgsqlConnectionString(cs));
    }

    [Fact]
    public void Configured_connection_string_takes_precedence_over_environment()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=configured;Database=x",
            }).Build();

        Assert.Equal("Host=configured;Database=x", DatabaseUrl.Resolve(config));
    }

    [Fact]
    public void Resolve_without_any_configuration_throws_a_helpful_error()
    {
        var saved = (Environment.GetEnvironmentVariable("DATABASE_URL"), Environment.GetEnvironmentVariable("DATABASE_URL_POOLED"), Environment.GetEnvironmentVariable("DATABASE_URL_POOL"));
        try
        {
            Environment.SetEnvironmentVariable("DATABASE_URL", null);
            Environment.SetEnvironmentVariable("DATABASE_URL_POOLED", null);
            Environment.SetEnvironmentVariable("DATABASE_URL_POOL", null);
            var ex = Assert.Throws<InvalidOperationException>(() => DatabaseUrl.Resolve(new ConfigurationBuilder().Build()));
            Assert.Contains("DATABASE_URL", ex.Message);

            // .env 與 Render 上實際使用的名稱：執行時走連線池，migration 走直連
            Environment.SetEnvironmentVariable("DATABASE_URL", "postgresql://u:p@ep-x.neon.tech/db");
            Environment.SetEnvironmentVariable("DATABASE_URL_POOL", "postgresql://u:p@ep-x-pooler.neon.tech/db");
            Assert.Contains("ep-x-pooler.", DatabaseUrl.Resolve(new ConfigurationBuilder().Build()));
            Assert.DoesNotContain("-pooler.", DatabaseUrl.ResolveDirect());
        }
        finally
        {
            Environment.SetEnvironmentVariable("DATABASE_URL", saved.Item1);
            Environment.SetEnvironmentVariable("DATABASE_URL_POOLED", saved.Item2);
            Environment.SetEnvironmentVariable("DATABASE_URL_POOL", saved.Item3);
        }
    }
}
