# Sprint 7 — Report

**Sprint:** 7 — Audit History, Dashboard, User Management & Institution Settings (7A + 7B)
**Date:** 2026-12-20
**Status:** Completed
**Approved by user before starting:** Yes — Sprint 7A ("apruebo el Sprint 7A y de ahí creas la rama") and Sprint 7B ("para el 7B crea un dev.ps1 para ejecutar todo con un solo comando")

## Implemented

### Sprint 7A — Dashboard & Audit History
- Creada la rama `sprint-7-audit-dashboard-users` desde `main` (`56f87db`).
- Normalizadas clases canónicas de Tailwind CSS v4 en `IdCardStudioPage.tsx` (`aspect-8560/5398`, `aspect-10/13`, `max-w-110`, `w-6/25`), `StudentDetailPage.tsx` (`aspect-3/4`) y `VerificationResultCard.tsx` (`aspect-3/4`).
- **Dashboard operativo (`GET /api/dashboard`, `Policies.StudentManagement`):**
  - `DashboardService` + `DashboardController` calculan métricas reales en SQLite contando únicamente la **credencial actual** (más reciente por `CreatedAt`) de cada estudiante (`D-013`): total de estudiantes, estudiantes activos, credenciales `Active` (con `ExpiresAt > utcNow`), `Expired` (`Status == Active && ExpiresAt <= utcNow`) y `Suspended`, más estudiantes recientes, actividad reciente de credenciales y distribución por programa académico.
  - `DashboardPage.tsx` (`/`) reemplaza al obsoleto `HomePage.tsx` (eliminado).
- **Historial de auditoría inmutable (`GET /api/audit`, `Policies.StudentManagement`):**
  - `AuditService` + `AuditController` con paginación y filtros por `action`, `entityType`, `actor` y rango de fechas UTC (`from`/`to`).
  - Restricción obligatoria en backend para `Registrar` (`D-009`): limitado exclusivamente a `EntityType IN ('Student', 'Credential')` y excluyendo `CredentialVerified`, `User`, `Role` e `InstitutionSettings`, incluso si se manipulan query params.
  - `AuditHistoryPage.tsx` (`/audit`) con filtros, paginación y vista responsiva.

### Sprint 7B — User Management, Institution Settings & `dev.ps1`
- **Gestión de usuarios (`GET /api/users`, `POST /api/users`, `PUT /api/users/{id}/role`, `PUT /api/users/{id}/status`, `Policies.AdminOnly`):**
  - `UserManagementService` + `UsersController`: listado sin N+1 (resolviendo roles en lote), creación con validación de contraseña de Identity y auditoría (`UserCreated`, `RoleAssigned`), cambio de rol (`RoleAssigned`) y activación/desactivación lógica (`IsActive`, `UserStatusChanged`) preservando la FK de `AuditLog` (`D-018`).
  - Protecciones server-side con `HTTP 409`: impide auto-modificar el propio rol, auto-desactivarse o dejar el sistema sin al menos un `Admin` activo.
  - `UsersPage.tsx` (`/users`) reemplaza al obsoleto `ModulePendingPage.tsx` (eliminado), con alta de cuentas, cambio de rol en línea, protección visual sobre la cuenta propia y confirmación explícita antes de desactivar.
- **Edición de `InstitutionSettings` y logotipo institucional (`D-007`, `D-014`):**
  - `PUT /api/institution-settings` (`AdminOnly`), `POST /api/institution-settings/logo` (`AdminOnly`, reutilizando `IPhotoStorageService`: validación por *magic bytes* JPEG/PNG/WebP, máx. 2 MB, fuera de `wwwroot`), y `GET /api/institution-settings/logo` (`[Authorize]`, `Cache-Control: private, no-store`, `X-Content-Type-Options: nosniff`).
  - Auditoría `InstitutionSettingsUpdated` y DTOs sin exponer rutas de disco (`HasLogo` + `LogoUrl`, `HasInstitutionLogo` + `InstitutionLogoUrl`).
  - Conectado el logotipo real cargado tanto en `IdCardStudioPage.tsx` (vista previa CR80) como en `CredentialCardService.cs` (PDF CR80 con `.FitArea()`, manteniendo el monograma como fallback).
  - `InstitutionSettingsPage.tsx` (`/settings`) convertida a formulario editable + vista previa y carga de logotipo con validación en cliente y servidor.
