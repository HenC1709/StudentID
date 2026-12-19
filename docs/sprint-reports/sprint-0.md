# Sprint 0 — Report

**Sprint:** 0 — Foundation
**Date:** 2026-12-18
**Status:** Completed
**Approved by user before starting:** Yes ("Aprobado el Sprint 0 únicamente. Vitest NO entra en el Sprint 0. Endpoint de salud: GET /api/health.")

## Implemented
- Registradas las decisiones `D-001` a `D-016` en `docs/DECISIONS.md`.
- Reorganizada la documentación: `AGENTS.md` movido a la raíz, `docs/sprint-report-template.md` movido a `docs/`, eliminada la copia desactualizada `docs/sprint-reports/evaluation-rubric.md` (se conservó `docs/evaluation-rubric.md`, alineada con `D-001`).
- Creada la solución backend `Backend/StudentID.slnx` (`net10.0`) con los cuatro proyectos: `StudentID.Api`, `StudentID.Core`, `StudentID.Infrastructure` y `StudentID.Tests`.
- Implementado `GET /api/health` devolviendo HTTP `200` con `{"status":"ok"}`, más política CORS basada en `Frontend:BaseUrl` (`appsettings.Development.json`: `http://localhost:5173`).
- Añadida prueba de integración real `HealthEndpointTests.GetHealth_ReturnsOkWithOkStatus` usando `Microsoft.AspNetCore.Mvc.Testing` (`10.0.16`).
- Creado `Frontend/` con React `19.3.1`, TypeScript `6.0.3`, Vite `8.4.4`, Tailwind CSS `4.3.5` (`@tailwindcss/vite`), React Router `7.18.8` y ESLint `10.17.0` (flat config). **Vitest excluido** según `D-002`.
- Configurados los tokens de diseño de `MASTER_PROMPT.md` §6 en `Frontend/src/index.css` mediante `@theme`.
- Creada vista mínima de Sprint 0 en `Frontend/src/App.tsx` que consulta `/api/health` a través del proxy de Vite con estados de carga, éxito y error.
- Creados `.gitignore` y `README.md` con instrucciones PowerShell reproducibles y versiones exactas resueltas.
- Limpiados archivos residuales de plantilla (`Class1.cs`, `UnitTest1.cs`, `WeatherForecast`, `.oxlintrc.json`, `App.css`, `src/assets/`, `Frontend/public/`, `Frontend/README.md`).

## Files changed
- `AGENTS.md` (movido desde `docs/sprint-reports/AGENTS.md`)
- `docs/sprint-report-template.md` (movido desde `docs/sprint-reports/sprint-report-template.md`)
- `docs/sprint-reports/evaluation-rubric.md` (eliminado por ser versión anterior a `D-001`)
- `docs/DECISIONS.md` (nuevo)
- `docs/sprint-reports/sprint-0.md` (nuevo)
- `.gitignore` (nuevo)
- `README.md` (nuevo)
- `Backend/StudentID.slnx` (nuevo)
- `Backend/StudentID.Api/Program.cs`, `StudentID.Api.csproj`, `StudentID.Api.http`, `appsettings.json`, `appsettings.Development.json`, `Properties/launchSettings.json`
- `Backend/StudentID.Core/StudentID.Core.csproj`
- `Backend/StudentID.Infrastructure/StudentID.Infrastructure.csproj`
- `Backend/StudentID.Tests/StudentID.Tests.csproj`, `HealthEndpointTests.cs`
- `Frontend/package.json`, `package-lock.json`, `vite.config.ts`, `eslint.config.js`, `tsconfig.json`, `tsconfig.app.json`, `tsconfig.node.json`, `index.html`, `src/index.css`, `src/main.tsx`, `src/App.tsx`

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet restore Backend/StudentID.slnx` | Passed (exit 0) | Restaurados los 4 proyectos correctamente |
| `dotnet build Backend/StudentID.slnx --no-restore -m:1` | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (11.69 s) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore -m:1` | Passed (exit 0) | `Superado: 1, Error: 0, Omitido: 0, Total: 1` (462 ms). Aviso VSTEST por `Microsoft.NET.Test.Sdk` `17.14.1` |
| Probe en vivo `GET http://127.0.0.1:5183/api/health` | Passed (exit 0) | `STATUS:200`, `BODY:{"status":"ok"}` |
| `npm --prefix Frontend install` | Passed (exit 0) | `added 175 packages, and audited 182 packages in 14s`, `found 0 vulnerabilities` |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 172ms` (`dist/index.html`, `dist/assets/index-D536mAp3.css`, `dist/assets/index-hGRb_PzG.js`) |
| Probe en vivo Vite + proxy `/api/health` (`--urls http://localhost:5183` y `--host 127.0.0.1 --port 5173`) | Passed (exit 0) | `FRONT_STATUS:200`, `PROXY_API_STATUS:200`, `PROXY_API_BODY:{"status":"ok"}` |
| `npm test` | Not applicable | `Vitest` excluido del Sprint 0 según `D-002` |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** `dotnet sln Backend/StudentID.sln add ...` no encontró el archivo de solución.
- **Evidence (command / output):** `No se encuentra la solución o el directorio "Backend/StudentID.sln".`
- **Root cause:** En `.NET 10` (`10.0.404`), `dotnet new sln` genera `StudentID.slnx` por defecto en lugar de `StudentID.sln`.
- **Fix applied:** Se registraron los 4 proyectos directamente en `Backend/StudentID.slnx`.
- **Rerun result:** `dotnet restore` y `dotnet build Backend/StudentID.slnx --no-restore -m:1` pasaron con 0 errores.

