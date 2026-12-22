# Sprint 8 — Report

**Sprint:** 8 — Quality Assurance, E2E, Institutional Branding & Release Readiness (8A + 8B)
**Date:** 2026-12-21
**Status:** Completed
**Approved by user before starting:** Yes — Sprint 8A ("si ya se hizo PR, ya puedes crear la rama y te apruebo el sprint 8A") and Sprint 8B ("Apruebo 8B")

## Implemented

### Sprint 8A — Live Institutional Branding, Gitignored Local Demo Data, Playwright E2E & QA Audit
- Creada la rama `sprint-8-qa-release` desde `main` (`b1cc8e0`, PR #4 del Sprint 7 ya mergeado).
- **Branding institucional vivo en barra lateral y cabecera móvil (sin mencionar `StudentID`):**
  - Añadido `InstitutionBrandingDto` y endpoint autenticado de solo lectura `GET /api/institution-settings/branding` (`[Authorize]`) en `InstitutionSettingsController` e `InstitutionSettingsService`, manteniendo `GET /api/institution-settings` restringido a `AdminOnly` (`D-009`).
  - Actualizado `Frontend/src/layouts/AppLayout.tsx` para mostrar el logotipo institucional (con monograma como fallback) junto únicamente al nombre de la institución, sincronizando `document.title` y limpiando `Frontend/index.html`.
  - Conectado `notifyInstitutionBrandingUpdated` desde `InstitutionSettingsPage.tsx` para que cualquier cambio de nombre o carga de logotipo produzca feedback visual inmediato en la barra lateral sin recargar la página.
- **Datos locales de prueba fuera de Git (`local-demo/` en `.gitignore`):**
  - Añadidos `local-demo/`, `Frontend/playwright-report/` y `Frontend/test-results/` a `.gitignore`.
  - Creado y ejecutado `local-demo/seed-demo.ps1` (ignorado por Git) inyectando 3 perfiles de personal (`Registrar`, `Verifier`, `Inactivo` + `Admin` bootstrap), 3 programas académicos y 7 estudiantes reales cubriendo todos los estados (`Active` con foto, renovada `Superseded→Active`, `Suspended`, `Revoked`, `Expired`, estudiante `Inactivo` `D-005` y activo sin credencial), documentados en `local-demo/DEMO_PROFILES.md`.
- **Suite Playwright E2E + responsive y accesibilidad:**
  - Instalado `@playwright/test` `1.66.1` (`0` vulnerabilidades) + Chromium.
  - Creados `Frontend/playwright.config.ts`, `Frontend/e2e/start-e2e-backend.ps1` (aislado con SQLite temporal en `%TEMP%` y puertos `5199`/`5179`) y `Frontend/e2e/studentid.spec.ts` cubriendo:
    1. El recorrido completo de **11 pasos** del `MASTER_PROMPT.md` §10 (login Admin, logo vivo en sidebar, creación de usuarios/programa/estudiante con foto, emisión por Registrar, Estudio CR80 + descarga `%PDF-`, redirección de visitante anónimo a `/login` sin filtrar datos, verificación válida por Verifier sin datos sensibles, suspensión por Admin, rechazo en nueva verificación, bloqueo `403` de Registrar en `/verify` + restricción en `/audit`, y registro persistente en `/audit` incluyendo `CredentialVerified`).
    2. Comprobación responsiva en `320×568` y `1280×800` sobre las 8 rutas principales (`<= 1 px` de overflow horizontal), landmarks `<main>`/`<h1>` y alternancia accesible (`aria-expanded`) del menú móvil.

### Sprint 8B — QA Fixes, Security Hardening, Release Builds & Final Documentation
- **Invalidación inmediata de sesiones al desactivar usuario o cambiar rol:**
  - `Program.cs`: configurado `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero`.
  - `UserManagementService.cs`: llamada explícita a `userManager.UpdateSecurityStampAsync(user)` al desactivar una cuenta (`!user.IsActive`).
  - `UserAndSettingsTests.cs`: añadida aserción real de que la cookie activa de un usuario recién desactivado es rechazada inmediatamente con `HTTP 401`.
- **Endurecimiento de producción (`Program.cs` y `appsettings.json`):**
  - Restringido `AllowedHosts` en `appsettings.json` de `"*"` a `"localhost;127.0.0.1"` (sobrescribible por variable de entorno).
  - Añadidas cabeceras defensivas globales en todas las respuestas API: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY` y `Referrer-Policy: no-referrer` (verificadas en `UserAndSettingsTests.cs`).
  - Añadido `app.UseExceptionHandler(...)` fuera de `Development` devolviendo JSON seguro (`{"error":"An unexpected error occurred."}`) sin stack traces.
- **Corrección de bug de cierre de sesión en misma pestaña (detectado en Playwright 8A):**
  - Añadido `suppressReturnPath` en `AuthContext` / `AuthProvider` / `ProtectedRoute` y `state: null` en `AppLayout.handleLogout` para evitar que un nuevo usuario que inicia sesión en la misma pestaña herede `state.from` del usuario anterior.
  - Eliminado el workaround temporal en `Frontend/e2e/studentid.spec.ts` y añadida prueba de regresión en `Frontend/src/features/auth/AuthFlow.test.tsx`.
- **Accesibilidad y pulido UI:**
  - Ajustado `--color-muted` en `Frontend/src/index.css` de `#78818c` (~3.88:1) a `#5b6470` (~5.8:1, cumple WCAG AA 4.5:1) y añadido `:focus-visible` global (`2px solid var(--color-accent)`).
  - Añadidas las acciones `UserUpdated` e `InstitutionSettingsUpdated` al filtro de `AuditHistoryPage.tsx`.
- **Dependencias:** Revisión completada (`0` vulnerabilidades en NuGet y npm). Se mantuvieron estables `Microsoft.NET.Test.Sdk` (`17.14.1`), `xunit.runner.visualstudio` (`3.1.4`), `coverlet.collector` (`6.0.4`) y la línea `10.0.16` de EF Core/Identity para `net10.0`.
- **Builds de producción y documentación:** Ejecutado `dotnet publish -c Release` y `npm --prefix Frontend run build`; completado `README.md` con guía de pruebas E2E, compilación y arranque en producción.

## Files changed
- `.gitignore` (modificado — `local-demo/`, `Frontend/playwright-report/`, `Frontend/test-results/`)
- `Backend/StudentID.Core/DTOs/InstitutionSettingsDto.cs` (modificado — `InstitutionBrandingDto`)
- `Backend/StudentID.Core/Interfaces/IInstitutionSettingsService.cs` (modificado)
- `Backend/StudentID.Infrastructure/Services/InstitutionSettingsService.cs`, `UserManagementService.cs` (modificados)
- `Backend/StudentID.Api/Controllers/InstitutionSettingsController.cs`, `Program.cs`, `appsettings.json` (modificados)
- `Backend/StudentID.Tests/UserAndSettingsTests.cs` (modificado)
- `Frontend/index.html`, `Frontend/package.json`, `Frontend/package-lock.json`, `Frontend/eslint.config.js`, `Frontend/tsconfig.node.json`, `Frontend/vite.config.ts` (modificados)
- `Frontend/playwright.config.ts`, `Frontend/e2e/start-e2e-backend.ps1`, `Frontend/e2e/studentid.spec.ts` (nuevos)
- `Frontend/src/index.css`, `Frontend/src/types/auth.ts`, `Frontend/src/services/api.ts`, `Frontend/src/context/authContext.ts`, `Frontend/src/context/AuthProvider.tsx`, `Frontend/src/routes/ProtectedRoute.tsx`, `Frontend/src/layouts/AppLayout.tsx`, `Frontend/src/features/settings/InstitutionSettingsPage.tsx`, `Frontend/src/features/audit/AuditHistoryPage.tsx`, `Frontend/src/features/auth/AuthFlow.test.tsx`, `Frontend/src/features/users/UsersAndSettingsFlow.test.tsx` (modificados)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-8.md` (nuevo)
- *(Fuera de Git, ignorado por `.gitignore`)*: `local-demo/seed-demo.ps1`, `local-demo/DEMO_PROFILES.md`

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`19.67 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 38, Omitido: 0, Total: 38` (`6 s`) |
| `dotnet publish Backend/StudentID.Api/StudentID.Api.csproj -c Release --no-restore -o "$env:TEMP\studentid-release-publish"` | Passed (exit 0) | `StudentID.Api -> ...\Temp\studentid-release-publish\` (`0` errores) |
| `dotnet list Backend/StudentID.slnx package --vulnerable --include-transitive` | Passed (exit 0) | `0` paquetes vulnerables en los 4 proyectos |
| `npm --prefix Frontend audit` | Passed (exit 0) | `found 0 vulnerabilities` (`249` paquetes auditados) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores (incluyendo `playwright.config.ts` y `e2e/`) |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `Test Files 7 passed (7)`, `Tests 29 passed (29)` (`6.02 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `tsc -b && vite build` (`vite v8.4.4`): `43 modules transformed`, `✓ built in 326ms` |
| `npm --prefix Frontend run test:e2e` | Passed (exit 0) | Playwright Chromium: `2 passed (15.8s)` — recorrido completo de 11 pasos + responsive `320px`/`1280px` |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** Primera ejecución de Playwright y `tsc -b --noEmit` tras incorporar `e2e/studentid.spec.ts`.
- **Evidence (command / output):**
  - Playwright strict mode: `getByText('E2E Registrar') resolved to 2 elements` (banner de confirmación + fila de lista) y `getByRole('button', { name: 'Cerrar' }) resolved to 2 elements` (`Cerrar` y `Cerrar sesión`).
  - `tsc -b --noEmit`: `error TS2584: Cannot find name 'document'` / `Cannot find name 'window'` en `e2e/studentid.spec.ts` dentro de `page.evaluate(...)`.
- **Root cause:** Los locators de Playwright sin `{ exact: true }` coincidieron con texto parcial y `tsconfig.node.json` solo incluía `"lib": ["ES2023"]` sin `"DOM"`.
- **Fix applied:** Se especificó `{ exact: true }` en los locators afectados en `Frontend/e2e/studentid.spec.ts` y se añadió `"DOM"` a `"lib"` en `Frontend/tsconfig.node.json`.
- **Rerun result:** `npm --prefix Frontend run lint` y `typecheck` pasaron con `0` errores; test 2 de Playwright (`320px`/`1280px`) pasó.

### Failure 2
- **What failed:** En Playwright 8A, tras cerrar sesión como `Admin` desde `/students/:id`, al iniciar sesión como `Registrar` en la misma pestaña no apareció `Panel institucional` sino el detalle del estudiante previo.
- **Evidence (command / output):** `Locator: getByRole('heading', { name: 'Panel institucional' }) Expected: visible` — snapshot mostró que `Registrar` aterrizó en `/students/<id>` en lugar de `/`.
- **Root cause:** Bug real de aplicación: al ejecutar `logout()`, `AuthProvider` cambiaba `status` a `unauthenticated` antes de completar `navigate('/login')`, haciendo que `ProtectedRoute` redirigiera con `state={{ from: rutaActual }}` y filtrara la ruta del usuario saliente al siguiente usuario en la misma pestaña.
- **Fix applied:** En Sprint 8B se introdujo `suppressReturnPath` en `AuthContext`/`AuthProvider`/`ProtectedRoute` y `state: null` en `AppLayout.handleLogout`, eliminando el workaround temporal en `studentid.spec.ts` y añadiendo prueba de regresión en `AuthFlow.test.tsx`.
- **Rerun result:** `AuthFlow.test.tsx` (`6/6`, total `29/29` Vitest) y Playwright E2E (`2/2`, `15.8 s`) pasaron sin ningún workaround.

### Failure 3
- **What failed:** En el paso 11 de Playwright (`Historial de auditoría`), fallaron sucesivamente 3 locators del test E2E.
- **Evidence (command / output):**
  1. `getByText('StudentCreated').first()` resolvió a `<option value="StudentCreated">` (hidden) en lugar de la fila de la tabla.
  2. Tras `signIn` de Admin, `page.goto('/audit')` se ejecutó antes de completarse la petición de login.
  3. El botón de expansión de detalle se llamaba `'Ver valores'`, no `'Ver detalle'`.
- **Root cause:** Selectores y sincronización del propio spec `e2e/studentid.spec.ts` (la interfaz real funcionaba correctamente).
- **Fix applied:** Se acotaron las aserciones de auditoría a `page.locator('table')`, se esperó `Panel institucional` tras `signIn`, y se usó `getByRole('button', { name: 'Ver valores' })`.
- **Rerun result:** `npm --prefix Frontend run test:e2e` pasó `2/2` (`13.3 s` en 8A y `15.8 s` en 8B tras corregir el bug de logout).

## Outstanding issues
- Ningún fallo crítico o bloqueante abierto. Los 8 sprints del roadmap (`Sprint 0` a `Sprint 8`) están completados y verificados.

## Security review
- **Findings:**
  - `0` vulnerabilidades en NuGet (`StudentID.Api`, `Core`, `Infrastructure`, `Tests`, directos y transitivos) y `0` en npm (`249` paquetes).
  - Revisados todos los controladores API (`Auth`, `AcademicPrograms`, `Students`, `Credentials`, `Verification`, `Dashboard`, `Audit`, `Users`, `InstitutionSettings`): toda autorización está impuesta en backend con políticas explícitas (`AdminOnly`, `StudentManagement`, `CredentialVerification`, `[Authorize]`).
  - `GET /api/institution-settings/branding` expone solo datos no sensibles (`institutionName`, `hasLogo`, `logoUrl`, `updatedAt`) a usuarios autenticados (`401` anónimo); `GET/PUT/POST /api/institution-settings` permanecen `AdminOnly`.
  - Verificado que ningún archivo sensible ni de `local-demo/` ni `App_Data/` está rastreado por Git.
- **Mitigations:**
  - `SecurityStampValidatorOptions.ValidationInterval = TimeSpan.Zero` + `UpdateSecurityStampAsync` al desactivar usuario (revocación inmediata de sesión verificada por test).
  - `AllowedHosts` restringido a `localhost;127.0.0.1` en `appsettings.json`.
  - Cabeceras defensivas globales (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer`) y manejador global de excepciones seguro fuera de `Development`.
  - Cookies `HttpOnly` + `SameSite=Lax`, CSRF (`X-CSRF-TOKEN`) en todas las mutaciones, rate limiting en login (`5/min`) y verificación (`30/min`), fotos y logo fuera de `wwwroot` validados por *magic bytes*.
- **Remaining risks:** En despliegues fuera de `localhost`, el operador debe configurar HTTPS (reverse proxy), `AllowedHosts` y `Frontend__BaseUrl` según lo documentado en `README.md`.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Execute all backend tests | Passed | `dotnet test Backend/StudentID.slnx` → `38/38` superadas (`0` errores) |
| Execute all frontend tests | Passed | `npm --prefix Frontend test` → `7` archivos, `29/29` superadas |
| Execute E2E tests (11-step journey) | Passed | `npm --prefix Frontend run test:e2e` → `2/2` superadas (`15.8 s`) |
| Inspect accessibility | Passed | Contraste WCAG AA (`--color-muted: #5b6470`), `:focus-visible` global, landmarks `<main>`/`<h1>`/`aria-expanded` verificados en Playwright |
| Inspect responsive layouts | Passed | Playwright verificado en `320×568` y `1280×800` sobre las 8 rutas (`<= 1 px` horizontal overflow) |
| Review security | Passed | `AllowedHosts`, cabeceras globales, `UseExceptionHandler`, invalidación inmediata de sesiones, `0` hallazgos críticos abiertos |
| Review dependencies | Passed | `dotnet list package --vulnerable` (`0`) y `npm audit` (`0`) |
| Review documentation | Passed | `README.md` completo (prerrequisitos, instalación, migraciones, `dev.ps1`, pruebas, bootstrap Admin y build/arranque en producción) |
| Execute production builds | Passed | `dotnet publish -c Release` (exit 0) y `npm --prefix Frontend run build` (`✓ built in 326ms`) |
| Live institutional logo + name only in sidebar/header (extra user task) | Passed | `AppLayout.tsx`, `UserAndSettingsTests.cs`, `UsersAndSettingsFlow.test.tsx`, `studentid.spec.ts` |
| 5–8 test students & documented profiles gitignored (extra user task) | Passed | `local-demo/seed-demo.ps1` + `local-demo/DEMO_PROFILES.md` (7 estudiantes + 4 perfiles, ignorado por `.gitignore`) |

## Questions raised to the user
- Confirmado mantener estables los paquetes de pruebas con `0` vulnerabilidades (`Microsoft.NET.Test.Sdk 17.14.1`, `xunit.runner.visualstudio 3.1.4`, `coverlet.collector 6.0.4`) y la rama `10.0.16` de EF Core/Identity para `net10.0`.

## Next sprint proposal
- **Scope:** Todos los sprints del plan maestro (`Sprint 0`–`Sprint 8`) han concluido. Queda únicamente el commit local y apertura de PR de `sprint-8-qa-release` hacia `main` cuando el usuario lo indique.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
