# Second Reader 實作計劃

> 依據：`PROJECT_REVIEW.md` + 設計問題與缺漏的回覆。各 Phase 皆已實作並上線，現況見下一節。
> 實作完成後：刪除 `PROJECT_REVIEW.md`。
> 技術前提：Clerk 登入（含 Google）、Postgres（Neon 免費方案）、純線下交易媒合（不處理金流）、購物車保留 24 小時、前後端分離、只寫 unit test、OCR 與部署最後再談。

---

## 目前狀況（2026-12-25）

Phase 1–12 全部完成並上線。下方各 Phase 是當時的紀錄，其中「尚未驗證 / 尚未套用到 Neon」等文字以本節為準。

**部署**

| 部分 | 平台 | 位置 |
|---|---|---|
| 前端 | Vercel，<https://second-reader-demo.vercel.app> | 全球 CDN |
| 後端 | Render（Docker），<https://second-reader-3tku.onrender.com> | 新加坡 |
| 資料庫 | Neon（Postgres 18） | AWS 新加坡 `ap-southeast-1` |
| 登入 | Clerk（目前是 Development instance） | — |

- 推上 `main` 會自動部署；GitHub Actions 同時跑後端、前端、E2E。
- 新的 migration 由後端啟動時自動套用。
- 環境變數：`DATABASE_URL`（直連）、`DATABASE_URL_POOL`（連線池）；本機 `.env` 的 `OLD_*` 是舊的美國資料庫，程式不會讀取。

**搬遷到新加坡**：舊資料庫（美國 Ohio）的 19 張表全部複製，逐表比對筆數與內容雜湊皆一致。公開 API 從台灣量測的中位數由 174–243 ms 降為 88–136 ms。

**驗證狀態**

| 項目 | 結果 |
|---|---|
| 後端測試 / 前端測試 / E2E（本機） | 278 / 80 / 20 全部通過 |
| 線上：公開 API、訪客頁面、CORS、需登入頁面導向 | 通過 |
| 線上：Google 登入後的操作（按讚、留言、購物車、下單等） | **尚未在新加坡環境測試** |

**待辦**
- [ ] 用真實 Google 帳號在線上走一次登入後的操作。
- [ ] 確認無誤後，移除舊的 Render 服務與 Neon project，以及 `.env` 的 `OLD_*`。
- [ ] 設定 `GoogleBooks__ApiKey`（選填；沒有金鑰時查書常失敗）。
- [ ] 正式對外開放前，將 Clerk 換成 Production instance。
- [ ] 待決定：書況照片 / 頭像、即時推送通知。

---

## Phase 1：清理與基準（小，先做）

- [x] 刪除 `Program.cs` 中註解掉的 OCR 測試碼、未使用 `using`；移除重複 CORS 設定（合併為單一 policy，origins 從設定檔讀）。
- [x] 刪除 `CommentRepository.cs` 底部 Instagram JSON 註解（含個資）。git 歷史不清理。
- [x] 刪除 Vite 範本殘留：`HomeView.vue`、`WelcomeItem.vue`、`components/icons/Icon*.vue`、`assets/logo.svg`（確認未被引用後）；`TheNavbar.vue` 移到 `components/layout/`。
- [x] 刪除 `backend/test_images/`（及 csproj 的複製設定）；`tessdata` 保留（OCR 之後仍要用），但考慮改用 Git LFS 或下載腳本（OCR 階段再決定）。
- [x] 移除根目錄 `package-lock.json`、把 `.DS_Store` 確認已被 `.gitignore`。
- [x] 移除 `SqlServer` 等未使用套件（`Clerk.BackendAPI` 於 Phase 4 移除）。
- [x] 前端 UI 庫統一：**保留 PrimeVue 與 vue3-toastify，移除 Element Plus**。
  - 已盤點的使用處：`main.ts`（全域註冊）、`BookUploadModal.vue`、`OrdersView.vue`、`UserProfileView.vue`、`CartView.vue`、`PostDetailView.vue`、`PostsView.vue`、`BookDetailView.vue`（共 8 個檔案）。
  - 訊息提示（`ElMessage`）改用 `vue3-toastify`；表單、按鈕、對話框、表格等元件改用 PrimeVue 對應元件。
  - PrimeVue 沒有對應元件的，先用簡單的原生 HTML / 暫代元件，並以 `TODO(ui)` 註解標記，待之後指示再調整。（實際上全部只用到 `ElMessage`，已全數換成 `notify`；沒有需要暫代的元件。）
  - 完成後 `npm uninstall element-plus`，確認 `vue-tsc` 與 build 通過。
- [x] `README.md` 轉 UTF-8、更新技術棧（PostgreSQL）、移除過時 OCR 測試說明。
- [x] 拼字/命名修正（一次完成）：`IMeOrderReporitory`→`IMeOrderRepository`、`UserBookListinDetailDto`→`UserBookListingDetailDto`、`createReadingPostDto`→`CreateReadingPostDto`、`LikePosyById`→`LikePostById`、`Philisophy`→`Philosophy`（Enum 值改名需在 migration 前完成）、（`UserController` 路由衝突留到 Phase 2。）

---

> Phase 1 完成（後端 `dotnet build` 與前端 `type-check` / `build` 皆通過）。

---

## Phase 2：錯誤處理與 API 語意（可直接修）

**例外模型**：新增 `AppException` 家族，由 middleware 對應狀態碼，並帶**穩定的錯誤碼**（前端翻譯用）：

| 例外 | HTTP | 用途 |
|---|---|---|
| `NotFoundException` | 404 | 找不到資源 |
| `ConflictException` | 409 | 狀態衝突、重複、並發失敗 |
| `ForbiddenException` | 403 | 非擁有者 |
| `BadRequestException` / ModelState | 400 | 參數錯誤 |
| `UnauthorizedAccessException` | 401 | 未登入 |
| 其餘未預期 | 500 | 記錄 log，回通用 `ApiErrorResponse`（修掉目前「吞掉例外回空 200」） |

- [x] 改寫 `ApiExceptionMiddleware`；`InvalidOperationException` 不再一律當 409，全面改丟明確例外類型。
- [x] `ApiErrorResponse.Code` 改為穩定常數（如 `CART_ITEM_RESERVED`、`WAITLIST_ALREADY_WAITING`），集中於 `ErrorCodes`，前端 i18n 對照翻譯。
- [x] 修所有 Controller 回傳語意（逐一檢視）：
  - 列表一律回 200 + 空陣列（不再用 404 表示「沒有資料」）：books、posts、notifications、orders、sales、reading-posts search。
  - `MeController.UnfollowByUserId`：路由參數名稱修正（`{accountId}`）。
  - `DeleteBookById` 找不到應 404（現在 400）；`DeletePost` / `UpdatePost` 找不到 404（現在可能 NRE）；「非作者 403」屬於授權，留到 Phase 4。
  - `read-all` 改為 `POST`（會改資料不應用 GET）；`/books/search` 改為 `GET`。
  - `SavePostById` / `SaveBookById` 的 201、重複收藏的處理（冪等或 409）統一。
  - `UserController` 的 `api/{accountId}` 改為 `api/users/{accountId}`（避免吃掉其他路由 / 帳號叫 `books`）。前端 service 同步修改。
- [x] 找出並修 NRE：`CommentRepository.CreateCommentAsync` 的 `rootComment.Author` 未 Include、`Update/Delete` 的 `updated!`、`GoogleBookService` 的 `GetProperty` 缺欄位等。
- [x] 後端統一 UTC 時間；`ReadingPost.UpdatedAt` 改伺服器設定（不再信任客戶端）。

---

