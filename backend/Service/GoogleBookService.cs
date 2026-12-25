using System.Text.Json;
using backend.Dto.GoogleBook;
using backend.Exceptions;
using backend.Interface;
using Microsoft.Extensions.Caching.Memory;

namespace backend.Service
{
    public class GoogleBookService : IGoogleBookService
    {
        private readonly HttpClient _http;
        private readonly ILogger<GoogleBookService> _logger;

        private readonly IMemoryCache _cache;
        private readonly string? _apiKey;

        public GoogleBookService(HttpClient http, ILogger<GoogleBookService> logger, IMemoryCache cache, IConfiguration config)
        {
            _http = http;
            _logger = logger;
            _cache = cache;
            _apiKey = config["GoogleBooks:ApiKey"];  // 選填：沒有金鑰時用共用額度，較容易被限流
        }

        public async Task<GoogleBookResultDto?> GetByIsbnAsync(string isbn)
        {
            var items = await QueryAsync($"isbn:{isbn}", 1);
            return items.Count == 0 ? null : ToDto(items[0], isbn);
        }

        public async Task<List<GoogleBookResultDto>> SearchAsync(string keyword, int limit)
        {
            keyword = keyword.Trim();
            if (keyword.Length == 0) return [];
            limit = Math.Clamp(limit, 1, 20);

            // 同樣的關鍵字短時間內不重複打外部 API
            var key = $"google-books:{limit}:{keyword.ToLowerInvariant()}";
            if (_cache.TryGetValue(key, out List<GoogleBookResultDto>? cached)) return cached!;

            var items = await QueryAsync(keyword, 40);  // 有些結果沒有 ISBN，多抓一些再過濾
            var result = items.Select(i => ToDto(i, null)).OfType<GoogleBookResultDto>()
                .DistinctBy(b => b.ISBN).Take(limit).ToList();
            _cache.Set(key, result, TimeSpan.FromMinutes(30));
            return result;
        }

        private async Task<List<JsonElement>> QueryAsync(string q, int maxResults)
        {
            var url = $"https://www.googleapis.com/books/v1/volumes?q={Uri.EscapeDataString(q)}&maxResults={maxResults}&printType=books";
            if (!string.IsNullOrWhiteSpace(_apiKey)) url += $"&key={Uri.EscapeDataString(_apiKey)}";
            try
            {
                var json = await _http.GetFromJsonAsync<JsonElement>(url);
                return json.TryGetProperty("items", out var items) ? [.. items.EnumerateArray()] : [];
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                // 不記 url：可能含 API 金鑰
                _logger.LogWarning("Google Books request failed: {Error} {Status}", ex.GetType().Name, (ex as HttpRequestException)?.StatusCode);
                throw new ExternalServiceException("Google Books is currently unavailable.");
            }
        }

        /// <param name="isbn">已知的 ISBN；null 代表從結果裡取（優先 ISBN-13），沒有就回傳 null</param>
        private static GoogleBookResultDto? ToDto(JsonElement item, string? isbn)
        {
            if (!item.TryGetProperty("volumeInfo", out var info)) return null;

            var title = info.TryGetProperty("title", out var t) ? t.GetString() : null;
            if (string.IsNullOrWhiteSpace(title)) return null;

            isbn ??= FindIsbn(info);
            if (isbn == null) return null;

            var authors = info.TryGetProperty("authors", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList()
                : new List<string>();

            return new GoogleBookResultDto
            {
                Title = title,
                Authors = authors,
                ISBN = isbn,
                PreviewLink = info.TryGetProperty("previewLink", out var p) ? p.GetString() ?? string.Empty : string.Empty
            };
        }

        private static string? FindIsbn(JsonElement info)
        {
            if (!info.TryGetProperty("industryIdentifiers", out var ids) || ids.ValueKind != JsonValueKind.Array) return null;
            var byType = ids.EnumerateArray()
                .Where(x => x.TryGetProperty("type", out _) && x.TryGetProperty("identifier", out _))
                .Select(x => (Type: x.GetProperty("type").GetString(), Value: x.GetProperty("identifier").GetString()))
                .ToList();
            return byType.FirstOrDefault(x => x.Type == "ISBN_13").Value ?? byType.FirstOrDefault(x => x.Type == "ISBN_10").Value;
        }
    }
}
