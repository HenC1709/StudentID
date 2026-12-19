# Sprint 1 — Report

**Sprint:** 1 — Backend Foundation
**Date:** 2026-12-18
**Status:** Completed
**Approved by user before starting:** Yes ("Sprint 1 aprobado con estos ajustes: ...")

## Implemented
- Añadidos `.agents/` y `skills-lock.json` a `.gitignore`. *(Aviso: ambos ya estaban versionados en el commit `2d3e311`; no se ejecutó `git rm --cached` sin permiso.)*
- Instalado `dotnet-ef` `10.0.16` como herramienta **local** mediante manifiesto `dotnet-tools.json` (no global).
- Instalados `Microsoft.EntityFrameworkCore.Sqlite` `10.0.16` (`StudentID.Infrastructure`) y `Microsoft.EntityFrameworkCore.Design` `10.0.16` (`StudentID.Api`, `PrivateAssets="all"`). `Microsoft.NET.Test.Sdk` permanece en `17.14.1` según lo solicitado.
- Creadas las entidades de dominio y enum en `StudentID.Core` (sin lógica de negocio ni servicios):
  - `CredentialStatus`: `Active`, `Suspended`, `Revoked`, `Superseded` (`Expired` sigue siendo derivado).
  - `AcademicProgram`: `Id`, `Code` (único), `Name`, `IsActive`, `CreatedAt`, `UpdatedAt`.
  - `InstitutionSettings`: fila única (`Id = 1` con `CHECK`), `InstitutionName`, `LogoPath`, `VerificationInstructions`, `DefaultCredentialValidityMonths` (`> 0`), `UpdatedAt`.
  - `Student`: incluye `IsActive` y `DeactivatedAt` (`D-005`), `StudentCode` único, `DocumentNumber` único, `Email` **no único** (`D-008`), FK `ProgramId` (`RESTRICT`).
  - `Credential`: `CredentialNumber` único, `VerificationToken` único, `Status` persistido como texto con `CHECK`, `ReplacedByCredentialId` (`FK RESTRICT` + `CHECK` anti-autorreferencia), `CHECK ExpiresAt > IssuedAt`, índice único filtrado `IX_Credentials_StudentId_Current` por `StudentId` donde `Status IN ('Active', 'Suspended')` (`D-006`).
  - `AuditLog`: `ActorUserId` (`string?`, max `450`) **sin FK** por ahora, `Action`, `EntityType`, `EntityId?`, `Timestamp`, `PreviousValues?`, `NewValues?`, con índices de consulta.
- Configurado `StudentDbContext` en `StudentID.Infrastructure/Persistence/StudentDbContext.cs` con conversores globales `DateTime`/`DateTime?` a UTC.
- Configurada la cadena de conexión SQLite en `Backend/StudentID.Api/appsettings.json` (`Data Source=App_Data/studentid.db`, resuelta contra `ContentRootPath` en `Program.cs`, sin `EnsureCreated()` ni `Migrate()` al arrancar). La carpeta `Backend/StudentID.Api/App_Data/` ya está ignorada en `.gitignore`.
- Generada y aplicada manualmente la migración inicial `20261219001444_InitialCreate` (con semilla determinista únicamente para la fila única `InstitutionSettings` `Id = 1`, `Northbridge Institute`).
- Añadidas 8 pruebas de integración en `Backend/StudentID.Tests/PersistenceTests.cs` contra SQLite real en archivo temporal (migrado con `Database.Migrate()`), cubriendo restricciones únicas, índice único filtrado, `CHECK`, FK `RESTRICT`, `AuditLog` sin FK y persistencia tras reiniciar el contexto (`ClearAllPools()` + nueva instancia de `StudentDbContext`) verificando `DateTimeKind.Utc`.
- Actualizado `README.md` con `dotnet tool restore`, ruta del archivo SQLite, comandos manuales de migración y versiones exactas.