> Phase 2 完成。實作補充：
> - 例外類別在 `backend/Exceptions/`（`AppException` 家族、`ErrorCodes`）；另加 `ExternalServiceException`（502，Google Books 失敗）。
> - 所有 `ModelState.IsValid` 的死碼（`[ApiController]` 已自動處理）已移除；列表端點一律回 200 + 空陣列。
> - 另修：留言回覆列表原本會連主留言一起回傳；回覆須與父留言同一貼文；軟刪除留言不回傳內容；按讚後回傳貼文會 NRE（缺 `Include(AppUser)`）；`ReadAll` 通知改為非同步查詢；追蹤自己 / 未建立個人資料的追蹤會 NRE 改為 409；結帳缺少付款/收貨方式改回 400。
> - 前端同步：`api/users/...` 路由、`GET /api/books/search`、`POST .../read-all`、`ErrorResponseDTO` 改為 `{ error, code, errors? }`。
> - 尚未處理（留給後續 Phase）：擁有者 403 檢查、通知內容多語系（Phase 8）、各 DTO 長度驗證（Phase 11）。

---

## Phase 3：資料模型與 Migrations（所有 schema 變更集中一次）

目前沒有任何 migration，因此**不需要資料搬遷**，把下列變更全部做完後再產生 `InitialCreate`。

- [x] `AppUser`：`ClerkUserId` 加**唯一索引**（修使用者重複建立）；Email 取自 Clerk。
- [x] `ReadingPost`：新增 `AuthorId`（FK → AppUser）、`BookId`（nullable，FK → `Book` 書目，不是 `UserBook`）；`Title` 長度限制。
- [x] 新增 `PostLike(UserId, PostId)` 複合主鍵（無 status 欄位）；按讚＝新增、取消＝硬刪除該列；`ReadingPost.Likes` 保留為計數，並在同一交易內更新。
- [x] `UserBook`：加並發權杖（Postgres 使用 `xmin` 系統欄位，EF Core `IsRowVersion()` 對應 `uint`）。
- [x] `CartItem`：`UserBookId` 加**唯一索引**（同一本書同時只能在一個購物車）；`ExpiredAt` 預設 = 建立時間 + 24 小時（由設定值決定）。
- [x] **（改到 Phase 8 一起做，會是第二個 migration）** `Notification`：移除 `Title`、`Content`；新增 `ParamsJson`（`bookTitle`、`actorAccountId`、`orderId`、`orderItemId`、`postId`、`commentId` 等）；保留 `ReceiverAccountId` / `ActorAccountId`，並考慮改用 FK（Guid）。
- [x] `Order.OrderStatus`：刪除 `Paid`、`Shipping`，只保留 `PendingSellerConfirm / Completed / Canceled`，並讓其隨 OrderItem 狀態**確實更新**（目前從不更新）。
- [x] `Comment`：`Content` 長度限制、`Author` FK 一致；新增 `PostId` 索引。
- [x] `Book`：`Title` 50 → 200；`BookCategory` 上架時需由使用者選擇或預設 `Undefined` 的呈現規則。
- [x] 常用查詢索引（`UserBook(UserBookStatus)`、`Waitlist(UserBookId, Status, CreatedAt)`、`Notification(ReceiverAccountId, UnRead)`）。
- [x] 建立 Neon 專案、設定連線字串（user-secrets / 環境變數；`appsettings.*.json` 只留空範本）、執行 `dotnet ef migrations add InitialCreate` 並在 Neon 實測。
- [x] 提供開發用 seed（少量書籍 / 使用者 / 貼文），讓前端可不靠 Demo 假資料。

---

> Phase 3 完成（已套用到 Neon）。實作補充：
> - 連線：`.env`（repo 根目錄，已被 git 忽略）的 `DATABASE_URL`（直連，migration 用）與 `DATABASE_URL_POOLED`（連線池，執行時用）；`Util/DatabaseUrl.cs` 把 `postgresql://` 網址轉成 Npgsql 連線字串，`Util/EnvFile.cs` 負責載入 `.env`，`Data/DesignTimeDbContextFactory.cs` 給 `dotnet ef` 使用。也可用 `ConnectionStrings:DefaultConnection`（user-secrets）覆蓋。
> - `UserBook.Version` 使用 `IsRowVersion()`（Postgres xmin）；migration 檔裡會看到 `xmin` 欄位定義，但產生的 SQL 不會建立該欄位（已用 `migrations script` 確認）。
> - 額外加入：`Cart.UserId` 唯一（每人一個購物車）、`Waitlist(UserBookId, WaiterId)` 唯一、`CartItem.UserBookId` 唯一（取代原本 `(CartId, UserBookId)`）、`Book.ISBN` 唯一、貼文 / 留言 / 追蹤的 FK 與刪除行為。
> - `Notification` 的重構（移除 `Title` / `Content`、加 `ParamsJson`）移到 Phase 8，因為它牽動所有通知建立程式碼與前端翻譯，拆開做比較安全。
> - 順手：重新排隊時重置 `CreatedAt`（排到隊尾）並避免唯一索引衝突；上傳書籍不再信任客戶端的 `CreatedAt`；購物車保留時間常數改為 24 小時。
> - Seed：`Seed:Enabled=true`（僅 Development，且資料庫沒有任何使用者時）會建立 alice / bob / carol 三位使用者、6 本書、3 篇貼文、2 則留言；Dev auth 用 `Bearer user_dev_001`、`002`、`003` 登入。

---

## Phase 4：登入與權限

**Clerk 整合**
- [x] 前端：安裝 Clerk 的 Vue SDK（實作時查最新套件名稱與用法，如 `@clerk/vue`），新增登入 / 登出 UI，Axios interceptor 改為從 Clerk 取得 session token（取代 `localStorage` 貼 token）。
- [x] 後端：Clerk 預設的 session token 不含 email。做法：在 Clerk Dashboard 自訂 session token claims 加入 `email`，後端直接讀 claim；移除未使用的 `Clerk.BackendAPI` 套件。
- [x] 改寫 `UserProvisioningMiddleware`：讀 `email` claim；`AccountId` 由伺服器產生唯一隨機字串（碰撞重試）；以 `ClerkUserId` 唯一索引 + 捕捉唯一衝突處理並發首次請求。
- [x] Email 變更同步策略（登入時若 claim 不同則更新）。
- [x] `DevAuthHandler`：僅在 `IsDevelopment()` **且** `Auth:UseDevFakeAuth=true` 時註冊，否則啟動時拋錯；README 寫明。
- [x] 前端 `isDemoMode`：保留作為離線預覽，但預設改為 false；正式流程不再受其影響。
- [x] 路由守衛與 401 處理：token 過期自動登出 / 導向登入。

**授權（擁有者檢查）**
- [x] 書籍編輯/刪除：僅擁有者；且編輯**不得直接寫入 `UserBookStatus`**，狀態只能經由狀態機動作（上架、下架）改變。
- [x] 貼文編輯/刪除：僅作者。
- [x] 訂單 / 訂單項目讀取：僅買家（買家訂單）或賣家（銷售端 API 已檢查）。
- [x] 通知單筆讀取：僅收件人（確認現況）。
- [x] **（CommentCount 計數部分移到 Phase 7 與貼文一起處理）** 留言刪除：作者（現況已有）+ 更新 `CommentCount` / `ChildCommentCount`。

---

