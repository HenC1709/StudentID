import fs from 'node:fs'
import { DatabaseSync } from 'node:sqlite'
import { expect, test, type Page } from '@playwright/test'

const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'e2e.admin@northbridge.edu'
const ADMIN_PASSWORD = process.env.E2E_ADMIN_PASSWORD ?? ''
const DB_PATH = process.env.E2E_DB_PATH ?? ''

const REGISTRAR_EMAIL = 'e2e.registrar@northbridge.edu'
const REGISTRAR_PASSWORD = 'E2eRegistrar#2026'
const VERIFIER_EMAIL = 'e2e.verifier@northbridge.edu'
const VERIFIER_PASSWORD = 'E2eVerifier#2026'

const VALID_PNG_BUFFER = Buffer.from(
  'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGNgYGAAAAAEAAH2FzhVAAAAAElFTkSuQmCC',
  'base64',
)

async function signIn(page: Page, email: string, password: string): Promise<void> {
  await page.getByLabel('Correo institucional').fill(email)
  await page.getByLabel('Contraseña').fill(password)
  await page.getByRole('button', { name: 'Ingresar' }).click()
}

async function signOut(page: Page): Promise<void> {
  const logoutBtn = page.getByRole('button', { name: 'Cerrar sesión' })
  if (!(await logoutBtn.isVisible())) {
    const menuBtn = page.getByRole('button', { name: 'Menú' })
    if (await menuBtn.isVisible()) {
      await menuBtn.click()
    }
  }
  await logoutBtn.click()
  await expect(page.getByRole('heading', { name: 'Iniciar sesión' })).toBeVisible()
}

function readVerificationTokenFromTempDb(credentialNumber: string): string {
  const db = new DatabaseSync(DB_PATH, { readOnly: true })
  try {
    const row = db
      .prepare('SELECT VerificationToken FROM Credentials WHERE CredentialNumber = ?')
      .get(credentialNumber) as { VerificationToken?: string } | undefined
    if (!row?.VerificationToken) {
      throw new Error(`VerificationToken not found for ${credentialNumber}`)
    }
    return row.VerificationToken
  } finally {
    db.close()
  }
}