## Files changed
- `.gitignore` (modificado: `.agents/` y `skills-lock.json`)
- `dotnet-tools.json` (nuevo: `dotnet-ef` `10.0.16`)
- `README.md` (modificado)
- `Backend/StudentID.Api/Program.cs`, `StudentID.Api.csproj`, `appsettings.json`
- `Backend/StudentID.Core/Enums/CredentialStatus.cs` (nuevo)
- `Backend/StudentID.Core/Entities/AcademicProgram.cs`, `InstitutionSettings.cs`, `Student.cs`, `Credential.cs`, `AuditLog.cs` (nuevos)
- `Backend/StudentID.Infrastructure/StudentID.Infrastructure.csproj`
- `Backend/StudentID.Infrastructure/Persistence/StudentDbContext.cs` (nuevo)
- `Backend/StudentID.Infrastructure/Persistence/Migrations/20261219001444_InitialCreate.cs`, `20261219001444_InitialCreate.Designer.cs`, `StudentDbContextModelSnapshot.cs` (nuevos)
- `Backend/StudentID.Tests/PersistenceTests.cs` (nuevo)
- `docs/sprint-reports/sprint-1.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet restore Backend/StudentID.slnx` | Passed (exit 0) | Restaurado correctamente tras fijar versiones `10.0.16` |
| `dotnet build Backend/StudentID.slnx --no-restore` (fuera del sandbox, sin `-m:1`) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`1.20 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (fuera del sandbox, sin `-m:1`) | Passed (exit 0) | `Superado: 9, Error: 0, Omitido: 0, Total: 9` (`1 s`) |
| `dotnet tool run dotnet-ef migrations add InitialCreate --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api --output-dir Persistence/Migrations --no-build` | Passed (exit 0) | Generó `20261219001444_InitialCreate` |
| `dotnet tool run dotnet-ef database update --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api --no-build` | Passed (exit 0) | Aplicó `20261219001444_InitialCreate` y creó `Backend/StudentID.Api/App_Data/studentid.db` |
| Probe en vivo `GET http://127.0.0.1:5183/api/health` | Passed (exit 0) | `STATUS:200`, `BODY:{"status":"ok"}`, `DB_UNCHANGED:True` |
| `git check-ignore -v Backend/StudentID.Api/App_Data/studentid.db` | Passed (exit 0) | Ignorado por `.gitignore:12:Backend/StudentID.Api/App_Data/` |
| `npm run lint` / `npm run build` | Not tested | `Frontend/` no tuvo cambios en Sprint 1 |
| `npm test` | Not tested | `Vitest` no está instalado aún (`D-002`) |