> Phase 4 程式完成（後端 build、前端 type-check / build 通過；**Clerk 實際登入流程尚未用真實 token 驗證**，需要你完成下面的 Clerk 設定後一起測）。實作補充：
> - **AccountId 規則**（已與你確認）：系統先產生隨機小寫英數字串；第一次設定個人資料時可選擇改成自己的（小寫英數、底線、點，3–30 字，唯一，不可用保留字如 `search`、`me`、`system`），**改了或沒改，設定完成後一律鎖定**（之後更改回 409 `ACCOUNT_ID_LOCKED`）。第一次改名時，通知、留言作者、追蹤、訂單賣家快照等以 AccountId 字串關聯的欄位會在同一交易中一併轉移。
> - **Email**：只來自 Clerk session token 的 `email` claim，不再接受客戶端傳入（`UpdateUserDto` 已移除 `Email`）；claim 變動時同步；若 claim 缺少則使用佔位 email（`<clerkId>@no-email.invalid`）。
> - **JWT 驗證**：Issuer 設定移到 `appsettings.json`（`Clerk:Issuer`）；額外檢查 `azp` 必須在 `Clerk:AuthorizedParties`（預設沿用 `Cors:AllowedOrigins`）；`Auth:UseDevFakeAuth=true` 在非 Development 環境會直接拒絕啟動（已驗證）。
> - **授權**：書籍編輯 / 刪除限擁有者（403 `BOOK_NOT_OWNER`），且賣家只能在草稿 / 上架 / 下架間切換，被預約 / 交易中 / 已完成的書不可編輯或刪除（完整的下架連動處理留給 Phase 5）；貼文編輯 / 刪除限作者（403 `POST_NOT_OWNER`）；訂單只有買家本人能看，訂單項目只有買家或賣家能看（其他人一律 404）；價格限制 0–1,000,000。
> - **修正**：模型驗證錯誤原本被 MVC 預設格式蓋掉，現在統一回 `{ error, code, errors }`。
> - **前端**：`VITE_AUTH_MODE=clerk`（預設）使用 Clerk 的 `<SignIn />`（Google 登入在 Clerk Dashboard 開啟）；`VITE_AUTH_MODE=dev` 為本機貼 token 假登入（`.env.development` 目前預設 dev，且 `VITE_DEMO_MODE=false`、API 指向 `http://localhost:5078`）。第一次登入沒有個人資料時會自動跳出設定視窗（可選擇是否更改帳號）；401 會自動登出並回登入頁。
> - 資料庫裡有一個測試帳號 `newbie_01`（驗證首次設定流程時建立），可忽略或手動刪除。

**待辦：Clerk 實際登入驗證（之後再測）**
- [x] 用 `Auth__UseDevFakeAuth=false` 啟動後端、`VITE_AUTH_MODE=clerk` 啟動前端，真實登入一次，確認後端收到 token（`sub`、`email` claim）、`UserProvisioningMiddleware` 正確建立使用者、`azp` 檢查通過、首次個人資料設定流程可用。
- 前置條件：Clerk Dashboard 已完成 publishable key、session token 加 `email` claim、啟用 Google；`Clerk:Issuer` 與 Frontend API URL 一致；本機需 .NET 10 SDK（已安裝）且網路可連 Neon 的 5432 埠（2026-12-03 測試時 5432 逾時，可能被目前網路 / VPN 擋住）。

---

## Phase 5：狀態機與並發控制

**5-1 狀態機**
- [x] 把 `UserBookStatus` / `OrderItemStatus` / `OrderStatus` / `WaitlistStatus` 的合法轉換集中到 `Domain/StateMachines`（純函式，易於 unit test），所有 Repository 透過它轉換並在非法轉換時丟 `ConflictException`。
- [x] **（移到 Phase 7B 一起做，需要新 migration）** 賣家「接受」時同交易寫入 `ContactGrant`（見 Phase 7B 聯絡方式規則）。`MeSalesRepository.AcceptSaleItemByIdAsync` 已留 `TODO(Phase 7B)`。
- [x] 補缺漏檢查：`Reject` 需驗證 `Pending`；`Accept` / `Complete` 驗證；買家確認收貨驗證；已結束（完成 / 取消）的訂單不可再操作。

**5-2 並發（條件式 UPDATE + `UserBook` 並發權杖）**
- [x] 加入購物車：改為條件式 `UPDATE UserBook SET Status=Reserved WHERE Id=@id AND Status=Listed`（`ExecuteUpdateAsync`），受影響筆數 0 → `ConflictException`；`CartItem.UserBookId` 唯一索引為最後防線，捕捉唯一衝突轉 409。
- [x] 結帳：整個流程放在單一交易；對每個 CartItem 用條件式更新 `Reserved → WaitForConfirmation`，任何一筆失敗整筆回滾；結帳時重新驗證 `ExpiredAt`、書仍為 `Reserved`、付款/收貨方式；缺少 `BookMethodsPair` key 回 400。（價格由伺服器在結帳當下取快照，客戶端不送價格，所以沒有「價格不符」情境。）
- [x] 排隊遞補（賣家拒絕、買家移除、清空購物車）：集中在 `IMeCartRepository.PromoteNextWaiterAsync`，在交易內條件式更新，只會有一個遞補者成功（Phase 6 的 `ReleaseOrPromoteAsync` 以它為基礎，加入「無人排隊 → 回 Listed」與過期處理）。
- [x] `UserBook` 的 xmin 並發權杖：`DbUpdateConcurrencyException` → 409（`ApiExceptionMiddleware` 已處理）；賣家編輯書籍時若同時被加入購物車會得到 409。有限次重試未做（目前直接回 409 讓前端重試）。
- [x] 建立使用者首次並發（`ClerkUserId` 唯一索引，已在 Phase 3）。
- [x] 按讚新增/取消的並發由 `PostLike` 複合主鍵保證冪等（Phase 7 一起做）。
- [x] **unit test 的限制**：真正的並發競爭無法用 InMemory/SQLite 可靠重現；狀態機本身已有 unit test（`backend.Tests`），「條件式更新影響筆數為 0 時回 409」的資料層測試留到 Phase 9。

---

> Phase 5 程式完成（後端 `dotnet build` 通過、`backend.Tests` 23 個狀態機測試通過；**尚未對真實資料庫跑過**——測試當下連不上 Neon 的 5432 埠，條件式更新、交易與 `INSERT ... ON CONFLICT` 的實際行為需要在能連線時驗證）。實作補充：
> - 狀態機在 `backend/Domain/StateMachines/`（`StateMachineBase` + 4 個狀態機）；同狀態轉換視為 no-op 合法。資料庫端的條件式轉換與交易輔助在 `backend/Data/StateTransitions.cs`（`TransitionUserBookAsync`、`TransitionOrderItemAsync`、`RefreshOrderStatusAsync`、`RunInTransactionAsync`）。
> - **訂單狀態改為由項目推導**：所有項目都結束且至少一個完成 → `Completed`；全部被拒絕 → `Canceled`；否則 `PendingSellerConfirm`。原本買家確認收貨時 `Order.OrderItems` 沒載入，導致訂單會被誤標成 `Completed`，拒絕時也從不會變 `Canceled`，都已修正。混合「部分完成、部分被拒絕」視為 `Completed`。
> - **巢狀交易修正**：賣家拒絕且有人排隊時，原本會在交易內再開一個交易（Npgsql 不支援）而 500；現在 `RunInTransactionAsync` 偵測到已有交易就直接加入。
> - 購物車：`GetOrCreateCartAsync` 用 `INSERT ... ON CONFLICT DO NOTHING` 建立購物車；加入購物車先檢查是否已在自己的購物車（冪等），再檢查狀態；`DeleteAllCartAsync` 原本回傳 DTO 會因 `Book` 沒載入而出錯，已修正。
> - 排隊：`AddOrRemoveWaitlistAsync` 加入時捕捉 `(UserBookId, WaiterId)` 唯一衝突轉 409；取消排隊只允許 `Waiting → Canceled`（已取消則冪等、已遞補到購物車則 409 `WAITLIST_INVALID_STATUS`）；`RemoveWaitlistAsync` 只處理仍在 `Waiting` 的人，不再對已取消 / 已遞補的人重複通知。
> - 順手修正：書被下架時「排隊已取消」通知原本寄給**賣家**，現在寄給被取消排隊的人。
> - 新增錯誤碼：`ORDER_INVALID_STATUS`、`BOOK_STATUS_CHANGED`、`WAITLIST_INVALID_STATUS`。
> - **排隊規則（已與你確認並修正）**：只有書被別人預約（`Reserved` / `WaitForConfirmation`）時才能排隊；`Listed` 沒人預約時排隊回 409 `WAITLIST_BOOK_AVAILABLE`（應直接加入購物車）；草稿 / 下架 / 交易中 / 已完成回 409 `WAITLIST_BOOK_NOT_LISTED`。已在排隊的人隨時可取消。前端 `BookDetailView` 的排隊按鈕條件同步調整，並修掉排隊人數標籤永遠顯示的小錯誤（少了 `.value`）。