### Failure 2
- **What failed:** `dotnet restore` y `dotnet add ... package` dentro del entorno aislado no pudieron leer `NuGet.Config`.
- **Evidence (command / output):** `Access to the path 'C:\Users\HP VICTUS\AppData\Roaming\NuGet\NuGet.Config' is denied.` y `No se puede crear el archivo de gráfico de dependencias...`
- **Root cause:** Restricción del sandbox sobre la configuración global de NuGet y acceso de red.
- **Fix applied:** Se ejecutaron únicamente `dotnet add package` y `dotnet restore` fuera del sandbox.
- **Rerun result:** Restauración completa exitosa (exit 0).

### Failure 3
- **What failed:** `dotnet build Backend/StudentID.slnx --no-restore` terminó con exit code 1 y `0 Errores`.
- **Evidence (command / output):** `ERROR al compilar. 0 Advertencia(s) 0 Errores`. En verbose (`-v:n`), Roslyn registró `CompilerServer: server failed - cannot connect to the server` sobre named pipes.
- **Root cause:** En el sandbox de Windows los named pipes para MSBuild multi-proceso / servidor Roslyn están bloqueados.
- **Fix applied:** Se ejecutó `dotnet build` y `dotnet test` con `-m:1`.
- **Rerun result:** `Compilación correcta. 0 Advertencia(s) 0 Errores` y `Superado: 1, Total: 1`.

### Failure 4
- **What failed:** `npm create vite@latest Frontend -- --template react-ts` quedó colgado en el sandbox.
- **Evidence (command / output):** Tarea `task-69` sin salida tras iniciar.
- **Root cause:** Sin acceso de red dentro del sandbox para descargar `create-vite`.
- **Fix applied:** Se canceló la tarea y se ejecutó `npm create --yes vite@latest Frontend -- --template react-ts --no-interactive` fuera del sandbox.
- **Rerun result:** `create-vite v9.4.1` creó `Frontend/` (exit 0).

### Failure 5
- **What failed:** Incompatibilidad de versiones en la plantilla `create-vite v9.4.1` (`typescript ~7.0.2` y `oxlint`) con `ESLint` / `typescript-eslint`.
- **Evidence (command / output):** `npm view typescript-eslint peerDependencies` devolvió `typescript: '>=4.8.4 <6.1.0'`. Además `react-router@latest` resolvió a `8.5.5` (en vez de v7).
- **Root cause:** La plantilla usa TypeScript 7 y `oxlint`; npm `latest` de `react-router` ya es v8.
- **Fix applied:** Se fijó `typescript ~6.0.3`, se reemplazó `oxlint` por `eslint` `10.17.0` + `typescript-eslint` `8.76.0` + plugins React, y se fijó `react-router ^7.18.8` según `D-002`.
- **Rerun result:** `npm --prefix Frontend install` (`0 vulnerabilities`), `lint`, `typecheck` y `build` pasaron (exit 0).

### Failure 6
- **What failed:** El primer probe combinado de Vite + proxy `/api/health` falló por timeout.
- **Evidence (command / output):** `Proxy health check did not respond` (`task-118`, exit 1).
- **Root cause:** La API se lanzó con `--urls http://127.0.0.1:5183` mientras `vite.config.ts` hace proxy a `http://localhost:5183` (diferencia de enlace IPv4/`localhost`), y Vite no se lanzó con `--host 127.0.0.1`.
- **Fix applied:** Se re-ejecutó el probe lanzando la API con `--urls http://localhost:5183` (configuración real de `launchSettings.json`) y Vite con `--host 127.0.0.1 --port 5173`.
- **Rerun result:** `FRONT_STATUS:200`, `PROXY_API_STATUS:200`, `PROXY_API_BODY:{"status":"ok"}`.