**Respuesta sobre `-m:1`:** No es necesario en el entorno PowerShell real del usuario. Solo falla dentro del sandbox de ejecución de esta herramienta (donde los named pipes de MSBuild/Roslyn están bloqueados). Fuera del sandbox, `dotnet build` y `dotnet test` pasan sin `-m:1`.

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`) falló dentro del sandbox.
- **Evidence (command / output):** `ERROR al compilar. 0 Advertencia(s) 0 Errores` (exit 1, `4.25 s`).
- **Root cause:** Restricción del sandbox de Windows sobre named pipes para MSBuild multi-proceso / servidor Roslyn.
- **Fix applied:** Se ejecutó `dotnet build` sin `-m:1` fuera del sandbox para verificar que la solución no depende del flag.
- **Rerun result:** `Compilación correcta. 0 Advertencia(s) 0 Errores` (`2.14 s` inicial, `1.20 s` final).

### Failure 2
- **What failed:** `dotnet tool run dotnet-ef database update ... --no-build` no encontró la migración recién creada.
- **Evidence (command / output):** `No migrations were found in assembly 'StudentID.Infrastructure'.`
- **Root cause:** Se pasó `--no-build` inmediatamente después de `migrations add InitialCreate`, antes de recompilar `StudentID.Infrastructure.dll`.
- **Fix applied:** Se recompiló la solución (`dotnet build Backend/StudentID.slnx --no-restore`) y se re-ejecutó `database update`.
- **Rerun result:** `Applying migration '20261219001444_InitialCreate'. ... Done.` y se creó `Backend/StudentID.Api/App_Data/studentid.db`.

### Failure 3
- **What failed:** `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`) terminó con exit 1 dentro del sandbox.
- **Evidence (command / output):** Exit 1 tras `database update` (sin salida de xUnit).
- **Root cause:** Misma limitación de MSBuild multi-proceso dentro del sandbox.
- **Fix applied:** Se re-ejecutó `dotnet test Backend/StudentID.slnx --no-build --no-restore` sin `-m:1` fuera del sandbox.
- **Rerun result:** Ejecutó las 9 pruebas (`8/9` en ese primer intento; ver Failure 4).

### Failure 4
- **What failed:** La prueba `Student_ProgramForeignKeyRestrict_RejectsOrphanAndDelete` falló.
- **Evidence (command / output):** `System.InvalidOperationException : The association between entity types 'AcademicProgram' and 'Student' has been severed...` (`Con error: 1, Superado: 8, Total: 9`).
- **Root cause:** `program` y `student` seguían rastreados en el mismo `ChangeTracker`, por lo que `db.AcademicPrograms.Remove(program)` lanzó `InvalidOperationException` en memoria antes de enviar el `DELETE` a SQLite.
- **Fix applied:** En `PersistenceTests.cs` se llamó a `db.ChangeTracker.Clear()` y se volvió a cargar `detachedProgram` antes de ejecutar `Remove` + `SaveChangesAsync()`.
- **Rerun result:** `Compilación correcta. 0 Advertencia(s) 0 Errores` y `Correctas! - Con error: 0, Superado: 9, Omitido: 0, Total: 9` (`1 s`).

## Outstanding issues
- `.agents/` y `skills-lock.json` fueron agregados a `.gitignore`, pero como ya estaban versionados en el commit `2d3e311`, Git seguirá rastreándolos hasta ejecutar `git rm -r --cached .agents skills-lock.json`.
- `Microsoft.NET.Test.Sdk` permanece en `17.14.1` (revisión diferida al Sprint 8).
- Aún no hay autenticación, roles, endpoints CRUD ni `Identity` (corresponden a Sprints 2+).

## Security review
- **Findings:** No se exponen entidades EF Core ni datos sensibles por API (solo existe `GET /api/health`). La base de datos SQLite vive fuera de `wwwroot` (`Backend/StudentID.Api/App_Data/studentid.db`) y está ignorada en `.gitignore`.
- **Mitigations:** Integridad referencial y restricciones críticas aplicadas a nivel de base de datos (`UNIQUE`, índice filtrado `IX_Credentials_StudentId_Current`, `CHECK` de rango de fechas, estado, fila única y vigencia positiva, `ON DELETE RESTRICT`). No se recrea la BD ni se auto-migra al arrancar.
- **Remaining risks:** Sin autenticación/autorización ni protección CSRF aún (Sprint 2). `AllowedHosts: "*"` en `appsettings.json` (pendiente para endurecimiento de producción).

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Database initializes correctly | Passed | `dotnet tool run dotnet-ef database update` creó `Backend/StudentID.Api/App_Data/studentid.db` con las 5 tablas y semilla `InstitutionSettings` `Id = 1` |
| Migrations apply successfully | Passed | `20261219001444_InitialCreate` aplicada en BD real y en las 8 pruebas de `PersistenceTests` |
| Constraints work | Passed | `PersistenceTests` (únicos `StudentCode`/`DocumentNumber`/`CredentialNumber`/`VerificationToken`, `Email` duplicado permitido, índice filtrado `Active`/`Suspended`, `CHECK`, FK `RESTRICT`, `AuditLog` sin FK) — 9/9 |
| Data persists after restarting the API/context | Passed | `Data_PersistsAcrossDbContextRestart_WithUtcTimestamps` (`ClearAllPools()` + nuevo `StudentDbContext`) + probe en vivo `DB_UNCHANGED:True` |

## Questions raised to the user
- ¿Ejecuto `git rm -r --cached .agents skills-lock.json` para dejar de rastrearlos en Git (manteniendo los archivos en disco)?

## Next sprint proposal
- **Scope:** Sprint 2 — Authentication and Authorization (ASP.NET Core Identity, roles `Admin`, `Registrar`, `Verifier`, cookies `HttpOnly` + `SameSite` + CSRF, rate limiting en login, bootstrap en `Development` con `dotnet user-secrets`, login y navegación por rol en frontend).
- **Tasks:**
  1. Integrar `ASP.NET Core Identity` en `StudentDbContext` (`IdentityDbContext`) y añadir migración de tablas Identity + FK opcional de `AuditLog.ActorUserId`.
  2. Crear roles `Admin`, `Registrar` y `Verifier` y bootstrap de `Admin` solo en `Development` vía `dotnet user-secrets` (`D-011`).
  3. Implementar endpoints de autenticación (`/api/auth/login`, `/api/auth/logout`, `/api/auth/me`, token antiforgery/CSRF) con cookies `HttpOnly` + `SameSite` y rate limiting de 5/min por IP+email (`D-015`).
  4. Proteger endpoints por rol en backend y configurar pantalla de login + rutas protegidas y navegación por rol en `Frontend/`.
  5. Añadir pruebas backend de login, `401`, `403`, CSRF y rate limiting.
- **Expected changes:** `StudentID.Infrastructure` (Identity + migración), `StudentID.Api` (auth, CSRF, rate limit, bootstrap dev), `StudentID.Tests`, `Frontend/src/` (contexto/servicio de auth, login, rutas por rol), `README.md`.
- **Risks:** Verificar compatibilidad de `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.16`; diseñar CSRF correctamente entre Vite proxy (`localhost:5173`) y API (`localhost:5183`); evitar filtrar existencia de correos en errores de login.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**

## Human interventions
- 2026-12-19: Removed a duplicate .gitignore entry manually (not done by the model).
