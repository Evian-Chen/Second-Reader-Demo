import { defineConfig, devices } from '@playwright/test'

const WEB = 'http://localhost:5174'
const API = 'http://localhost:5099'

export default defineConfig({
  testDir: './e2e',
  timeout: 45_000,
  expect: { timeout: 10_000 },
  fullyParallel: true,
  // 本機常同時開著很多程式，多個瀏覽器會吃光記憶體而當掉；需要時用 --workers 覆寫
  workers: process.env.CI ? 2 : 1,
  retries: 0,
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: WEB,
    locale: 'zh-TW',
    trace: process.env.CI ? 'retain-on-failure' : 'off', // 錄製很吃記憶體；本機需要時加 --trace on
    screenshot: 'only-on-failure',
  },
  projects: [
    // 本機用已安裝的 Edge，不必另外下載瀏覽器；CI 用 Playwright 的 Chromium
    { name: 'desktop', use: { ...devices['Desktop Chrome'], channel: process.env.CI ? undefined : 'msedge', launchOptions: { args: ['--disable-gpu', '--disable-extensions', '--renderer-process-limit=2'] } } },
  ],
  webServer: [
    {
      command: 'node e2e/support/server.mjs',
      url: `${API}/healthz`,
      timeout: 180_000,
      reuseExistingServer: !process.env.CI,
      stdout: 'pipe',
      gracefulShutdown: { signal: 'SIGTERM', timeout: 5_000 },
    },
    {
      command: 'npx vite build --mode e2e --outDir dist-e2e && npx vite preview --outDir dist-e2e --port 5174 --strictPort',
      url: WEB,
      timeout: 120_000,
      reuseExistingServer: !process.env.CI,
      // 行程環境變數優先於 .env 檔
      env: { VITE_DEMO_MODE: 'false', VITE_AUTH_MODE: 'dev', VITE_API_BASE_URL: API },
    },
  ],
})
