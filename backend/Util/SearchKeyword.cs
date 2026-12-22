using backend.Exceptions;

namespace backend.Util
{
    /// <summary>搜尋關鍵字的共用處理（配合 Postgres <c>ILike</c>，跳脫字元為 <c>\</c>）。</summary>
    public static class SearchKeyword
    {
        /// <summary>書名最長 200 字，搜尋頁會把整個書名帶進來，所以上限跟著書名。</summary>
        public const int MaxLength = 200;

        /// <summary>把使用者輸入的 % _ \ 當成一般字元。</summary>
        public static string Escape(string value) =>
            value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        public static string Contains(string value) => "%" + Escape(value) + "%";

        /// <summary>
        /// 去除前後空白；空字串回 null（代表不篩選）。
        /// 至少 2 個字元，但中日韓文字 1 個字就有意義，所以放行。
        /// </summary>
        public static string? Validate(string? value)
        {
            value = value?.Trim();
            if (string.IsNullOrEmpty(value)) return null;
            if (value.Length > MaxLength)
                throw new BadRequestException(ErrorCodes.ValidationError, $"Search keyword is too long (max {MaxLength}).");
            if (value.Length < 2 && value[0] < '\u2E80')  // U+2E80 之後為中日韓文字區段
                throw new BadRequestException(ErrorCodes.SearchKeywordTooShort, "Search keyword is too short.");
            return value;
        }
    }
}