---

## Phase 6：購物車過期 Worker（列點修正）

目前問題 → 修正：

1. [x] 沒有排隊者時直接 `continue` → 過期項目**永遠不釋放**。 ➜ 無排隊者：移除 CartItem、`UserBook` 改回 `Listed`、通知原買家「已逾期」。
2. [x] `continue` 跳過 `SaveChanges/Commit`，且整批一個交易，單筆失敗拖累全部。 ➜ **每個過期項目各自一個交易**，失敗只記 log 並跳過。
3. [x] 通知順序與 `AddItemToCart` 在同一個 DbContext 內互相依賴，易出錯。 ➜ 抽出共用的 `ReleaseOrPromoteAsync(userBookId)`，被 worker、購物車移除、清空購物車、賣家拒絕共用，行為一致。
4. [x] 取下一位排隊者時需過濾 `Waiting`（`DeleteAllCartAsync` 也漏了），並按 `CreatedAt` 排序。
5. [x] 遞補者獲得**新的 24 小時**期限；若遞補者也過期，繼續往下遞補；沒有人時回到 `Listed`。
6. [x] `ExpiredTime` 常數（錯用「秒」）改為 `CartOptions.ReservationDuration`（設定檔，預設 24 小時）。
7. [x] 過期且被遞補的原買家，其排隊紀錄（如果他是排隊來的）標記為 `Canceled`，**可以立即重新排隊**（已與你確認）。
8. [x] `PeriodicTimer` 需 `using` 釋放；執行間隔改為設定值（預設 10 分鐘，可調）。
9. [x] 用注入的 `TimeProvider` 取時間，便於 unit test。
10. [x] 加 `Cart:EnableExpiryWorker` 開關（預設關），完成測試後再開。

---

> Phase 6 程式完成（後端 `dotnet build` 通過、`backend.Tests` 共 26 個測試通過；**worker 與各流程尚未對真實資料庫跑過**，且 worker 預設關閉）。實作補充：
> - 設定在 `appsettings.json` 的 `Cart` 區段（`CartOptions`）：`ReservationDuration`（`"1.00:00:00"`＝1 天；注意 `"24:00:00"` 會被解析成 24 **天**）、`ExpiryCheckInterval`、`EnableExpiryWorker`、`ExpiryBatchSize`（每輪最多處理筆數，預設 200）。
> - `ICartExpiryService` / `CartExpiryService.ProcessExpiredAsync` 負責實際邏輯（每筆逾期項目：交易內重新確認仍逾期且書仍是 `Reserved` → `ReleaseOrPromoteAsync` → 通知原買家）；`CartReservationCleanUpWorker` 只負責定時呼叫，且只有 `EnableExpiryWorker=true` 才會註冊。要開啟請設 `Cart__EnableExpiryWorker=true`。
> - `IMeCartRepository.ReleaseOrPromoteAsync` 取代 Phase 5 的 `PromoteNextWaiterAsync`（改為私有）：若書還在購物車就先釋放（轉回 `Listed`、結束持有人的 `Accepted` 排隊紀錄），書在 `Listed` 時有人排隊就遞補，否則維持 `Listed`。買家移除、清空購物車、逾期、賣家拒絕都走它。
> - 逾期通知文字改為中性的「已自動釋出」（原本寫「已遞補給下一位」，但沒人排隊時不成立）；通知內容的多語系重構仍在 Phase 8。
> - 與買家結帳同時發生的競爭：worker 與結帳都用條件式 `Reserved → …` 更新，後到的一方得到 409（worker 只記 log 跳過）。
> - 測試：`CartOptionsTests`（預設值、設定綁定、出貨的 `appsettings.json` 維持 worker 關閉與 1 天保留）。worker 與遞補流程的資料層測試留到 Phase 9（需 SQLite in-memory 與 `FakeTimeProvider`）。

---

## Phase 7：貼文、按讚、書籍關聯（後端完成，前端 UI 留 Phase 10）

