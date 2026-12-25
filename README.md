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
  DATABASE_URL_POOL=postgresql://...   # 連線池（主機名稱含 -pooler），執行時優先使用；DATABASE_URL_POOLED 也可以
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
- 登入（Clerk）：`Clerk:Issuer` 設定在 `appsettings.json`。Clerk Dashboard 需到 **Sessions → Customize session token** 加入 `{ "email": "{{user.primary_email_address}}" }`，後端才能取得 email。本機要測 Clerk 登入時，以環境變數 `Auth__UseDevFakeAuth=false` 關閉假驗證，前端在 `frontend/.env` 設 `VITE_AUTH_MODE=clerk` 與 `VITE_CLERK_PUBLISHABLE_KEY`。
- 開發環境設定 `Auth:UseDevFakeAuth=true` 時，`Authorization: Bearer <任意字串>` 會被當成使用者 ID（如 `user_dev_001`），方便在 Swagger 測試需登入的 API。

### Email 通知（Brevo）

新訂單、訂單被接受或拒絕、排隊輪到時，除了站內通知也會寄信。設定以下環境變數才會啟用，沒設定就只有站內通知：

| 變數 | 說明 |
|---|---|
| `Email__BrevoApiKey` | Brevo 的 API key（不是 SMTP key） |
| `Email__FromAddress` | 寄件地址，必須是在 Brevo 驗證過的寄件者 |
| `Email__SiteUrl` | 信中連結的網址；正式環境已寫在 `appsettings.Production.json` |

本機想看信件內容時，設定 `Email__PickupDirectory=<資料夾>`，信會存成 JSON 檔而不寄出（只在 Development 有效）。
Render 免費方案封鎖 SMTP 連接埠，所以使用 HTTP API。

### OCR（Tesseract）

後端呼叫 `tesseract` 命令列程式：Docker 映像檔已內建；Windows 需安裝 [Tesseract](https://github.com/UB-Mannheim/tesseract/wiki) 並加入 PATH，或設定 `Ocr:TesseractPath`。
書名與作者查自 Google Books。沒有 API 金鑰時用的是所有人共用的額度，經常已用完（回 502 `EXTERNAL_SERVICE_ERROR`），建議設定環境變數 `GoogleBooks__ApiKey`。
`POST /api/books/isbn`（multipart/form-data，欄位 `Img`）會辨識 ISBN 並回傳 Google Books 書目。建議拍書本內頁的 ISBN，成功率比條碼旁的數字高。

## 前端

```bash
cd frontend
npm install
npm run dev
```

預設網址 <http://localhost:5173>。詳細說明見 [`frontend/DEVELOPER.md`](./frontend/DEVELOPER.md)。

## 測試

```bash
dotnet test backend.Tests          # 後端
cd frontend
npm run type-check && npx eslint . && npx vitest run
npm run test:e2e                   # 真實瀏覽器 + 真實後端
```

E2E（`frontend/e2e/`）會自動啟動一個用完即丟的本機 Postgres、套用全部 migration、以開發用假登入啟動後端，再用瀏覽器操作；**不會連到 `.env` 裡的資料庫**。本機使用已安裝的 Microsoft Edge，不需要 Docker。每次 push 由 GitHub Actions（`.github/workflows/ci.yml`）執行同一組測試。

## 部署注意

- 有新 migration 時，資料庫與後端要一起更新：先在 `backend/` 執行 `dotnet ef database update`，再推送程式碼。
- `GET /healthz` 不碰資料庫，給健康檢查與保持喚醒用；不要用會查資料庫的網址當喚醒網址，否則 Neon 無法休眠、會用掉免費運算時數。
- 後端與資料庫放在同一個區域，每次查詢才不會跨區往返。
