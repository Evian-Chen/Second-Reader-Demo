namespace backend.Util
{
    public static class ImageFormat
    {
        /// <summary>由檔頭判斷圖片格式；不是 JPEG / PNG / WebP 回傳 null</summary>
        public static string? Detect(ReadOnlySpan<byte> data)
        {
            if (data.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF])) return "image/jpeg";
            if (data.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return "image/png";
            if (data.Length >= 12 && data.StartsWith("RIFF"u8) && data.Slice(8, 4).SequenceEqual("WEBP"u8)) return "image/webp";
            return null;
        }
    }
}