## Outstanding issues
- Aviso informativo de `dotnet test`: `VSTEST_ARTIFACTS_DIRECTORY environment variable was not found, falling back to a user-private temporary directory. This is most likely caused by an outdated Microsoft.NET.Test.Sdk package reference in the test project.` (`Microsoft.NET.Test.Sdk` `17.14.1` proviene de la plantilla de `dotnet new xunit`). No se actualizó sin justificación ni revisión de compatibilidad; puede evaluarse en Sprint 1.
- La renderización visual del frontend en navegador real no se verificó todavía (solo build, lint, typecheck y HTTP 200).
- `.agents/` y `skills-lock.json` permanecen intactos en el repositorio (sin commit ni exclusión en `.gitignore` hasta confirmación del usuario).

## Security review
- **Findings:** `GET /api/health` no expone datos internos, stack traces ni secretos; CORS está restringido al origen configurado en `Frontend:BaseUrl` (`http://localhost:5173` en `Development`, vacío en `appsettings.json`). `npm install` reportó `0 vulnerabilities`.
- **Mitigations:** Se fijaron versiones compatibles (`Microsoft.AspNetCore.Mvc.Testing` `10.0.16`, `react-router` `^7.18.8`, `typescript` `~6.0.3`); `.gitignore` excluye archivos `.db`, `App_Data/`, `.env`, `secrets.json`, `bin/`, `obj/` y `node_modules/`.
- **Remaining risks:** `AllowedHosts: "*"` está presente en el `appsettings.json` base (estándar de plantilla en desarrollo); revisar antes de producción. En Sprint 0 aún no hay autenticación, base de datos ni autorización (corresponden a Sprints 1–2).

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Frontend starts | Passed | Probe en vivo Vite: `FRONT_STATUS:200` y `PROXY_API_STATUS:200` |
| Backend starts | Passed | Probe en vivo `StudentID.Api`: `STATUS:200` en `http://127.0.0.1:5183/api/health` |
| Health endpoint (`GET /api/health`) returns HTTP 200 | Passed | Probe en vivo (`{"status":"ok"}`) + `HealthEndpointTests.GetHealth_ReturnsOkWithOkStatus` (1/1) |
| TypeScript compiles | Passed | `npm --prefix Frontend run typecheck` (`tsc -b --noEmit`) exit 0 |
| ESLint passes | Passed | `npm --prefix Frontend run lint` (`eslint .`) exit 0 |
| No unnecessary dependencies | Passed | `StudentID.Api` sin paquetes NuGet extra; `Frontend` solo React, React Router v7, Tailwind v4, Vite, TS y ESLint; sin Vitest |

## Questions raised to the user
- ¿Quieres mantener `.agents/` y `skills-lock.json` en Git o añadirlos a `.gitignore`?
- ¿Deseas actualizar `Microsoft.NET.Test.Sdk` (`17.14.1`) en el Sprint 1 para eliminar el aviso `VSTEST_ARTIFACTS_DIRECTORY`?

## Next sprint proposal
- **Scope:** Sprint 1 — Backend Foundation (dominio, SQLite, EF Core, migración inicial y pruebas de persistencia).
- **Tasks:**
  1. Definir entidades y enums en `StudentID.Core`: `AcademicProgram`, `InstitutionSettings`, `Student` (con `IsActive`, `DeactivatedAt`), `Credential` (con estado `Superseded` y `ReplacedByCredentialId`), `AuditLog`.
  2. Configurar SQLite y EF Core en `StudentID.Infrastructure` (`StudentDbContext`, restricciones únicas, índice único filtrado por `StudentId` para estados `Active`/`Suspended`, timestamps UTC).
  3. Crear la migración inicial (aplicación manual con `dotnet ef database update` según `D-013`).
  4. Añadir pruebas backend con SQLite real (restricciones únicas, índice filtrado, persistencia, relaciones).
- **Expected changes:** Entidades/enums en `StudentID.Core`, `DbContext`, configuraciones EF Core y `Migrations/` en `StudentID.Infrastructure`, registro de `DbContext` y connection string local en `StudentID.Api`, pruebas en `StudentID.Tests`, actualización de `README.md`.
- **Risks:** Verificar compatibilidad exacta de paquetes `Microsoft.EntityFrameworkCore.Sqlite` / `Design` con `net10.0`; asegurar que `AuditLog.ActorUserId` quede listo para integrarse con ASP.NET Core Identity en Sprint 2 sin cambios destructivos; confirmar si el comando global `dotnet-ef` está instalado.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
