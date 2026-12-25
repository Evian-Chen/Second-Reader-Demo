using System.Net;
using backend.Exceptions;
using backend.Service;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Service;

public class GoogleBookServiceTests
{
    private sealed class FakeHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private static GoogleBookService Create(FakeHandler handler) => new(
        new HttpClient(handler), NullLogger<GoogleBookService>.Instance,
        new MemoryCache(new MemoryCacheOptions()), new ConfigurationBuilder().Build());

    private const string Body = """
    {"items":[
      {"volumeInfo":{"title":"有兩種 ISBN","authors":["甲"],"industryIdentifiers":[{"type":"ISBN_10","identifier":"0306406152"},{"type":"ISBN_13","identifier":"9780306406157"}]}},
      {"volumeInfo":{"title":"沒有 ISBN","industryIdentifiers":[{"type":"OTHER","identifier":"X"}]}},
      {"volumeInfo":{"title":"重複","industryIdentifiers":[{"type":"ISBN_13","identifier":"9780306406157"}]}},
      {"volumeInfo":{"title":"只有 ISBN-10","industryIdentifiers":[{"type":"ISBN_10","identifier":"0306406152"}]}}
    ]}
    """;

    [Fact]
    public async Task Search_keeps_only_distinct_books_with_an_isbn_and_prefers_isbn13()
    {
        var result = await Create(new FakeHandler(HttpStatusCode.OK, Body)).SearchAsync("書", 10);
        Assert.Equal(["9780306406157", "0306406152"], result.Select(b => b.ISBN));
        Assert.Equal("有兩種 ISBN", result[0].Title);
    }

    [Fact]
    public async Task Same_keyword_is_served_from_cache()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, Body);
        var service = Create(handler);
        await service.SearchAsync("Book", 10);
        await service.SearchAsync(" book ", 10);
        Assert.Equal(1, handler.Calls);
    }

    [Fact]
    public async Task No_results_is_an_empty_list_and_blank_keyword_calls_nothing()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{}");
        var service = Create(handler);
        Assert.Empty(await service.SearchAsync("  ", 10));
        Assert.Equal(0, handler.Calls);
        Assert.Empty(await service.SearchAsync("x", 10));
    }

    [Fact]
    public async Task Rate_limit_becomes_an_external_service_error() =>
        await Assert.ThrowsAsync<ExternalServiceException>(() => Create(new FakeHandler(HttpStatusCode.TooManyRequests, "{}")).SearchAsync("x", 10));
}
