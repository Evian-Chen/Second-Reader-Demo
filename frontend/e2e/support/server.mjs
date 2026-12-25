/**
 * E2E 專用後端：起一個拋棄式的本機 Postgres，再啟動真正的後端。
 * 資料庫每次都是全新的：套用所有 migration + 開發種子資料。絕對不會連到 .env 裡的 Neon。
 */
import { spawn, spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, rmSync, symlinkSync, unlinkSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { dirname, join, resolve } from 'node:path'
import pkg from 'pg'

const { Client } = pkg

const BACKEND = resolve(import.meta.dirname, '../../../backend')
const DB_PORT = 54329 // 與 e2e/trade.spec.ts 一致

// Postgres 執行檔來自 embedded-postgres 的平台套件。專案路徑可能有中文（例如「桌面」），Windows 的 initdb 會因此失敗，
// 所以從純英文的暫存路徑（junction / symlink）啟動。
const platform = process.platform === 'win32' ? 'windows' : process.platform
const { initdb } = await import(`@embedded-postgres/${platform}-${process.arch}`)
const workDir = join(tmpdir(), 'second-reader-e2e')
const binLink = join(workDir, 'pg')
// Windows 上 Playwright 會直接強制結束行程，來不及清理，所以改在下次啟動時清掉（先移除連結，才不會碰到 node_modules）
if (existsSync(binLink)) unlinkSync(binLink)
rmSync(workDir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 })
mkdirSync(workDir, { recursive: true })
symlinkSync(resolve(dirname(initdb), '..'), binLink, 'junction')
const pgBin = (name) => join(binLink, 'bin', process.platform === 'win32' ? `${name}.exe` : name)
const dataDir = join(workDir, 'data')

const init = spawnSync(pgBin('initdb'), ['-D', dataDir, '-U', 'postgres', '--auth=trust', '--encoding=UTF8', '--locale=C'], { encoding: 'utf8' })
if (init.status !== 0) throw new Error(`initdb failed: ${init.stderr}`)
const pg = spawn(pgBin('postgres'), ['-D', dataDir, '-p', String(DB_PORT), '-c', 'listen_addresses=localhost', '-c', 'fsync=off', '-c', 'shared_buffers=16MB', '-c', 'max_connections=40'], { stdio: 'ignore' })

async function connect(database) {
  for (let attempt = 0; ; attempt++) {
    const client = new Client(`postgresql://postgres@localhost:${DB_PORT}/${database}`)
    try {
      await client.connect()
      return client
    } catch (err) {
      if (attempt >= 60) throw err
      await new Promise((r) => setTimeout(r, 250))
    }
  }
}
const admin = await connect('postgres')
await admin.query('CREATE DATABASE second_reader_e2e')
await admin.end()

// 啟動編譯好的 dll：dotnet run 會多一層行程，Windows 上不容易一起關掉
const build = spawnSync('dotnet', ['build', '-v', 'q', '--nologo', '-o', join(BACKEND, 'bin/e2e')], { cwd: BACKEND, stdio: 'inherit' })
if (build.status !== 0) process.exit(build.status ?? 1)

const api = spawn('dotnet', [join(BACKEND, 'bin/e2e/backend.dll')], {
  cwd: BACKEND,
  stdio: 'inherit',
  env: {
    ...process.env,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ASPNETCORE_URLS: 'http://localhost:5099',
    ConnectionStrings__DefaultConnection: `Host=localhost;Port=${DB_PORT};Database=second_reader_e2e;Username=postgres`, // 優先於 .env 的 DATABASE_URL
    Database__MigrateOnStartup: 'true',
    Seed__Enabled: 'true',
    Auth__UseDevFakeAuth: 'true',
    Cors__AllowedOrigins__0: 'http://localhost:5174',
    // 逾期測試用：保留 24 小時不變，但清理每 2 秒跑一次
    Cart__EnableExpiryWorker: 'true',
    Cart__ExpiryCheckInterval: '00:00:02',
    // email 存成檔案，不寄出（優先於 .env 裡的寄信金鑰）
    Email__PickupDirectory: join(workDir, 'emails'),
    Logging__LogLevel__Default: 'Warning',
  },
})

let stopping = false
async function stop(code = 0) {
  if (stopping) return
  stopping = true
  api.kill()
  const closed = new Promise((r) => pg.once('exit', r))
  pg.kill('SIGINT')
  await Promise.race([closed, new Promise((r) => setTimeout(r, 5000))])
  unlinkSync(binLink) // 先移除連結，下面的遞迴刪除才不會碰到 node_modules
  try {
    rmSync(workDir, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 })
  } catch {
    // 暫存資料夾刪不掉不影響測試結果
  }
  process.exit(code)
}
api.on('exit', (code) => void stop(code ?? 1))
process.on('SIGINT', () => void stop())
process.on('SIGTERM', () => void stop())
