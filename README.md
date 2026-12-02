# Second Reader（黑白冊）

二手書媒合平台：結合閱讀貼文社群與二手書買賣。採去中心化的純媒合模式，付款與交付由買賣雙方線下完成，系統不處理金流。

> 開發進度與待辦請見 [`IMPLEMENTATION_PLAN.md`](./IMPLEMENTATION_PLAN.md)。

## 技術棧

| 層 | 技術 |
|---|---|
| 前端 | Vue 3、Vite、Pinia、Vue Router、Axios、PrimeVue、vue3-toastify |
| 後端 | ASP.NET Core（.NET 10）、EF Core、Swagger |
| 資料庫 | PostgreSQL（Npgsql） |
| 登入 | Clerk（正式）／Dev Fake Auth（僅本地開發） |
| OCR | Tesseract（由書籍照片辨識 ISBN，再查 Google Books） |

## 後端

```bash
cd backend
dotnet restore
dotnet watch run
```

- Swagger：<http://localhost:5078/swagger/index.html>
- 資料庫（Neon / 任何 Postgres）：在 repo 根目錄建立 `.env`（已被 git 忽略）：
  ```
  DATABASE_URL=postgresql://...        # 直連，migration 使用
  DATABASE_URL_POOLED=postgresql://... # 連線池，執行時優先使用（可省略）
  ```
  也可改用 `dotnet user-secrets` 設定 `ConnectionStrings:DefaultConnection`。
- Migration（需要 `dotnet tool install -g dotnet-ef --version 10.0.1`）：
  ```bash
  cd backend
  dotnet ef database update          # 套用到資料庫
  dotnet ef migrations add <Name>    # 新增 migration
  ```
  若本機只裝了較新的 .NET（例如 11），執行 `dotnet ef` 時需加上環境變數 `DOTNET_ROLL_FORWARD=Major`，或另外安裝 .NET 10 SDK。
- 種子資料：`appsettings.Development.json` 的 `Seed:Enabled=true` 時，資料庫沒有使用者就會自動建立測試資料（帳號 alice / bob / carol，Dev auth token 為 `user_dev_001` / `002` / `003`）。
- 允許的前端網域：`Cors:AllowedOrigins`（預設 `http://localhost:5173`）。
- 登入（Clerk）：`Clerk:Issuer` 設定在 `appsettings.json`。Clerk Dashboard 需到 **Sessions → Customize session token** 加入 `{ "email": "{{user.primary_email_address}}" }`，後端才能取得 email。本機要測 Clerk 登入時，以環境變數 `Auth__UseDevFakeAuth=false` 關閉假驗證，前端在 `frontend/.env.local` 設 `VITE_AUTH_MODE=clerk` 與 `VITE_CLERK_PUBLISHABLE_KEY`。
- 開發環境設定 `Auth:UseDevFakeAuth=true` 時，`Authorization: Bearer <任意字串>` 會被當成使用者 ID（如 `user_dev_001`），方便在 Swagger 測試需登入的 API。

### OCR（Tesseract）

`backend/tessdata/` 內含 `chi_tra.traineddata` 與 `eng.traineddata`，建置時會複製到輸出目錄。
`POST /api/books/isbn`（multipart/form-data，欄位 `Img`）會辨識 ISBN 並回傳 Google Books 書目。建議拍書本內頁的 ISBN，成功率比條碼旁的數字高。

## 前端

```bash
cd frontend
npm install
npm run dev
```

預設網址 <http://localhost:5173>。詳細說明見 [`frontend/DEVELOPER.md`](./frontend/DEVELOPER.md)。