- [x] 按讚改為 `PUT /api/reading-posts/{id}/like`、`DELETE /api/reading-posts/{id}/like`（需登入、冪等）；回傳最新貼文（含 `likes`、`likedByMe`）。以 `PostLike` 複合主鍵 `(UserId, PostId)` 為冪等保證：`INSERT ... ON CONFLICT DO NOTHING` 實際新增了一列才 `Likes + 1`（同一交易，資料庫端原子更新）；取消時刪到列才 `Likes - 1`（不會低於 0）。
- [x] `ReadingPostDto` 增加 `likedByMe`、`bookId`、`book`（id、title、author、isbn）、`createdAt`。（`savedByMe`、「目前是否有上架」**未做**，見下方留待項目。）
- [x] `CreateReadingPostDto` 增加可選 `BookId`（書目不存在回 404 `BOOK_NOT_FOUND`）；欄位驗證：標題 1–200、內容 1–20000、評分 1–5；更新是全覆蓋，沒帶 `BookId` 代表移除關聯。時間一律由伺服器決定。
- [x] 書目 API：`GET /api/books/catalog?keyword=&limit=`（本站 `Book`，書名 / 作者 / ISBN，不分大小寫，預設 20、上限 50）；`POST /api/books/catalog`（需登入，body `{ "isbn": "..." }`：本站沒有就向 Google Books 查並建立，冪等，並發時唯一索引衝突會改讀既有那筆）。
- [x] 新增 `GET /api/reading-posts/book/{bookId}`：提到某本書的貼文。
- [x] 貼文列表 / 個人貼文 / 搜尋 / 詳情都改用 `AsNoTracking` + `Select` 投影，`likedByMe` 以子查詢計算（無 N+1）；全部分頁（`pageNum` 預設 1、`pageSize` 預設 50、上限 100），排序 `CreatedAt desc, Id`（穩定）。
- [x] 貼文搜尋涵蓋標題、內容與書名，不分大小寫（`ILike`，跳脫 `%` `_` `\`）。
- [x] 留言：主留言列表分頁；留言數 / 回覆數改為資料庫端原子增減；刪除留言（軟刪除）時 `CommentCount` 與主留言 `ChildCommentCount` 會減少，重複刪除不會重複扣（條件式更新）；軟刪除留言內容仍不回傳。
- [x] 順手修正：收藏貼文列表原本沒載入 `AppUser`，`ToReadingPostDto` 會 NRE → 補上 `Include`。
- [x] `savedByMe`（Phase 10）、Google Books 關鍵字搜尋（Phase 12）已完成；「關聯書目目前是否有上架」旗標仍未做，畫面目前不需要。
- [x] 前端：發文 Modal 新增「搜尋並選擇書籍」欄位、貼文「查看書籍」（歸在 UI 工作線，見 Phase 10）。目前前端只做了最小調整：`likePost(postId, delta)` 內部改成 PUT / DELETE、`ReadingPostDto` 型別補上選填欄位。

> 實作補充：`LikePostDto` 已刪除；`GET /api/reading-posts` 預設只回 50 筆；`PostsView` 已做無限捲動（每頁 20 筆，IntersectionObserver，以 id 去重，按讚就地更新不重載；頁面上方的搜尋框仍只過濾已載入的貼文，改接後端搜尋 API 待 Phase 10）。同樣只通過編譯與既有 26 個單元測試，**未對真實資料庫執行**（`ON CONFLICT`、投影子查詢、ILike 需實跑確認）；資料層測試留到 Phase 9。

---

## Phase 7B：全站搜尋（貼文 / 書籍 / 使用者）與使用者公開資料

**需求（已確認，尚未實作）**：使用者在搜尋框輸入一個字串（例如 `ABC`），系統同時查出三類結果，前端以**三個 Tab** 呈現：

| Tab | 比對規則 | 結果內容 |
| --- | --- | --- |
| 貼文 | 標題或內文含 `ABC`（Phase 7 的貼文搜尋已涵蓋；是否連書名一起比對沿用現狀） | 與貼文列表相同的卡片 |
| 書籍 | 書目 `Book.Title` 含 `ABC` | 書名、作者、ISBN、目前上架數量（點擊導向以 ISBN 篩選的上架列表；沒人上架就顯示「目前無人上架」） |
| 使用者 | `AccountId` **或** 顯示名稱含 `ABC` | 顯示名稱、`@accountId`、簡介、追蹤者數 |

共通規則：substring、不分大小寫（`ILike`，跳脫 `%` `_` `\`）、字串去除前後空白、空字串回空結果、長度上限 50、各自分頁（`pageNum/pageSize`）且排序穩定。

**後端 API 設計**（三個 Tab 各自一支，Tab 切換才載入，避免一次查三張表又各自分頁）
- 貼文：沿用 `GET /api/reading-posts/search?keyword=`（Phase 7 已完成）。
- 書籍：新增 `GET /api/books/catalog/search?q=&pageNum=&pageSize=`，回傳書目 + 目前 `Listed` 上架數（`UserBook` 以 `BookId` 分組計數，避免 N+1）。（Phase 7 已有 `GET /api/books/catalog?keyword=`，供發文選書，最多 50 筆、無分頁；這支是搜尋頁用的分頁版，可共用底層查詢。）
- 使用者：新增 `GET /api/users/search?q=&pageNum=&pageSize=`（下方細節）。
- 可選：`GET /api/search/summary?q=` 只回三類各自的**總數**，讓 Tab 標籤顯示「貼文 (12) 書籍 (3) 使用者 (5)」；沒有它 Tab 也能運作，列為加分項。

**資料量 / 效能備註**：`ILike '%x%'` 無法使用一般索引，資料量大時需要 `pg_trgm` GIN 索引（`Title`、`Content`、`AccountId`、`DisplayName`、`Book.Title`），Phase 3 之後以新 migration 加入；先以資料量小為前提，Phase 11 評估。

現況：後端與前端都**沒有**搜尋使用者的功能；個人頁 `UserProfileView` 已存在，且只有「貼文」「書籍」兩個分頁（收藏僅在 `/me` 底下，其他人看不到），可直接沿用。

**後端**
- [x] 新增 `GET /api/users/search?q=&pageNum=&pageSize=`（公開，不需登入）：
  - 以 `q` 比對 `AccountId` **或** `UserProfile.DisplayName`，substring、不分大小寫（`EF.Functions.ILike(x, '%' + escaped + '%')`；需跳脫 `%`、`_`、`\\`，避免使用者輸入萬用字元影響結果）。
  - `q` 去除前後空白；空字串回 200 + 空陣列；長度上限（例如 50）。
  - 排序：完全相符 > 前綴相符 > 其他；同級再依 `AccountId` 排序（穩定分頁）；預設每頁 20、上限 100。
  - 沒有建立個人資料（`UserProfile == null`）的使用者也可用 `AccountId` 搜到，顯示名稱為空（已確認）。
  - 回傳 `UserSearchResultDto`：`accountId`、`displayName`、`bio`、`followerCount`、`followingCount`、（登入時）`isFollowing`。**不回傳 email、Instagram / Threads 等聯絡資訊**。
  - 路由注意：`api/users/search` 為字面路由，需放在 `api/users/{accountId}` 之前或確認字面路由優先；同時規定 `AccountId` 不可為 `search`（保留字），在 Phase 4 的帳號驗證中加入保留字清單。
- [x] 公開資料範圍確認（不新增 API，只需確認並加測試）：他人可看 `GET /api/reading-posts/{accountId}`、`GET /api/books/{accountId}`（只回 `Listed`，Phase 11 已列）、追蹤者 / 追蹤中；收藏貼文 / 收藏書籍維持只有 `/api/me/saved/*`（本人才能存取）。
- [x] **聯絡方式可見性（Instagram / Threads）**：預設不公開；買賣成立後**雙方互相公開，且一旦成立過就永久保持**（之後訂單被取消、完成、書被下架都不會關閉）。
  - 「成立」定義：賣家**接受**某筆訂單項目（`OrderItemStatus.Accepted`）的當下。（買家只是結帳、賣家拒絕，都不算成立。如果你想改成「訂單完成才算」，只要改觸發點。）
  - 資料表：新增 `ContactGrant`（`UserAId`、`UserBId`、`CreatedAt`；兩者以 Guid 大小排序存成固定順序，`(UserAId, UserBId)` 複合主鍵 → 每對使用者只有一列、天然冪等）。**採用獨立資料表而非即時從訂單推算**，這樣永久性不會受訂單 / 書籍資料異動影響。此為 Phase 3 之後的新 migration（與 Phase 8 的通知 migration 可合併）。
  - 寫入時機：Phase 5 狀態機的「賣家接受」動作內，與狀態更新同一個交易，`INSERT ... ON CONFLICT DO NOTHING`。
  - 讀取規則：`GET /api/users/{accountId}`（`PublicUserDto`）只有在「本人」或「與對方有 `ContactGrant`」時才包含 `instagramAccount`、`threadsAccount`，否則這兩欄為 `null`（未登入一律 `null`）；**email 任何情況都不對他人公開**。
  - 訂單 / 銷售明細（`OrderItemDto`）也在雙方成立後附帶對方的聯絡方式，方便當下交易；多語系與 UI 顯示放 Phase 10。
  - 無解除機制（你要求永久）；使用者自己修改或清空聯絡欄位時，對方看到的是最新值（不做快照）。
- [x] 公開使用者資料 DTO 拆分：`PublicUserDto`（`accountId`、顯示名稱、簡介、追蹤數、建立時間、受上述規則控制的聯絡欄位）；`/api/me` 仍回完整 `UserDto`（含自己的 email）。

**前端**（UI 由你調整設計，我先做可用版本）
- [x] `secondReaderService`：`searchPosts(q, pageNum, pageSize)`、`searchBookCatalog(q, pageNum, pageSize)`、`searchUsers(q, pageNum, pageSize)`（可選 `getSearchSummary(q)`）。
- [x] 導覽列加入搜尋入口（輸入框或搜尋圖示），按 Enter 導向 `/search?q=...&tab=posts`。
- [x] 新頁面 `SearchView`（路由 `search`）：
  - 三個 Tab：**貼文 / 書籍 / 使用者**，預設貼文；Tab 與 `q` 同步在網址 query（`?q=ABC&tab=users`），重新整理與分享連結可還原；
  - 切到某個 Tab 才載入該類結果並快取（`q` 改變才清除）；每個 Tab 各自無限捲動（沿用 `PostsView` 的 IntersectionObserver 做法，可抽成 composable）；
  - 貼文結果沿用貼文卡片；書籍結果列出書名 / 作者 / 上架數，點擊導向上架列表（以 ISBN 篩選）；使用者結果整列點擊導向 `user/:accountId`；
  - 輸入 debounce（300ms）或僅在送出時查詢；每個 Tab 各自有載入中、無結果、錯誤狀態；
  - 舊的貼文頁搜尋框（目前只過濾已載入貼文）改為導向此頁或接後端搜尋。
- [x] 個人頁確認行為：看他人時只顯示「貼文」「書籍」；看自己時（`/me`）才有收藏分頁；未登入也能瀏覽他人個人頁。
- [x] i18n：搜尋框 placeholder、空狀態、錯誤訊息加入中英文語系檔（Phase 8）。
- [x] Demo 模式：`demoMocks` 加入少量使用者，且貼文 / 書籍 / 使用者三個 Tab 都能在前端本地過濾，讓離線預覽也能搜尋。

**測試（Phase 9）**
- [x] 三類搜尋共通：大小寫不敏感、substring、`%` / `_` 跳脫、空字串 / 超長、分頁穩定排序；書籍 Tab 的上架數只算 `Listed`。
- [x] 大小寫不敏感、substring 比對（帳號與顯示名稱）、`%` / `_` 跳脫、空字串 / 超長、排序與分頁、無個人資料的使用者、不洩漏 email；聯絡方式在「未登入 / 無關係 / 賣家接受後雙方 / 之後訂單取消或書下架仍可見 / 重複接受不重複寫入」各情境下的可見性；保留字帳號。

**實作狀態（程式已完成，尚未對真實資料庫跑過）**
- [x] 後端：`GET /api/users/search`、`GET /api/books/catalog/search`（書名，附 `ListedCount`）、`PublicUserDto`（`GET /api/users/{accountId}` 不再回 email；IG / Threads 僅本人或有 `ContactGrant` 才有值，否則 `null`；另帶 `isFollowing`）、`ContactGrant` model + DbContext 設定（複合主鍵、兩端 cascade、`UserAId < UserBId` check constraint）、賣家接受訂單時同交易 `INSERT ... ON CONFLICT DO NOTHING` 寫入授權。使用者搜尋排序：完全相符 > 前綴 > 其他，再依 `AccountId`；關鍵字上限 50（超過回 400）。
- [x] 前端：`SearchView`（`/search?q=&tab=posts|books|users`，三個 Tab 各自分頁 / 無限捲動、切到才載入並快取、關鍵字變了才清除）、導覽列搜尋框（Enter 導向）、`BooksView` 讀 `?keyword=`（書籍結果點擊後依書名篩選上架列表）、Demo 模式本地過濾、`getUserByAccountId` 改回傳 `PublicUserDto`。
- [x] 測試：`ContactGrantTests`（雙向排序一致）；其餘資料層測試留 Phase 9。
- [x] **Migration（待辦，等其他部分差不多再跑）**：新增 `ContactGrant` 資料表（含 check constraint `CK_ContactGrant_Ordered`）。**在 migration 套用到 Neon 之前，賣家「接受訂單」會因為資料表不存在而失敗**，請先套用再測接受流程。`backend/Migrations/` 仍被 `.gitignore` 且本機沒有檔案，產生 migration 前需先決定如何處理既有結構。建議把 Phase 8 的通知欄位變更一起併入同一個 migration。
- [x] 已於 Phase 10 處理（除 `pg_trgm`）：`OrderItemDto` / 銷售明細附帶對方聯絡方式（目前雙方成立後，從對方個人頁即可看到 IG / Threads）；`/api/search/summary`（各 Tab 總數）；導覽列搜尋框的行動版版面；`pg_trgm` 索引（Phase 11 評估）；`UserProfileView` 的追蹤狀態仍用既有 followings 查詢，尚未改用 `isFollowing`。

---

## Phase 8：通知重構與多語系（8A 通知 ✅、8B 全站多語系 ✅，程式完成、尚未實機驗證）

### 8A：通知重構（已完成，尚未對真實資料庫跑過）

**後端**
- [x] 通知只存「類型 + 參數」：`Notification` 移除 `Title`、`Content`，新增 `ParamsJson`（jsonb，camelCase 鍵）；`Util.Literals`（中文標題常數）已刪除。各類型的參數寫在 `MeNotificationRepository` 類別註解（例如 `OrderRequest`：`orderItemId`、`userBookId`、`bookTitle`、`buyerAccountId`）。
- [x] `NotificationDto`：`id`、`notificationType`、`actorAccountId`、`params`、`createdAt`、`readAt`、`unRead`（不再回 `title`、`content`、`receiverAccountId`）。`actorAccountId` 為真正的觸發者（買家 / 賣家 / 留言者），系統通知為 `System`。
- [x] 訂單項目通知帶 `orderItemId`（賣家被下單、買家確認收貨、賣家接受 / 拒絕 / 出貨）；留言通知帶 `postId` / `commentId`（回覆通知另帶 `rootCommentId`）。
- [x] 已讀：`GET /api/me/notification/{id}` **不再**改資料；新增 `POST /api/me/notification/{id}/read`（冪等，已讀的不會改寫 `ReadAt`）；`read-all` 改為單一條件式 UPDATE。通知列表上限 200 筆、排序穩定。
- [x] 通知情境核對：結帳（買家 1 則、賣家每本書 1 則）、賣家接受 / 拒絕 / 出貨、買家確認收貨（賣家收到）、排隊遞補 / 排隊取消 / 購物車逾期、貼文新留言、回覆留言、歡迎訊息（與建立使用者同一次 `SaveChanges`，第一次改 AccountId 時 `MeRepository` 會一併轉移通知的收件人）。
- [x] 賣家下架 / 刪書時通知購物車持有人與排隊者：**不需要新增**——賣家只能下架 `Drafted` / `Listed` / `Delisted` 的書，被預約（在購物車裡）的書直接禁止下架；`Listed` 的書沒有排隊者，仍保留的 `RemoveWaitlistAsync` 會通知殘留的排隊者。
- [x] 後端回應中沒有自然語言：已檢查所有例外 / 回應字串皆為英文訊息 + 錯誤碼，中文只剩程式註解。
- [x] 新通知類型 `PostLiked`（參數 `postId`、`postTitle`，actor＝按讚者）、`UserFollowed`（參數 `followerAccountId`，actor＝追蹤者）。列舉值加在最後，不影響既有資料。只有「真的新增了讚 / 追蹤」才通知；自己按自己不通知；同一個人對同一篇貼文、或對同一個人，只通知一次（取消再按 / 取消再追蹤不會洗版；貼文的重複判斷用 jsonb `JsonContains`，**需實跑確認**）。
- [x] 順手修正：`FollowByUserIdAsync` 並發重複追蹤原本會因複合主鍵衝突而 500，現在視為已追蹤（冪等）。
- [x] 通知列表改為分頁（`pageNum` 預設 1、`pageSize` 預設 20、上限 100），取代先前的固定 200 筆上限。

**前端**
- [x] 安裝 `vue-i18n`（v11），`src/i18n/`（`zh-TW`、`en` 語系檔，目前只含通知文案；語言依 `localStorage` → 瀏覽器語言 → 預設 zh-TW）；`setLocale()` 已寫好，**語言切換 UI 留 8B**。
- [x] `utils/notifications.ts`：`type → 翻譯 key / 插值參數 / 導向連結` 對照表（訂單類 → `/orders`、賣家類 → `/sales`、遞補 → `/cart`、取消 / 逾期 → 書籍頁、留言 → 貼文頁、歡迎訊息不導向）；未知類型用通用文案，不會壞掉。
- [x] `NotificationItem` 共用元件；通知下拉面板與通知頁都改用它，點通知 → 標記已讀（本地先更新、失敗還原）→ 導向；空狀態、錯誤狀態。
- [x] 通知下拉面板與通知頁都做了**無限捲動**（共用 `composables/useInfiniteList`：以 id 去重、切換「全部 / 未讀」或重新整理時作廢舊請求、載入失敗停止自動重試並提供重試按鈕）。
- [x] Demo 模式通知改為新格式（用真實的類型名稱）。
- [x] 測試：`backend.Tests` 新增通知 DTO 參數解析（共 30 個）；vitest 新增語系 key 完整性（兩份語系 key 必須一致、每個通知類型兩種語言都有文案）。

**⚠️ Migration（併入最後一起跑，**與 Phase 7B 的 `ContactGrant` 同一個**）**
- `Notification`：**刪除** `Title`、`Content` 欄位（舊通知的文字會遺失，已確認）、**新增** `ParamsJson`（jsonb，預設 `'{}'`；舊通知會變成沒有參數的空物件，前端會顯示類型對應的通用文案，但缺少書名等細節）。
- 在 migration 套用前，後端與資料庫結構不一致：**所有會寫通知的流程（結帳、接受、拒絕、出貨、收貨、留言、建立新使用者）都會失敗**。請先套用 migration 再測。

### 8B：全站多語系（已完成）

- [x] 語系檔依命名空間拆成 `src/i18n/locales/{zh-TW,en}/*.ts`：`common`（共用）、`errors`（後端錯誤碼）、`notification`、`nav`、`auth`、`books`、`posts`、`search`、`cart`、`orders`（含訂單 / 付款 / 取貨 / 書況等列舉標籤）、`sales`、`profile`、`me`。zh-TW 沿用原本的中文用字；en 為對應英文。
- [x] 語言切換 UI：`LanguageSwitcher`（導覽列桌機版與手機側欄）；選擇存 `localStorage`，預設依瀏覽器語言（`zh*` → zh-TW，其他 → en），同步 `<html lang>`。
- [x] 各頁文案抽取完成：Login、Navbar、Books、BookDetail、BookUploadModal、Posts、PostDetail、PostComposerModal、Search、Cart、Orders、Sales、UserProfile、EditProfileModal、Me*（掃描確認：`src` 內（不含 `data/demoMocks`、語系檔）除註解外只剩 `main.ts` 一則給開發者看的 Clerk 設定錯誤訊息）。
- [x] 後端錯誤碼 → 翻譯：`errorMessage(err, fallbackKey)`（`src/i18n/errors.ts`）依回應的 `code` 查 `errors.<CODE>`，斷線用 `errors.NETWORK`，否則用呼叫端的備援文案；不再顯示後端的英文 `error` 訊息。
- [x] 日期 / 金額依語系：`formatPrice`、`formatDateTime`、`formatDate`（`src/i18n/format.ts`）、`formatTimeAgo` 已改為翻譯版；`utils/orderDisplay.ts` 的列舉標籤改為呼叫時才翻譯。
- [x] 測試（vitest）：兩份語系 key 完全一致、每個 key 兩邊使用相同的 `{參數}`、沒有空字串、每個通知類型與**每個後端錯誤碼**（讀 `ErrorCodes.cs`）兩種語言都有文案。新增後端錯誤碼卻忘了翻譯，測試會失敗。
- [ ] 已知限制 / 後續：
  - 元件裡在錯誤發生當下存進 `error` 的文字（例如列表載入失敗）不會在切換語言後自動重新翻譯，需重新載入才更新。
  - `demoMocks` 的示範資料維持中文（示範模式內容不隨語言切換）。
  - 書籍狀態以往直接顯示英文列舉值，現在有中文 / 英文標籤（`books.status.*`），措辭是新寫的，請你看過。
  - 英文措辭由我撰寫，建議你抽空整體校稿（例如「讚 / 留言 / 追蹤」的用字）。
  - 後端 `ErrorCodes` 與通知文案無法在 `dotnet test` 驗證翻譯完整性，目前靠上述 vitest 讀檔檢查。

---

## Phase 9：Unit Tests

**後端（xUnit；新增 `backend.Tests` 專案）**
- 資料層：EF Core SQLite in-memory（比 InMemory provider 更接近關聯式行為，支援外鍵與唯一索引）。
- 時間使用 `FakeTimeProvider`。

測試清單（優先序）：
1. 狀態機：所有合法/非法轉換（純函式，量最大）。
2. 購物車：加入（自己的書、非 Listed、排隊中、重複、被別人保留）、移除並遞補、清空、結帳（空車、過期、付款/收貨方式不符、缺 key、價格快照）。
3. 排隊：加入 / 取消 / 重複 / 被拒絕 / 遞補順序。
4. 買賣完整流程：買家結帳 → 賣家接受 → 出貨 → 買家確認 → `Order` 完成；拒絕分支與遞補；每一步的**通知**（接收者、type、參數）。
5. Worker：過期且有 / 無排隊者、多層遞補、單筆失敗不影響其他（使用 `ReleaseOrPromoteAsync` 直接測）。
6. 授權：非擁有者操作書籍、貼文、訂單 → 403。
7. 貼文與留言：按讚冪等、取消、計數；留言計數與通知。
8. 例外 middleware：各例外 → 狀態碼與錯誤格式。
9. 使用者首次佈建：email 取自 claim、`AccountId` 唯一、並發唯一衝突。
10. ISBN 解析（`IsbnExtractor`）：先補基本測試（OCR 之後再優化）。

**前端（Vitest）**
- `auth` store、`routeObfuscation`、`orderDisplay`、`timeFormat`、i18n key 一致性、錯誤碼轉訊息、通知 type → 連結。
- 元件測試只針對關鍵互動（購物車結帳表單驗證），不追求覆蓋率。

CI：GitHub Actions（`dotnet test`、`npm run type-check`、`lint`、`test:unit`）— 部署討論時一併加。

---

## Phase 10：前端 API 補齊與 UI（獨立工作線）

你想自行調整 UI，所以這條線拆成「**我先補服務層與資料流，UI 版型由你主導**」。

**服務層缺口（`secondReaderService.ts` 補齊）**
- [x] 收藏貼文 / 取消收藏、貼文搜尋、編輯書籍、下架 / 刪除書籍、編輯 / 刪除貼文、刪除留言、清空購物車、取得書目搜尋、按讚 / 取消讚（新 API）、單筆通知已讀。
- [x] 統一回應型別（`types/secondReader.ts` 同步新欄位：`likedByMe`、貼文 `book`、通知 `type/params`、錯誤碼）。
- [x] Axios：401 處理、錯誤碼傳遞、移除 `console.log`。

**需要 UI 的項目（待你設計後再接）**
- 發文 Modal：書籍搜尋欄位（Phase 7）。
- 貼文：按讚 / 取消、編輯、刪除、收藏、顯示關聯書籍。
- 書籍：賣家的編輯 / 下架 / 刪除；上架狀態顯示。
- 購物車：清空、倒數（24 小時）顯示、逾期狀態。
- 通知：依 type 顯示、導向訂單/銷售/貼文。
- 留言：刪除、分頁。
- 登入 / 登出 / 語言切換。
- 全站搜尋入口與三個 Tab 的結果頁（貼文 / 書籍 / 使用者，見 Phase 7B）。
- 空狀態與錯誤狀態（目前列表回 404 的地方改為空狀態）。

**待辦：「我的」頁面的貼文 / 粉絲 / 追蹤中數字**
- [x] `views/me/MeLayout.vue` 目前寫死 `posts: 2, followers: 4, following: 2`，改用真實資料。
- [x] 三個數字各自可點擊，點開顯示對應清單：
  - 貼文 → 自己的貼文列表（現有「貼文」分頁）。
  - 粉絲 → 粉絲名單。
  - 追蹤中 → 追蹤中名單。
  - 名單中每個人可點進其個人頁；清單需有載入中與空狀態。
- [x] 公開個人頁（`UserProfileView`）的同一組數字套用相同行為。

> 備註：`GET /api/users/{accountId}/followers`、`/followings` 已存在，但只回 accountId、沒有顯示名稱，也沒有分頁；名單要顯示名稱或資料量變大時需調整。粉絲 / 追蹤中數字可用 `userProfile.followerCount / followingCount`；貼文總數目前沒有欄位，需後端提供。

> **Phase 10 完成**（UI 沿用 `assets/ui.css` 的規範，可再調整）。後端 `dotnet test` 268 個、vitest 74 個通過，新查詢在本機暫存 Postgres 上跑過；**畫面只在 Demo 模式截圖確認，還沒用真實後端 + 瀏覽器操作過。** 沒有 schema 變更。
> - 貼文：共用 `PostCard`；按讚改單一切換鈕、收藏、關聯書籍（原本詳情頁是用示範資料猜的）；發文可搜尋書目或以 ISBN 新增；貼文頁搜尋框改導向 `/search`；評分顯示修正為 `/ 5`。
> - 書籍：賣家可編輯 / 下架 / 刪除（書籍頁與「我的書籍」）。
> - 購物車：清空、保留倒數、逾期提示。留言：分頁。訂單：成立後顯示對方聯絡方式。搜尋：各分頁總數（`/api/search/summary`）。
> - 「我的」與公開個人頁：貼文 / 粉絲 / 追蹤中為真實數字且可點開名單；followers / followings API 加分頁與顯示名稱。
> - 當時未做的 Google Books 關鍵字搜尋、`pg_trgm` 索引、訂單備註已在 Phase 12 完成。

---

## Phase 11：細節與優化（一次列出、一次修）

1. `GET /books` 等列表：過濾只顯示 `Listed`（個人頁自己看的除外）、`OrderBy` 穩定排序、`AsNoTracking`、用 `Select` 投影取代多層 `Include`。
2. `GetAllAsync` 的 `if (bookModels == null)` 等永遠為 false 的檢查移除（Repository 回傳型別去掉不必要的 `?`）。
3. 搜尋：`Contains` 改為不分大小寫（`EF.Functions.ILike`）、最少字數、分頁。
4. `UpdateUserBookDto` 欄位命名一致（`bookCondition` 小駝峰）、價格範圍驗證（≥0）。
5. 驗證補齊：貼文標題/內容長度、留言內容長度與空白、`Rating 1–5`（目前 `Range` 只在 Model，DTO 需也驗證）、帳號 ID 格式規則（`UpdateUserDto`）。
6. `AppUserService.CreateUserBookAsync`：重複 ISBN 時回報哪些被略過（目前靜默略過）、`Book` 同 ISBN 並發建立（唯一索引 `Book.ISBN`）。
7. `Cart` 與 `AppUser` 的關係建立明確 FK（`UserId`），移除用 `AccountId` 字串比對的查詢，改用 `UserId`（效能與正確性）。
8. `Notification` / `UserFollow` / `Comment` 內以 `AccountId` 字串存關聯的欄位：改用 Guid FK，AccountId 僅供顯示。
9. `FollowerCount` / `FollowingCount`：與追蹤動作同交易更新，或改為動態計數；禁止追蹤自己、重複追蹤冪等。
10. `OrderItemDto` / `CartItemListingDto` 統一欄位；`OrderMapper` 的快照欄位確認價格、賣家帳號。
11. 日誌：結構化 log（含 request id）；不記錄 token。
12. Swagger：只在 Development 啟用（現況已是）；補充錯誤碼說明。
13. 前端：`PostDetailView`（823 行）、`BookDetailView`（686 行）、`TheNavbar`（632 行）、`BookUploadModal`（544 行）拆分成較小元件（與 UI 調整一起做，避免重工）。
14. 前端：`demoMocks.ts`（875 行）在 Clerk 與真實 API 穩定後評估是否保留（建議保留一份精簡版供預覽）。
15. `.env.development` 預設 `VITE_DEMO_MODE=false`、`VITE_API_BASE_URL` 對齊後端 `launchSettings`（`http://localhost:5078`）。
16. 後端 `CORS` 允許來源、Clerk Issuer、CartOptions 全部走設定檔。

---

> Phase 11 完成（第 13、14 項刻意延後）。`backend.Tests` 264 個、vitest 74 個通過；type-check / build 通過；新 migration 在本機暫存 Postgres 上實測升級 / 降級，主要 API 流程也跑過一輪。**尚未套用到 Neon，也還沒用真實瀏覽器驗證畫面。**
> - 1–3：市集 / 搜尋 / 他人書架只回 `Listed`（本人看自己的全部）；穩定排序、投影查詢；`/api/books/search` 改 `ILike` + 分頁（預設 50、上限 100），關鍵字至少 2 字（中日韓 1 字即可）、上限 200。`BooksView` 加無限捲動。
> - 4–5：C# 屬性改 `BookCondition`（JSON 不變）；上架書籍的書名 / 作者長度驗證；其餘驗證先前已完成，本次補測試。
> - 6：`POST /api/books` 回應改為 `{ created, skipped: [{ isbn, title, reason }] }`；**ISBN 變成必填**（10–20 碼，去掉連字號後儲存）；書目用 `ON CONFLICT` 建立。
> - 7–8：新 migration `ForeignKeysByUserId`：`Notification.ReceiverId / ActorId`、`OrderItem.SellerId`，刪除 `UserFollows` / `Comment` / `Notification` 的 AccountId 字串欄位（會先回填；收件人不存在的通知會刪除）。API 回應仍是 accountId。
> - 9：追蹤 / 取消追蹤改為交易內原子增減；migration 順便校正舊的計數。
> - 10：`OrderItemDto` 加 `userBookId`、`bookISBN` → `bookIsbn`；賣家帳號取快照。
> - 11–12：每個請求有 `X-Request-Id`，非 Development 輸出 JSON log；不記 query string / 標頭 / body。Swagger 首頁列出錯誤碼。
> - 13（拆大元件）：依原註記併入 Phase 10 UI 調整。14（`demoMocks`）：等 Clerk 與真實 API 穩定後再評估。
> - 15：新增 `frontend/.env.development`。16：先前已完成。

---

## Phase 12：上線後補齊、E2E、效能（2026-12-25）

**補齊**：訂單備註、Google Books 關鍵字搜尋、上架分類改為下拉選單、照片辨識 ISBN 可在 Linux 容器執行（改用 `tesseract` 命令列）、CI。

**E2E**（`frontend/e2e/`，20 個，真實瀏覽器 + 真實後端 + 拋棄式 Postgres）

| 範圍 | 操作 |
|---|---|
| 帳號 | 訪客瀏覽、需登入頁面導向、登入、首次設定、編輯個人檔案、登出、語言、深色模式 |
| 貼文 | 發文（評分、關聯書籍）、編輯、刪除、按讚 / 收回、收藏 / 取消、留言、回覆、編輯 / 刪除留言、追蹤、搜尋 |
| 書籍 | 上架、重複上架、編輯、下架、刪除、收藏、拍照辨識失敗 |
| 交易 | 加購物車、移除、清空、逾期釋出、下單含備註、接受、拒絕、出貨、確認收貨、聯絡方式、排隊、遞補、取消排隊、兩人同時搶、不能買自己的書 |
| 其他 | 通知內容與連結、全部已讀、手機寬度 |

**E2E 找到並修正的問題**：「書籍收藏」頁與搜尋「使用者」分頁空白（翻譯字串的 `@` 沒跳脫）；預設簡介只顯示一段（`|`）；按讚後立刻收藏會遺失；賣家的下單通知連到無法操作的頁面；重新部署後舊頁面切換會失敗。

**效能**（本機模擬資料庫往返 60 ms，中位數）：個人頁 310 → 93 ms、購物車 235 → 94 ms、搜尋總數 219 → 78 ms、通知 156 → 80 ms。另有啟動暖機、CORS 預檢快取、公開頁面不再等登入、前端請求平行化。

**重構**：貼文詳情（665 → 72 行）、書籍詳情、導覽列、購物車、訂單、上架頁拆成 `components/{post,book,cart,order,layout}` 與 `composables/`；`demoMocks` 只保留上架書籍與貼文，其他頁面在示範模式顯示空狀態。

**尚未做**：見最上方「目前狀況」的待辦。

---

## 建議執行順序

```
Phase 1 清理 ─┬─> Phase 2 錯誤處理/語意 ─> Phase 3 Schema + Neon + Migration
              │                                   │
              │                                   ├─> Phase 4 Clerk + 授權
              │                                   ├─> Phase 5 狀態機 + 並發 ─> Phase 6 Worker
              │                                   ├─> Phase 7 貼文/按讚/書籍關聯 ─> Phase 7B 全站搜尋 + 使用者公開資料
              │                                   └─> Phase 8 通知重構 + 多語系
              └─> Phase 9 測試（跟著 5～8 一起寫，不要最後才補）
Phase 10 UI（等後端 API 穩定後；服務層可提早做）
Phase 11 細節優化（穿插或收尾）
OCR（最後）
部署與 CI（最後）
```

建議的工作方式：每個 Phase 一個 commit 群組（或一個 PR），Phase 結束時 `dotnet build` + 該 Phase 測試通過才進下一個。

---

## 討論事項

1. 部署：✅ 已完成（Render + Neon + Vercel）。
2. OCR：✅ 已完成（Docker 映像檔內建 `tesseract`）。
3. 圖片：書況照片 / 頭像（目前完全沒有）— 是否納入 demo 範圍？
4. 通知是否需要即時推送（SignalR）還是維持輪詢？
5. 被取消 / 過期的排隊者能否立即重新排隊（Phase 6-7 預設允許）。
