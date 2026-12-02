/** 後端統一錯誤格式（對應 ApiErrorResponse）。`code` 為穩定錯誤碼，供前端翻譯。 */
export interface ErrorResponseDTO {
  error: string
  code: string
  /** 欄位驗證錯誤（code 為 VALIDATION_ERROR 時才有） */
  errors?: Record<string, string[]>
}
