# Sprint 2 — Report

**Sprint:** 2 — Authentication and Authorization
**Date:** 2026-12-19
**Status:** Completed
**Approved by user before starting:** Yes ("apruebo tus 4 sugerencias")

## Implemented
- Limpiado `.gitignore` en la raíz (eliminados duplicados y `*.sln` heredado de Vite).
- Actualizado `docs/DECISIONS.md`: `outcome = "student_inactive"` en `D-005`/`D-010`, token `--color-border: #E1E4E8` (`D-017`), `ApplicationUser` con `FullName`/`IsActive`/`CreatedAt` y `Vitest` + React Testing Library desde Sprint 2 (`D-018`).
- Integrado **ASP.NET Core Identity** (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.16`) con `ApplicationUser` y `StudentDbContext : IdentityDbContext<ApplicationUser>`, añadiendo FK opcional `AuditLog.ActorUserId` → `AspNetUsers.Id` (`ON DELETE RESTRICT`).
- Generada y aplicada manualmente la migración `20261219215236_AddIdentityAndAuditActorFk` (sin cambios destructivos ni auto-migración al arrancar).
- Implementados roles `Admin`, `Registrar` y `Verifier`, políticas de autorización (`AdminOnly`, `StudentManagement`, `CredentialVerification` respetando `D-001`), y `IdentitySeeder.SeedDevelopmentAsync` (solo `Development`, idempotente, lee `BootstrapAdmin` desde `dotnet user-secrets` según `D-011`, nunca crea/migra la BD ni guarda contraseñas en auditoría).
- Inicializado `UserSecretsId` en `Backend/StudentID.Api/StudentID.Api.csproj`.
- Implementados cookies `HttpOnly` + `SameSite=Lax` + respuestas API `401`/`403` (sin redirecciones `302` a `/Account/Login`), middleware global `CsrfValidationMiddleware` (`X-CSRF-TOKEN` en métodos no seguros bajo `/api`), y `LoginRateLimiter` (`5` intentos/minuto por `IP + email`, `D-015`).
- Implementados controladores delgados y servicios (`IAuthService`, `IInstitutionSettingsService`):
  - `GET /api/auth/csrf`, `POST /api/auth/login`, `POST /api/auth/logout`, `GET /api/auth/me`.
  - `GET /api/institution-settings` protegido con `[Authorize(Policy = Policies.AdminOnly)]` devolviendo `InstitutionSettingsDto` (sin exponer entidad EF Core).
- Implementada autenticación y navegación por rol en `Frontend/`:
  - Cliente API con `credentials: 'include'` y gestión automática de `X-CSRF-TOKEN`.
  - `AuthProvider`, `LoginPage` (validación, errores `401`/`429`, estado de carga y `returnTo` seguro), `ProtectedRoute` (redirección a `/login` y pantalla `HTTP 403` ante acceso directo fuera de rol), `AppLayout` responsivo con navegación filtrada por rol, `HomePage`, `InstitutionSettingsPage` (Admin) y vistas informativas de módulos futuros sin datos falsos ni botones muertos.
- Configurados `Vitest` `5.1.2` + `React Testing Library` `16.3.3` + `jsdom` `31.3.0` y 5 pruebas en `Frontend/src/features/auth/AuthFlow.test.tsx`.
- Actualizadas pruebas de persistencia en `PersistenceTests.cs` para validar la nueva FK de `AuditLog.ActorUserId` y añadidas 9 pruebas de integración en `AuthTests.cs` (`18` pruebas backend en total).
- Actualizado `README.md` con bootstrap mediante `dotnet user-secrets`, árbol actualizado, `npm test` y versiones exactas.

## Files changed
- `.gitignore` (limpieza de duplicados y `*.sln`)
- `docs/DECISIONS.md` (actualizado: `D-005`, `D-010`, `D-017`, `D-018`)
- `README.md` (actualizado)
- `Backend/StudentID.Core/Constants/Roles.cs`, `Policies.cs` (nuevos)
- `Backend/StudentID.Core/DTOs/AuthDtos.cs`, `InstitutionSettingsDto.cs` (nuevos)
- `Backend/StudentID.Core/Interfaces/IAuthService.cs`, `IInstitutionSettingsService.cs` (nuevos)
- `Backend/StudentID.Infrastructure/StudentID.Infrastructure.csproj` (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.16`, `FrameworkReference` `Microsoft.AspNetCore.App`)
- `Backend/StudentID.Infrastructure/Identity/ApplicationUser.cs`, `AuthService.cs`, `LoginRateLimiter.cs`, `IdentitySeeder.cs` (nuevos)
- `Backend/StudentID.Infrastructure/Services/InstitutionSettingsService.cs` (nuevo)
- `Backend/StudentID.Infrastructure/Persistence/StudentDbContext.cs` (actualizado a `IdentityDbContext<ApplicationUser>`)
- `Backend/StudentID.Infrastructure/Persistence/Migrations/20261219215236_AddIdentityAndAuditActorFk.cs`, `.Designer.cs`, `StudentDbContextModelSnapshot.cs`
- `Backend/StudentID.Api/StudentID.Api.csproj` (`UserSecretsId`), `Program.cs`, `Middleware/CsrfValidationMiddleware.cs`, `Controllers/AuthController.cs`, `Controllers/InstitutionSettingsController.cs`
- `Backend/StudentID.Tests/PersistenceTests.cs` (actualizado), `AuthTests.cs` (nuevo)
- `Frontend/package.json`, `package-lock.json`, `vite.config.ts`, `src/test/setup.ts`, `src/types/auth.ts`, `src/services/api.ts`, `src/context/authContext.ts`, `src/context/AuthProvider.tsx`, `src/routes/navigation.ts`, `src/routes/ProtectedRoute.tsx`, `src/layouts/AppLayout.tsx`, `src/features/auth/LoginPage.tsx`, `src/features/auth/AuthFlow.test.tsx`, `src/features/workspace/HomePage.tsx`, `src/features/workspace/ModulePendingPage.tsx`, `src/features/settings/InstitutionSettingsPage.tsx`, `src/App.tsx`, `src/main.tsx`
- `docs/sprint-reports/sprint-2.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet restore Backend/StudentID.slnx` | Passed (exit 0) | Restaurado con `Identity.EntityFrameworkCore` `10.0.16` |
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`1.18 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 18, Omitido: 0, Total: 18` (`3 s`) |
| `dotnet tool run dotnet-ef migrations add AddIdentityAndAuditActorFk ... --no-build` | Passed (exit 0) | Generó `20261219215236_AddIdentityAndAuditActorFk` |
| `dotnet tool run dotnet-ef database update ... --no-build` | Passed (exit 0) | Aplicó `InitialCreate` y `AddIdentityAndAuditActorFk` sobre BD limpia (`DB_EXISTS_AFTER_TESTS:False` → `DB_EXISTS_AFTER_MIGRATE:True`) |
| Probe en vivo API (`curl.exe` contra `http://localhost:5183`) | Passed (exit 0) | `HEALTH:200`, `ME:401`, `SETTINGS:401` |
| `npm --prefix Frontend install -D vitest ...` | Passed (exit 0) | `added 64 packages, and audited 246 packages in 6s`, `found 0 vulnerabilities` |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni warnings |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `1 passed (1)`, `Tests 5 passed (5)` (`3.25 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 164ms` (`31 modules transformed`) |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** `AuthTests.IdentitySeeder_BootstrapsRolesAndInitialAdminIdempotently_WithoutLeakingPassword` falló en el primer intento (`17/18`).
- **Evidence (command / output):** `Assert.Single() Failure: The collection contained 2 items. Collection: [admin@northbridge.edu, csrf-check@northbridge.edu]`.
- **Root cause:** En `Backend/StudentID.Api/Program.cs`, `builder.Configuration.GetConnectionString("DefaultConnection")` se evaluaba antes de `builder.Build()`, es decir antes de que `WebApplicationFactory.ConfigureAppConfiguration(...)` aplicara la ruta SQLite temporal de cada prueba. Todas las pruebas de `AuthTests` estaban escribiendo en el archivo real `App_Data/studentid.db`.
- **Fix applied:** Se migró el registro de `StudentDbContext` en `Program.cs` a la sobrecarga `AddDbContext<StudentDbContext>((serviceProvider, options) => ...)` que resuelve `IConfiguration` e `IHostEnvironment` desde DI tras construir la configuración. Además se limpió el `App_Data/studentid.db` contaminado y se volvió a crear limpiamente con `dotnet tool run dotnet-ef database update`.
- **Rerun result:** `dotnet test Backend/StudentID.slnx --no-build --no-restore` pasó `18/18` (`0` errores) y se verificó `DB_EXISTS_AFTER_TESTS:False` tras correr las pruebas.

### Failure 2
- **What failed:** El primer probe en vivo con `Invoke-WebRequest` dentro del sandbox falló (`API did not respond` / `Error interno Win32 "Acceso denegado" 0x5 al leer el búfer de salida de la consola`).
- **Evidence (command / output):** `Invoke-WebRequest : Error interno Win32 "Acceso denegado" 0x5 al leer el búfer de salida de la consola` y en el log del servidor: `Microsoft.AspNetCore.DataProtection.KeyManagement.KeyRingProvider` `UnauthorizedAccessException` al intentar escribir en `%LOCALAPPDATA%` dentro del sandbox.
- **Root cause:** Dos restricciones exclusivas del sandbox de Windows: (1) la barra de progreso de `Invoke-WebRequest` en PowerShell 5.1 sin consola interactiva; (2) denegación de escritura en `%LOCALAPPDATA%` para DataProtection dentro del sandbox (en Windows normal funciona con DPAPI; no se degradó la protección DPAPI).
- **Fix applied:** Se repitió el probe en vivo usando `curl.exe` para validar los códigos HTTP reales (`/api/health`, `/api/auth/me`, `/api/institution-settings`), mientras que el flujo completo de cookies + CSRF queda cubierto por `AuthTests` (`WebApplicationFactory`, `18/18`).
- **Rerun result:** `HEALTH:200`, `ME:401`, `SETTINGS:401` (exit `0`).

## Outstanding issues
- El renderizado visual interactivo del login/sidebar en un navegador real (y viewport `320 px`) no se probó manualmente en esta sesión; la verificación en navegador real y pruebas E2E con Playwright corresponden al Sprint 8.
- `Microsoft.NET.Test.Sdk` sigue en `17.14.1` (revisión diferida al Sprint 8 según instrucción del usuario).
- `AllowedHosts: "*"` en `appsettings.json` (revisión para endurecimiento de producción en Sprint 8).

## Security review
- **Findings:**
  - Contraseñas gestionadas con hashing y `Lockout` de ASP.NET Core Identity (5 intentos fallidos → 15 min).
  - Sesión con cookie `StudentID.Auth` (`HttpOnly`, `SameSite=Lax`, `SecurePolicy=SameAsRequest`), retornando `401`/`403` JSON/HTTP sin redirecciones HTML.
  - Protección CSRF (`X-CSRF-TOKEN` + cookie `HttpOnly` `StudentID.Antiforgery`) aplicada a toda solicitud no segura bajo `/api/*` mediante `CsrfValidationMiddleware`.
  - Rate limiting de login (`5/min` por `IP + email`, `D-015`) probado en `AuthTests`.
  - Mensajes de error genéricos en login para correo inexistente, contraseña inválida y cuenta `IsActive = false` (sin enumeración de usuarios).
  - Cuentas desactivadas (`IsActive = false`) son rechazadas inmediatamente también en `GET /api/auth/me`, cerrando su sesión.
  - Bootstrap del `Admin` inicial restringido a `Development` vía `dotnet user-secrets` (`D-011`); nunca guarda contraseñas en `AuditLog`.
  - `getSafeReturnPath` bloquea redirecciones abiertas (`//...`, URLs externas) tras iniciar sesión.
  - `npm install` reportó `0 vulnerabilities`; NuGet reportó `0` vulnerabilidades en `Identity.EntityFrameworkCore` `10.0.16`.
- **Mitigations:** Todas las reglas de autorización y validación viven en backend; DTOs estrictos en todas las respuestas API (`CurrentUserResponse`, `InstitutionSettingsDto`, `CsrfTokenResponse`, `ApiErrorResponse`).
- **Remaining risks:** En despliegue con reverse proxy en producción habrá que configurar `ForwardedHeaders` para que `RemoteIpAddress` refleje la IP real del cliente en `LoginRateLimiter` (no aplica en MVP local de Windows) y restringir `AllowedHosts`.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Login works | Passed | `AuthTests.Login_AndLogout_ManageHttpOnlyCookieAndSession` (`200`, cookie `HttpOnly` + `SameSite=Lax`, `/api/auth/me` `200`, logout `204`) + `AuthFlow.test.tsx` |
| Unauthorized users receive HTTP 401 | Passed | `AuthTests.ProtectedEndpoints_Return401WithoutRedirect_WhenUnauthenticated` + probe en vivo (`ME:401`, `SETTINGS:401`) |
| Unauthorized roles receive HTTP 403 | Passed | `AuthTests.AdminOnlyEndpoint_Returns200ForAdmin_And403ForRegistrarAndVerifier` + `AuthorizationPolicies_EnforceD001AndRoleMatrix` |
| Direct URL navigation cannot bypass backend authorization | Passed | `AuthTests` (`401`/`403` en backend sin depender del frontend) + `AuthFlow.test.tsx` (redirección a `/login` desde `/verify/:token` sin sesión y bloqueo `HTTP 403` para `Registrar` en `/verify/:token`) |
| Login rate limit (`5/min` per IP+email) & CSRF enforced | Passed | `AuthTests.Login_RateLimit_BlocksSixthAttemptPerIpAndEmail` (`429` + `Retry-After`) y `Login_WithoutCsrfToken_Returns400` (`400`) |

## Questions raised to the user
- Ninguna ambigüedad nueva durante Sprint 2 (las 4 decisiones previas quedaron confirmadas y registradas en `docs/DECISIONS.md`).

## Next sprint proposal
- **Scope:** Sprint 3 — Student Management (CRUD completo de estudiantes, gestión de `AcademicProgram`, validación backend/frontend, carga segura de fotografías `D-014`, búsqueda, filtros por programa y estado de credencial, paginación y eventos de auditoría).
- **Tasks:**
  1. Implementar servicio y endpoints de `AcademicProgram` (listado para `Admin`/`Registrar`, creación/edición/activación para `Admin`).
  2. Implementar `StudentService` y `StudentsController` (`[Authorize(Policy = Policies.StudentManagement)]`): alta con generación única `STU-YYYY-NNNN` (`D-008`), edición, desactivación lógica (`IsActive = false`, `DeactivatedAt = UtcNow`, sin borrado físico), rechazo de `DocumentNumber` duplicado, búsqueda, filtros (programa, estado de credencial, activos/inactivos) y paginación real en SQLite.
  3. Implementar subida y lectura segura de fotografías (`D-014`: validación de extensión + *magic bytes* JPEG/PNG/WebP, máx. 2 MB, almacenamiento fuera de `wwwroot` en `App_Data/photos`, endpoint autenticado para servirlas).
  4. Registrar eventos en `AuditLog` (`StudentCreated`, `StudentUpdated`, `StudentDeactivated`) con actor autenticado y valores previos/nuevos sin datos innecesarios.
  5. Implementar vistas y formularios en `Frontend/src/features/students/` (listado paginado con búsqueda/filtros, alta, detalle, edición, desactivación con confirmación y subida de foto) + pruebas backend (xUnit) y frontend (Vitest + RTL).
- **Expected changes:** `StudentID.Core` (DTOs/interfaces de `Student` y `AcademicProgram`), `StudentID.Infrastructure` (servicios de estudiantes, programas, fotos y auditoría), `StudentID.Api` (`StudentsController`, `ProgramsController`), `StudentID.Tests` (`StudentTests.cs`), `Frontend/src/features/students/` y pruebas Vitest, `README.md` y `docs/sprint-reports/sprint-3.md`.
- **Risks:** Garantizar concurrencia/unicidad al generar `STU-YYYY-NNNN`; validar *magic bytes* reales de imágenes (no confiar solo en `Content-Type` ni extensión); evitar path traversal en rutas de fotos; mantener la política de que `Verifier` nunca pueda acceder a `/api/students` (`403`).

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
