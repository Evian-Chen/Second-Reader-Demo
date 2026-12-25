# Second Reader 實作計劃

> 只記錄目前狀況與還沒做的事。已完成的 Phase 1–12 與當時的設計紀錄在 git 歷史：`git show 223181f:IMPLEMENTATION_PLAN.md`。

## 目前狀況（2026-12-25）

| 部分 | 平台 | 位置 |
|---|---|---|
| 前端 | Vercel，<https://second-reader-demo.vercel.app> | 全球 CDN |
| 後端 | Render（Docker），<https://second-reader-3tku.onrender.com> | 新加坡 |
| 資料庫 | Neon（Postgres 18） | AWS 新加坡 |
| 登入 | Clerk（Development instance） | — |

- 推上 `main` 會自動部署，新的 migration 由後端啟動時自動套用；GitHub Actions 跑後端、前端、E2E 測試。
- 環境變數：`DATABASE_URL`（直連）、`DATABASE_URL_POOL`（連線池）。

---

## 前端快取（已實作，尚未上線量測）

使用 `@tanstack/vue-query`，先顯示上次的資料，同時在背景更新。程式在 `frontend/src/queries/`：

| 檔案 | 內容 |
|---|---|
| `options.ts` | 每種資料怎麼抓、多久算過期（示範模式的資料也在這裡） |
| `changes.ts` | 每種操作後要更新哪些資料；新增會修改資料的功能時，呼叫對應的 `changed.*` |
| `client.ts` | 全域設定；登入、登出、換帳號時清空快取 |
| `prefetch.ts` | 滑鼠停在卡片上（手機為按下時）預先抓資料 |

- 列表與搜尋 30 秒內不重抓；他人公開資料、收藏的書 1 分鐘；書籍詳情、排隊、購物車、訂單、通知 5 秒（只用來合併重複請求與預先載入）。
- 購買與排隊按鈕要等最新狀態回來才能按；被別人搶先時，後端仍會擋下並更新畫面。
- 快取只在記憶體，重新整理頁面就會重抓。
- `/assets/*` 長期快取；`index.html` 每次確認，部署後才拿得到新版。

---

## 下一步：再減少延遲

**1. 上線後量測**
- [ ] 以相同網路、相同操作比較上線前後，並同時量一個無關網站作對照，排除當下網路的影響。
- [ ] 確認 `/assets/*` 回應 `max-age=31536000, immutable`。

**2. 減少請求數**
- [ ] 書籍詳情 API 直接回傳 `savedByMe`、`inMyCart`、`waitingCount`、`inMyQueue`。目前登入後第一次開書仍需要詳情、排隊、購物車、收藏清單等請求；目標是資料請求不超過 2 個。

**3. 移除跨網域預檢（先量測再決定）**
- [ ] 前後端不同網域，帶 token 的請求要先送 `OPTIONS`。由 Vercel 把 `/api/*` 轉送到 Render，瀏覽器視為同一網域，就不需要這一趟。
- [ ] 代價是每個請求多經過一站，先在預覽環境比較，有變快才採用。
- [ ] 採用時 API 回應一律加 `Cache-Control: private, no-store`，避免個人資料被 CDN 快取。

**不建議先做：後端快取（記憶體或 Redis）**。使用者等的主要是網路往返，不是資料庫；書籍狀態變動頻繁，快取容易顯示已被預約的書。等量到資料庫變慢時再評估。

---

## 其他待辦

- [ ] 用真實 Google 帳號在線上走一次登入後的操作（按讚、留言、購物車、下單）。
- [ ] 確認無誤後，移除舊的 Render 服務、舊的 Neon project，以及 `.env` 的 `OLD_*`。
- [ ] 正式對外開放前，將 Clerk 換成 Production instance。
- [ ] 英文介面文案整體校稿。

## 暫不做

- **定時呼叫 `/healthz` 保持後端喚醒**：Render 免費方案閒置 15 分鐘會休眠，之後第一個請求約需等 1 分鐘。上面的快取無法改善這段等待。
- **`GoogleBooks__ApiKey`**：沒有金鑰時，以 ISBN 或關鍵字向 Google Books 查書常會失敗；手動輸入書名、作者與 ISBN 上架不受影響。

## 待決定

- 書況照片 / 頭像是否納入範圍。
- 通知是否需要即時推送，或維持現狀。
