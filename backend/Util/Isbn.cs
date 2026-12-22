namespace backend.Util
{
    public static class Isbn
    {
        /// <summary>去掉連字號、空白等符號，X 轉大寫；書目以這個格式去重。</summary>
        public static string Normalize(string? isbn) =>
            new string((isbn ?? string.Empty).Where(char.IsAsciiLetterOrDigit).ToArray()).ToUpperInvariant();
    }
}
