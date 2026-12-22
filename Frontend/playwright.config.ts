import crypto from 'node:crypto'
import os from 'node:os'
import path from 'node:path'
import { defineConfig } from '@playwright/test'

const e2eRoot = process.env.E2E_TEMP_DIR ?? path.join(os.tmpdir(), 'studentid-playwright-e2e')
const dbPath = process.env.E2E_DB_PATH ?? path.join(e2eRoot, 'studentid-e2e.db')
const photosPath = process.env.E2E_PHOTOS_PATH ?? path.join(e2eRoot, 'photos')
const adminEmail = process.env.E2E_ADMIN_EMAIL ?? 'e2e.admin@northbridge.edu'
const adminPassword =
  process.env.E2E_ADMIN_PASSWORD ?? `E2e#${crypto.randomBytes(8).toString('hex')}Aa1`

process.env.E2E_TEMP_DIR = e2eRoot
process.env.E2E_DB_PATH = dbPath
process.env.E2E_PHOTOS_PATH = photosPath
process.env.E2E_ADMIN_EMAIL = adminEmail
process.env.E2E_ADMIN_PASSWORD = adminPassword

const backendPort = 5199
const frontendPort = 5179
const apiUrl = `http://localhost:${backendPort}`
const frontendUrl = `http://localhost:${frontendPort}`

export default defineConfig({
  testDir: './e2e',
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 60_000,
  expect: {
    timeout: 10_000,
  },
  reporter: [['list']],
  use: {
    baseURL: frontendUrl,
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  webServer: [
    {
      command: `powershell.exe -NoProfile -ExecutionPolicy Bypass -File "./e2e/start-e2e-backend.ps1" -DbPath "${dbPath}" -PhotosPath "${photosPath}" -AdminEmail "${adminEmail}" -AdminPassword "${adminPassword}" -ApiUrl "${apiUrl}" -FrontendUrl "${frontendUrl}"`,
      url: `${apiUrl}/api/health`,
      reuseExistingServer: false,
      timeout: 60_000,
    },
    {
      command: 'npm run dev',
      url: frontendUrl,
      reuseExistingServer: false,
      timeout: 30_000,
      env: {
        ...process.env,
        VITE_PORT: String(frontendPort),
        VITE_API_TARGET: apiUrl,
      },
    },
  ],
})