- **Script unificado de desarrollo (`dev.ps1`) y documentación:**
  - Creado `dev.ps1` en la raíz (compatible con Windows PowerShell 5.1) para levantar Backend (`http://localhost:5183`) y Frontend (`http://localhost:5173`) en un solo comando, respetando `D-013` (solo migra si se pasa `-Migrate`) y deteniendo ambos árboles de procesos limpiamente con `Ctrl+C`.
  - Actualizado `README.md` con estado del Sprint 7 e instrucciones de `.\dev.ps1`.
- **Pruebas:**
  - Backend: `DashboardAndAuditTests.cs` (2 pruebas) y `UserAndSettingsTests.cs` (2 pruebas) → `38` pruebas backend en total.
  - Frontend: `DashboardAndAuditFlow.test.tsx` (3 pruebas), `UsersAndSettingsFlow.test.tsx` (3 pruebas) y actualización de `IdCardStudio.test.tsx` (logo institucional) y `AuthFlow.test.tsx` → `28` pruebas Vitest en total.

## Files changed
- `Backend/StudentID.Core/DTOs/DashboardDtos.cs`, `AuditDtos.cs`, `UserDtos.cs` (nuevos)
- `Backend/StudentID.Core/DTOs/InstitutionSettingsDto.cs`, `CredentialCardDto.cs` (modificados)
- `Backend/StudentID.Core/Interfaces/IDashboardService.cs`, `IAuditService.cs`, `IUserManagementService.cs` (nuevos)
- `Backend/StudentID.Core/Interfaces/IInstitutionSettingsService.cs` (modificado)
- `Backend/StudentID.Infrastructure/Services/DashboardService.cs`, `AuditService.cs`, `UserManagementService.cs` (nuevos)
- `Backend/StudentID.Infrastructure/Services/InstitutionSettingsService.cs`, `CredentialCardService.cs` (modificados)
- `Backend/StudentID.Api/Controllers/DashboardController.cs`, `AuditController.cs`, `UsersController.cs` (nuevos)
- `Backend/StudentID.Api/Controllers/InstitutionSettingsController.cs`, `Backend/StudentID.Api/Program.cs` (modificados)
- `Backend/StudentID.Tests/DashboardAndAuditTests.cs`, `UserAndSettingsTests.cs` (nuevos)
- `Frontend/src/types/dashboard.ts`, `audit.ts`, `users.ts` (nuevos)
- `Frontend/src/types/auth.ts`, `credentials.ts`, `Frontend/src/services/api.ts`, `Frontend/src/App.tsx` (modificados)
- `Frontend/src/features/dashboard/DashboardPage.tsx`, `DashboardAndAuditFlow.test.tsx` (nuevos)
- `Frontend/src/features/audit/AuditHistoryPage.tsx` (nuevo)
- `Frontend/src/features/users/UsersPage.tsx`, `UsersAndSettingsFlow.test.tsx` (nuevos)
- `Frontend/src/features/settings/InstitutionSettingsPage.tsx` (modificado)
- `Frontend/src/features/credentials/IdCardStudioPage.tsx`, `IdCardStudio.test.tsx` (modificados)
- `Frontend/src/features/students/StudentDetailPage.tsx`, `Frontend/src/features/verification/VerificationResultCard.tsx`, `Frontend/src/features/auth/AuthFlow.test.tsx` (modificados)
- `Frontend/src/features/workspace/HomePage.tsx`, `ModulePendingPage.tsx` (eliminados)
- `dev.ps1` (nuevo)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-7.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`2.57 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 38, Omitido: 0, Total: 38` (`5 s`) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `Test Files 7 passed (7)`, `Tests 28 passed (28)` (`5.76 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `tsc -b && vite build` (`vite v8.4.4`): `43 modules transformed`, `✓ built in 259ms` |
| Parser AST PowerShell 5.1 sobre `dev.ps1` | Passed (exit 0) | `dev.ps1 syntax OK` (0 errores de sintaxis) |
| Smoke test real de `.\dev.ps1` (Backend + Frontend + limpieza de procesos) | Passed (exit 0) | `UI: 200` (`http://localhost:5173`), `API: 200 {"status":"ok"}` (`http://localhost:5183/api/health`) |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** Durante la validación de 7A, `DashboardAndAuditTests.Dashboard_CountsOnlyCurrentCredentialsPerStudent_AndEnforcesAuth` falló (`35/36`).
- **Evidence (command / output):** `System.InvalidOperationException: The LINQ expression '...OrderByDescending(a => new ProgramDistributionDto(...).StudentCount)' could not be translated.` en `DashboardService.cs:88`.
- **Root cause:** Se aplicó `.OrderByDescending(...)` después de proyectar a un record posicional (`ProgramDistributionDto`), lo que EF Core 10 no traduce a SQL.
- **Fix applied:** Se movió `.OrderByDescending(p => p.Students.Count).ThenBy(p => p.Name)` antes de `.Select(p => new ProgramDistributionDto(...))` en `Backend/StudentID.Infrastructure/Services/DashboardService.cs`.
- **Rerun result:** `dotnet test Backend/StudentID.slnx --no-build --no-restore` pasó `36/36` (`0` errores) al cierre de 7A y `38/38` al cierre de 7B.

### Failure 2
- **What failed:** En la primera corrida de Vitest de Sprint 7B, 2 pruebas de `Frontend/src/features/users/UsersAndSettingsFlow.test.tsx` fallaron (`26/28`).
- **Evidence (command / output):**
  1. `TestingLibraryElementError: Unable to find an element with the text: Tu cuenta.` en `lists users, protects self account...`.
  2. `TestingLibraryElementError: Unable to find an accessible element with the role "alert"` en `loads and updates InstitutionSettings...` al subir `logo.txt`.
- **Root cause:**
  1. `await screen.findByText('Ada Admin')` resolvió inmediatamente con el nombre del usuario autenticado en el pie de la barra lateral (`AppLayout`) antes de completarse `GET /api/users`.
  2. `userEvent.upload` aplica por defecto el atributo HTML `accept="image/jpeg,image/png,image/webp"` (`applyAccept: true`), descartando `logo.txt` antes de disparar el evento `change` del componente.
- **Fix applied:** Se esperó `await screen.findByText('Tu cuenta')` tras cargar la lista de usuarios y se inicializó `userEvent.setup({ applyAccept: false })` en la prueba de rechazo de tipo MIME en cliente.
- **Rerun result:** `npm --prefix Frontend test` pasó `7 passed (7)`, `28 passed (28)` (`5.76 s`), junto con `lint`, `typecheck` y `build` en verde.

### Failure 3
- **What failed:** Al ejecutar `.\dev.ps1` en la máquina del usuario, fallaron tanto `dotnet run` como `npm` al arrancar.
- **Evidence (command / output):** `La ruta de acceso al archivo proporcionada no existe: C:\Users\HP.` y `Unknown command: "VICTUS\Desktop\ProyectosWeb\StudentID\Frontend"`.
- **Root cause:** En Windows PowerShell 5.1, `Start-Process -ArgumentList @(...)` concatena los elementos con espacios sin entrecomillar rutas que contienen espacios (`C:\Users\HP VICTUS\...`).
- **Fix applied:** En `dev.ps1` se entrecomilló explícitamente `run --project "{0}"` para `dotnet` y se pasó `-WorkingDirectory $frontendDir` con `-ArgumentList 'run dev'` para `npm`, evitando pasar rutas con espacios por `--prefix`.
- **Rerun result:** Smoke test real de `.\dev.ps1` levantó ambos servidores sin errores (`UI: 200` en `http://localhost:5173` y `API: 200 {"status":"ok"}` en `http://localhost:5183/api/health`) y cerró limpiamente ambos árboles de procesos.

## Outstanding issues
- La revisión de `Microsoft.NET.Test.Sdk` (`17.14.1`), `AllowedHosts`, pruebas Playwright E2E, accesibilidad y builds de producción Release corresponden al Sprint 8.

## Security review
- **Findings:**
  - `/api/dashboard` y `/api/audit` exigen `Policies.StudentManagement` (`Verifier` → `403`, anónimo → `401`).
  - `AuditService` impone la restricción de `Registrar` (`D-009`) en el servidor: nunca retorna `CredentialVerified`, `User`, `Role` ni `InstitutionSettings` aunque se soliciten por query string.
  - `/api/users` y `GET`/`PUT`/`POST` de `/api/institution-settings` exigen `Policies.AdminOnly` (`Registrar` y `Verifier` → `403`, anónimo → `401`).
  - `GET /api/institution-settings/logo` exige `[Authorize]` y responde con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.
  - No se exponen entidades EF Core, hashes de contraseña ni rutas de disco (`LogoPath` fue reemplazado por `HasLogo` + `LogoUrl`).
  - La carga del logotipo valida *magic bytes* reales (JPEG/PNG/WebP), máximo 2 MB y almacena fuera de `wwwroot` (`App_Data/photos`).
  - `UserManagementService` bloquea en servidor con `HTTP 409` la auto-modificación de rol, la auto-desactivación y dejar el sistema sin `Admin` activo.
- **Mitigations:** Todas las mutaciones (`POST`/`PUT`) exigen cookie `HttpOnly` + cabecera `X-CSRF-TOKEN` y producen registros de auditoría persistentes sin secretos.
- **Remaining risks:** Revisar endurecimiento de cabeceras HTTP, `AllowedHosts`, dependencias y flujo completo en navegador real durante Sprint 8.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Metrics use real database information (`D-013` current credential only) | Passed | `DashboardAndAuditTests.Dashboard_CountsOnlyCurrentCredentialsPerStudent_AndEnforcesAuth` + `DashboardAndAuditFlow.test.tsx` |
| Audit history is persistent with filters and pagination | Passed | `DashboardAndAuditTests.AuditHistory_EnforcesRegistrarRestrictions_AndSupportsFiltersAndPagination` + `DashboardAndAuditFlow.test.tsx` |
| Role restrictions are respected (`D-009`, `AdminOnly`) | Passed | `DashboardAndAuditTests` (`Verifier` 403, `Registrar` filtrado en backend) + `UserAndSettingsTests` (`Registrar`/`Verifier` 403 en `/api/users` y `/api/institution-settings`) |
| User management (list, create, role, logical deactivate, last-admin guard) | Passed | `UserAndSettingsTests.Users_CrudRoleStatus_AndLastAdminGuards_WorkAndAudit` + `UsersAndSettingsFlow.test.tsx` |
| Institution settings editing & logo reflected in CR80 preview and PDF (`D-007`) | Passed | `UserAndSettingsTests.InstitutionSettings_UpdateAndLogoUpload_ReflectInCardAndPdf` + `UsersAndSettingsFlow.test.tsx` + `IdCardStudio.test.tsx` |

## Questions raised to the user
- Ninguna ambigüedad nueva en el Sprint 7.

## Next sprint proposal
- **Scope:** **Sprint 8 — Quality Assurance, E2E & Release Readiness** (sugerido en 2 sub-tareas revisables **8A** y **8B** dentro de la rama `sprint-8-qa-release`):
  - **8A (Pruebas Playwright E2E + Auditoría técnica):**
    1. Instalar y configurar Playwright en `Frontend/` (o carpeta E2E dedicada) y ejecutar el recorrido end-to-end completo de 11 pasos del `MASTER_PROMPT.md` sobre el Backend + Frontend reales con SQLite.
    2. Inspeccionar diseño responsivo (`320 px`, móvil, tablet y escritorio), accesibilidad (foco, etiquetas, contrastes, landmarks) y revisar seguridad (`AllowedHosts`, cabeceras, CORS, cookies, CSRF, secretos, dependencias NuGet/npm incluyendo `Microsoft.NET.Test.Sdk`).
  - **8B (Correcciones QA + Builds Release + Cierre):**
    1. Corregir hallazgos confirmados de 8A.
    2. Ejecutar toda la batería (xUnit + Vitest + Playwright), compilar builds de producción (`dotnet publish -c Release`, `npm --prefix Frontend run build`) y completar la documentación final en `README.md` y `docs/sprint-reports/sprint-8.md`.
- **Expected changes:** Configuración y specs de Playwright, posibles ajustes menores de UI/seguridad/configuración, actualización de `README.md` y `docs/sprint-reports/sprint-8.md`.
- **Risks:** La ejecución de Playwright requiere levantar Backend y Frontend contra SQLite en limpio y contar con el navegador Chromium descargado localmente (fuera del sandbox).

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
