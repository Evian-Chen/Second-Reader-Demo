using System.Text.Json;
using backend.Dto.GoogleBook;
using backend.Exceptions;
using backend.Interface;

namespace backend.Service
{
    public class GoogleBookService : IGoogleBookService
    {
        private readonly HttpClient _http;
        private readonly ILogger<GoogleBookService> _logger;

        public GoogleBookService(HttpClient http, ILogger<GoogleBookService> logger)
        {
            _http = http;
            _logger = logger;
        }

        public async Task<GoogleBookResultDto?> GetByIsbnAsync(string isbn)
        {
            var url = $"https://www.googleapis.com/books/v1/volumes?q=isbn:{Uri.EscapeDataString(isbn)}";

            JsonElement json;
            try
            {
                json = await _http.GetFromJsonAsync<JsonElement>(url);
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                _logger.LogWarning(ex, "Google Books request failed for ISBN {Isbn}.", isbn);
                throw new ExternalServiceException("Google Books is currently unavailable.");
            }

            if (!json.TryGetProperty("items", out var items) || items.GetArrayLength() == 0)
                return null;

            if (!items[0].TryGetProperty("volumeInfo", out var volumeInfo))
                return null;

            var title = volumeInfo.TryGetProperty("title", out var t) ? t.GetString() : null;
            if (string.IsNullOrWhiteSpace(title)) return null;

            var authors = volumeInfo.TryGetProperty("authors", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList()
                : new List<string>();

            return new GoogleBookResultDto
            {
                Title = title,
                Authors = authors,
                ISBN = isbn,
                PreviewLink = volumeInfo.TryGetProperty("previewLink", out var p) ? p.GetString() ?? string.Empty : string.Empty
            };
        }
    }
}
