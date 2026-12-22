using System.Reflection;
using backend.Exceptions;

namespace backend.Util
{
    public static class ApiDocs
    {
        /// <summary>Swagger 首頁說明：錯誤格式與所有錯誤碼（由 <see cref="ErrorCodes"/> 反射產生，不會漏）。</summary>
        public static string ErrorCodeDescription()
        {
            var codes = typeof(ErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral)
                .Select(f => $"- `{f.GetRawConstantValue()}`");

            return "錯誤回應格式：`{ error, code, errors? }`。前端依 `code` 翻譯，`error` 僅供除錯。" +
                   "回應標頭 `X-Request-Id` 可用來對照伺服器日誌。\n\n" +
                   "狀態碼：400 參數錯誤、401 未登入、403 非擁有者、404 找不到、409 狀態衝突、502 外部服務失敗、500 未預期錯誤。\n\n" +
                   "錯誤碼：\n" + string.Join("\n", codes);
        }
    }
}