test.describe('StudentID E2E — 11-step journey, live branding, responsive & a11y', () => {
  test('executes the complete 11-step operational journey end-to-end', async ({ browser }) => {
    expect(ADMIN_PASSWORD.length).toBeGreaterThan(0)
    expect(DB_PATH.length).toBeGreaterThan(0)

    const context = await browser.newContext({ acceptDownloads: true })
    const page = await context.newPage()

    // 1. Administrator signs in
    await page.goto('/login')
    await signIn(page, ADMIN_EMAIL, ADMIN_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()

    // Verify sidebar branding shows only institution name (no "StudentID")
    const nav = page.getByLabel('Navegación principal')
    await expect(nav.getByText('Northbridge Institute')).toBeVisible()
    await expect(nav.getByText('StudentID')).toHaveCount(0)

    // Upload institutional logo in /settings and verify immediate visual feedback in sidebar
    await page.goto('/settings')
    await expect(page.getByRole('heading', { name: 'Configuración institucional' })).toBeVisible()
    await page.locator('#institution-logo-upload').setInputFiles({
      name: 'crest.png',
      mimeType: 'image/png',
      buffer: VALID_PNG_BUFFER,
    })
    await expect(page.getByText(/Logotipo actualizado/i)).toBeVisible()
    await expect(nav.getByAltText('Logotipo de Northbridge Institute')).toBeVisible()

    // Admin creates Registrar and Verifier users via /users
    await page.goto('/users')
    await expect(page.getByRole('heading', { name: 'Gestión de usuarios' })).toBeVisible()

    for (const staff of [
      { name: 'E2E Registrar', email: REGISTRAR_EMAIL, pass: REGISTRAR_PASSWORD, role: 'Registrar' },
      { name: 'E2E Verifier', email: VERIFIER_EMAIL, pass: VERIFIER_PASSWORD, role: 'Verifier' },
    ]) {
      await page.getByRole('button', { name: 'Nuevo usuario' }).click()
      await page.getByLabel('Nombre completo').fill(staff.name)
      await page.getByLabel('Correo institucional').fill(staff.email)
      await page.getByLabel('Contraseña inicial').fill(staff.pass)
      await page.getByLabel('Rol asignado').selectOption(staff.role)
      await page.getByRole('button', { name: 'Crear usuario' }).click()
      await expect(page.getByText(staff.name, { exact: true })).toBeVisible()
    }

    // Admin creates an Academic Program via /students/programs
    await page.goto('/students/programs')
    await expect(page.getByRole('heading', { name: 'Programas académicos' })).toBeVisible()
    await page.locator('#program-code').fill('CS-E2E')
    await page.locator('#program-name').fill('Computer Science E2E')
    await page.getByRole('button', { name: 'Agregar' }).click()
    await expect(page.getByText('CS-E2E', { exact: true })).toBeVisible()

    // 2. Administrator creates a student (with photo)
    await page.goto('/students/new')
    await page.locator('#student-firstName').fill('Ada')
    await page.locator('#student-lastName').fill('Lovelace')
    await page.locator('#student-document').fill('DOC-E2E-9991')
    await page.locator('#student-email').fill('ada.e2e@northbridge.edu')
    await page.locator('#student-phone').fill('+1-555-9991')
    await page.locator('#student-enrollmentDate').fill('2026-02-01')
    await page.locator('#student-program').selectOption({ label: 'CS-E2E — Computer Science E2E' })
    await page.locator('#student-photo').setInputFiles({
      name: 'ada.png',
      mimeType: 'image/png',
      buffer: VALID_PNG_BUFFER,
    })
    await page.getByRole('button', { name: 'Registrar estudiante' }).click()
    await expect(page.getByRole('heading', { name: 'Ada Lovelace' })).toBeVisible()
    const studentDetailUrl = page.url()

    await signOut(page)

    // 3. Registrar signs in and issues a credential
    await signIn(page, REGISTRAR_EMAIL, REGISTRAR_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()
    await page.goto(studentDetailUrl)
    await page.getByRole('button', { name: 'Emitir credencial' }).click()
    await expect(page.getByText(/Credencial CRD-\d{4}-\d{4} emitida correctamente/i)).toBeVisible()

    const credentialNumberMatch = (
      await page.getByText(/Credencial CRD-\d{4}-\d{4} emitida correctamente/i).innerText()
    ).match(/CRD-\d{4}-\d{4}/)
    expect(credentialNumberMatch).not.toBeNull()
    const credentialNumber = credentialNumberMatch![0]

    // 4. Student credential is opened in ID Card Studio & exported as real PDF
    await page.getByRole('link', { name: 'Tarjeta / PDF' }).first().click()
    await expect(page.getByRole('heading', { name: 'Estudio de credencial (CR80)' })).toBeVisible()
    await expect(page.getByLabel('Frente de la credencial').getByAltText('Logotipo de Northbridge Institute')).toBeVisible()
    await expect(page.getByLabel('Reverso de la credencial').getByAltText(`Código QR de ${credentialNumber}`)).toBeVisible()

    const downloadPromise = page.waitForEvent('download')
    await page.getByRole('button', { name: 'Exportar PDF' }).click()
    const download = await downloadPromise
    expect(download.suggestedFilename()).toContain(credentialNumber)
    const downloadPath = await download.path()
    expect(downloadPath).toBeTruthy()
    const pdfBytes = fs.readFileSync(downloadPath!)
    expect(pdfBytes.subarray(0, 5).toString('latin1')).toBe('%PDF-')

    const verificationToken = readVerificationTokenFromTempDb(credentialNumber)
    await signOut(page)

    // 5. An unauthenticated visitor opens the QR URL and sees ONLY the sign-in screen
    const verifyPath = `/verify/${verificationToken}`
    await page.goto(verifyPath)
    await expect(page).toHaveURL(/\/login$/)
    await expect(page.getByRole('heading', { name: 'Iniciar sesión' })).toBeVisible()
    await expect(page.getByText('Ada Lovelace')).toHaveCount(0)
    await expect(page.getByText(credentialNumber)).toHaveCount(0)

    // 6. A Verifier signs in and verifies the credential as valid (privacy enforced)
    await signIn(page, VERIFIER_EMAIL, VERIFIER_PASSWORD)
    await expect(page).toHaveURL(new RegExp(`/verify/${verificationToken}$`))
    await expect(page.getByText('Credencial válida')).toBeVisible()
    await expect(page.getByText('Ada Lovelace')).toBeVisible()
    await expect(page.getByText(credentialNumber)).toBeVisible()
    // Sensitive fields must NEVER appear on verification screen
    await expect(page.getByText('DOC-E2E-9991')).toHaveCount(0)
    await expect(page.getByText('ada.e2e@northbridge.edu')).toHaveCount(0)
    await expect(page.getByText('+1-555-9991')).toHaveCount(0)

    await signOut(page)

    // 7. Administrator suspends the credential
    await signIn(page, ADMIN_EMAIL, ADMIN_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()
    await page.goto('/credentials')
    await expect(page.getByText(credentialNumber).first()).toBeVisible()
    await page.getByRole('button', { name: 'Suspender' }).first().click()
    await page.getByRole('button', { name: 'Confirmar' }).click()
    await expect(page.getByText(/Credencial .* suspendida/i)).toBeVisible()
    await signOut(page)

    // 8 & 9. Verifier attempts verification again => rejected as suspended
    await page.goto(verifyPath)
    await signIn(page, VERIFIER_EMAIL, VERIFIER_PASSWORD)
    await expect(page.getByText('Credencial suspendida')).toBeVisible()
    await signOut(page)

    // 10. Registrar attempting to verify is denied (403)
    await signIn(page, REGISTRAR_EMAIL, REGISTRAR_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()
    await page.goto(verifyPath)
    await expect(page.getByRole('heading', { name: 'Acceso denegado' })).toBeVisible()

    // Registrar on /audit must NOT see CredentialVerified or User events (D-009)
    await page.goto('/audit')
    await expect(page.getByRole('heading', { name: 'Historial de auditoría' })).toBeVisible()
    const registrarTable = page.locator('table')
    await expect(registrarTable.getByText('StudentCreated').first()).toBeVisible()
    await expect(registrarTable.getByText('CredentialVerified')).toHaveCount(0)
    await expect(registrarTable.getByText('UserCreated')).toHaveCount(0)
    await signOut(page)

    // 11. Administrator checks persistent Audit History including CredentialVerified
    await signIn(page, ADMIN_EMAIL, ADMIN_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()
    await page.goto('/audit')
    await expect(page.getByRole('heading', { name: 'Historial de auditoría' })).toBeVisible()
    await page.getByLabel('Acción').selectOption('CredentialVerified')
    const adminTable = page.locator('table')
    await expect(adminTable.getByText('CredentialVerified')).toHaveCount(2)
    await adminTable.getByRole('button', { name: 'Ver valores' }).nth(0).click()
    await expect(adminTable.getByText(/suspended/i).first()).toBeVisible()
    await adminTable.getByRole('button', { name: 'Ver valores' }).nth(0).click()
    await expect(adminTable.getByText(/valid/i).first()).toBeVisible()

    await context.close()
  })

  test('verifies responsive layout at 320px and 1280px with zero horizontal overflow and basic a11y', async ({
    browser,
  }) => {
    const context = await browser.newContext({ viewport: { width: 320, height: 568 } })
    const page = await context.newPage()

    // Login screen at 320px
    await page.goto('/login')
    await expect(page.locator('main')).toBeVisible()
    await expect(page.locator('h1')).toHaveText('Iniciar sesión')
    const loginOverflow = await page.evaluate(
      () => document.documentElement.scrollWidth - window.innerWidth,
    )
    expect(loginOverflow).toBeLessThanOrEqual(1)

    await signIn(page, ADMIN_EMAIL, ADMIN_PASSWORD)
    await expect(page.getByRole('heading', { name: 'Panel institucional' })).toBeVisible()

    // Mobile menu button toggles navigation cleanly at 320px
    const menuButton = page.getByRole('button', { name: 'Menú' })
    await expect(menuButton).toHaveAttribute('aria-expanded', 'false')
    await menuButton.click()
    const closeMenuBtn = page.getByRole('button', { name: 'Cerrar', exact: true })
    await expect(closeMenuBtn).toHaveAttribute('aria-expanded', 'true')
    await closeMenuBtn.click()

    const routes = ['/', '/students', '/credentials', '/audit', '/users', '/settings', '/verify']
    for (const route of routes) {
      await page.goto(route)
      await expect(page.locator('main')).toBeVisible()
      await expect(page.locator('h1').first()).toBeVisible()
      const overflowPx = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      )
      expect(overflowPx, `Horizontal overflow on ${route} at 320px`).toBeLessThanOrEqual(1)
    }

    // Desktop viewport check (1280x800)
    await page.setViewportSize({ width: 1280, height: 800 })
    for (const route of routes) {
      await page.goto(route)
      await expect(page.getByLabel('Navegación principal')).toBeVisible()
      const overflowPx = await page.evaluate(
        () => document.documentElement.scrollWidth - window.innerWidth,
      )
      expect(overflowPx, `Horizontal overflow on ${route} at 1280px`).toBeLessThanOrEqual(1)
    }

    await context.close()
  })
})
