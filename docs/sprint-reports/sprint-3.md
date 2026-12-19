# Sprint 3 — Report

**Sprint:** 3 — Student Management
**Date:** 2026-12-19
**Status:** Completed
**Approved by user before starting:** Yes ("ya podemos continuar, al empezar el sprint crea la rama se me habia olvidado" + "1" para commitear Sprint 2 con tag `sprint-2-done` y crear la rama `sprint-3-student-management`)

## Implemented
- Cerrado el Sprint 2 en Git (`commit b1df063` en `main` + tag `sprint-2-done`) y creada la rama de trabajo `sprint-3-student-management`.
- **Programas académicos (`AcademicProgram`):**
  - `AcademicProgramService` y `AcademicProgramsController` (`/api/programs`): `GET` para `Admin`/`Registrar` (`Policies.StudentManagement`), `POST` y `PUT /{id}` exclusivos de `Admin` (`Policies.AdminOnly`), rechazo `409` por código duplicado y registro en `AuditLog` (`ProgramCreated`, `ProgramUpdated`).
- **Gestión de estudiantes (`Student`):**
  - `StudentService` y `StudentsController` (`/api/students`, `[Authorize(Policy = Policies.StudentManagement)]`, `Verifier` recibe `403`, anónimos `401`):
    - Alta con generación automática y única `STU-YYYY-NNNN` (`D-008`) y reintento ante colisión de secuencia.
    - Rechazo `409` por `DocumentNumber` duplicado (normalizado); `Email` duplicado permitido (`D-008`).
    - Edición y desactivación lógica (`POST /api/students/{id}/deactivate`, `IsActive = false`, `DeactivatedAt` UTC) sin borrado físico y sin modificar credenciales existentes (`D-005`).
    - Búsqueda (`StudentCode`, nombre completo, `DocumentNumber`, `Email`), filtros por `programId`, `credentialStatus` (`Active`, `Expired` derivado, `Suspended`, `Revoked`, `None`), `isActive` y paginación real en SQLite.
    - Registro en `AuditLog` de `StudentCreated`, `StudentUpdated` y `StudentDeactivated` con `ActorUserId` y snapshots previo/nuevo.
- **Carga y lectura segura de fotografías (`D-014`):**
  - `PhotoStorageService` almacenando fuera de `wwwroot` (`Storage:PhotosPath` = `App_Data/photos`, ignorado por `.gitignore`), validando tamaño `<= 2 MB`, *magic bytes* reales (JPEG, PNG, WebP), nombres opacos generados en servidor, protección contra path traversal, limpieza del archivo anterior al reemplazar, y entrega autenticada con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.
- **Interfaz Frontend (`Frontend/src/features/students/`):**
  - `StudentsListPage` (tabla desktop + vista móvil responsiva sin desbordamiento, búsqueda, filtros y paginación), `StudentFormPage` (alta/edición con validación y subida opcional de foto), `StudentDetailPage` (perfil, vista/reemplazo de foto y desactivación lógica con confirmación explícita), `AcademicProgramsPage` (Admin) y `CredentialStatusBadge`.
- **Pruebas y documentación:**
  - 5 pruebas de integración backend nuevas en `Backend/StudentID.Tests/StudentTests.cs` (`23` pruebas backend en total).
  - 4 pruebas de flujo frontend nuevas en `Frontend/src/features/students/StudentsFlow.test.tsx` (`9` pruebas Vitest en total).
  - Actualizado `README.md` con estado del Sprint 3 y ruta de fotografías `App_Data/photos/`.
- **Sin dependencias nuevas:** no se instalaron paquetes NuGet ni npm adicionales en Sprint 3.

## Files changed
- `Backend/StudentID.Core/DTOs/ServiceResult.cs`, `AcademicProgramDtos.cs`, `StudentDtos.cs` (nuevos)
- `Backend/StudentID.Core/Interfaces/IAcademicProgramService.cs`, `IStudentService.cs`, `IPhotoStorageService.cs` (nuevos)
- `Backend/StudentID.Infrastructure/Services/PhotoStorageService.cs`, `AcademicProgramService.cs`, `StudentService.cs` (nuevos)
- `Backend/StudentID.Api/Controllers/AcademicProgramsController.cs`, `StudentsController.cs` (nuevos)
- `Backend/StudentID.Api/Program.cs`, `appsettings.json` (modificados)
- `Backend/StudentID.Tests/StudentTests.cs` (nuevo)
- `Frontend/src/types/students.ts` (nuevo)
- `Frontend/src/services/api.ts`, `Frontend/src/App.tsx` (modificados)
- `Frontend/src/features/students/CredentialStatusBadge.tsx`, `AcademicProgramsPage.tsx`, `StudentsListPage.tsx`, `StudentFormPage.tsx`, `StudentDetailPage.tsx`, `StudentsFlow.test.tsx` (nuevos)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-3.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`3.66 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 23, Omitido: 0, Total: 23` (`4 s`) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `2 passed (2)`, `Tests 9 passed (9)` (`5.48 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 280ms` (`36 modules transformed`) |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** `git add / commit / tag / checkout -b` falló dentro del sandbox al intentar crear `.git/index.lock`.
- **Evidence (command / output):** `fatal: Unable to create 'C:/Users/HP VICTUS/Desktop/ProyectosWeb/StudentID/.git/index.lock': Permission denied` (exit 128).
- **Root cause:** El sandbox de Windows restringe escrituras dentro de `.git/`.
- **Fix applied:** Se ejecutó el comando Git fuera del sandbox tras la confirmación explícita del usuario.
- **Rerun result:** Commit `b1df063` en `main`, tag `sprint-2-done` creado y rama `sprint-3-student-management` activa (exit 0).

### Failure 2
- **What failed:** `npm --prefix Frontend run lint` reportó 4 errores de `react-hooks/set-state-in-effect`.
- **Evidence (command / output):** `AcademicProgramsPage.tsx:43`, `StudentDetailPage.tsx:27`, `StudentFormPage.tsx:59`, `StudentsListPage.tsx:39` — `Calling setState synchronously within an effect can trigger cascading renders`.
- **Root cause:** Las llamadas a `setLoading(true)` / `setError(null)` se ejecutaban de forma síncrona al inicio de `useEffect`, violando la regla `react-hooks/set-state-in-effect` de `eslint-plugin-react-hooks` `7.1.1`.
- **Fix applied:** Se eliminó el `setState` síncrono dentro de `useEffect` derivando el estado `loading` por clave cargada (`loadedQueryKey !== queryKey`, `loadedId !== id`, `loadedKey !== formKey`) y actualizando el estado únicamente dentro de los callbacks asíncronos (`.then`/`.catch`/`.finally`).
- **Rerun result:** `npm --prefix Frontend run lint`, `typecheck`, `test` (`9/9`) y `build` pasaron con exit 0.

## Outstanding issues
- La verificación visual en navegador real (incluyendo responsive `320 px` y subida de foto real en UI) queda para revisión interactiva / Playwright en Sprint 8.
- No se requirieron nuevas migraciones de base de datos en Sprint 3 porque todas las tablas/columnas/índices de `Student` y `AcademicProgram` ya existían desde el Sprint 1.

## Security review
- **Findings:**
  - Todos los endpoints de `/api/students` exigen `Policies.StudentManagement` (`Admin`/`Registrar`); `Verifier` recibe `403` y anónimos `401`.
  - Crear/editar programas académicos (`/api/programs` `POST`/`PUT`) exige `Policies.AdminOnly` (`Registrar` y `Verifier` reciben `403`).
  - Todas las mutaciones (`POST`/`PUT`) están protegidas automáticamente por `CsrfValidationMiddleware`.
  - La subida de fotos valida tamaño (`<= 2 MB`, con `[RequestSizeLimit(3 MB)]` + lectura acotada en streaming), comprueba *magic bytes* reales (JPEG/PNG/WebP), ignora el nombre de archivo del cliente (`../../evil.png` no puede escapar de `App_Data/photos`), almacena fuera de `wwwroot` y sirve con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.
  - Ninguna respuesta expone entidades EF Core directamente (solo DTOs).
  - Ningún borrado físico de estudiantes; desactivación lógica auditada.
- **Mitigations:** Validación en servidor (DataAnnotations + lógica en `StudentService` / `PhotoStorageService` + restricciones SQLite) además de validación en cliente.
- **Remaining risks:** En Sprint 5 habrá que exponer el endpoint autenticado de fotografía vinculado a la credencial verificada para `Verifier` (`D-014`), sin abrir acceso directo a `/api/students/{id}/photo` para `Verifier`.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| All CRUD operations work (create, view, edit, logical deactivate, programs) | Passed | `StudentTests` (5/5 pruebas integración HTTP+SQLite) y `StudentsFlow.test.tsx` (4/4 pruebas RTL) |
| Duplicate documents are rejected | Passed | `StudentTests.Students_CreateGeneratesSequentialCode_AllowsDuplicateEmail_RejectsDuplicateDocument` (`409 Conflict`) + `StudentsFlow.test.tsx` |
| Uploaded images are validated (magic bytes, 2 MB, outside wwwroot, auth) | Passed | `StudentTests.Students_PhotoUpload_ValidatesMagicBytesSizeAndAuth` (spoof `400`, >2 MB `400`, PNG/WebP `200`, reemplazo limpia archivo previo, `401`/`403`) |
| Data persists correctly & audit events recorded | Passed | `StudentTests` contra SQLite real migrado (`StudentCreated`, `StudentUpdated`, `StudentDeactivated`, `ProgramCreated`, `ProgramUpdated`; `Credencial` intacta al desactivar según `D-005`) |
| Search, program/credential filters, and pagination work | Passed | `StudentTests.Students_SearchFilterAndPagination_WorkWithDerivedCredentialStatuses` + `StudentsFlow.test.tsx` |

## Questions raised to the user
- Ninguna ambigüedad nueva durante el Sprint 3.

## Next sprint proposal
- **Scope:** Sprint 4 — Credential Management (generación de credenciales `CRD-YYYY-NNNN`, tokens criptográficos opacos, estados `Active`/`Suspended`/`Revoked`/`Superseded` + `Expired` derivado, renovación atómica en transacción, suspensión, reactivación y revocación según matriz `D-009`, historial preservado y auditoría).
- **Tasks:**
  1. Implementar `CredentialService` y `CredentialsController` (`/api/credentials` y `/api/students/{id}/credentials`):
     - Emisión (`Admin`/`Registrar`): rechaza estudiantes inactivos (`D-005`) o con credencial actual `Active`/`Suspended`; genera `CRD-YYYY-NNNN` (`D-008`), token criptográfico (`RandomNumberGenerator`, 32 bytes Base64Url) y vigencia desde `InstitutionSettings.DefaultCredentialValidityMonths` (configurable opcionalmente).
     - Renovación (`Admin`/`Registrar`): en **transacción explícita**, marca la anterior como `Superseded`, crea la nueva `Active` y enlaza `ReplacedByCredentialId` (`D-006`).
     - Suspensión (`Admin`/`Registrar`): solo desde `Active`.
     - Reactivación (`Admin` solamente, `D-009`): solo desde `Suspended` (nunca desde `Revoked` ni `Superseded`).
     - Revocación permanente (`Admin` solamente, `D-009`): desde `Active` o `Suspended`; irreversible.
     - Eventos `AuditLog`: `CredentialIssued`, `CredentialRenewed`, `CredentialSuspended`, `CredentialReactivated`, `CredentialRevoked`.
  2. Implementar UI de gestión e historial de credenciales en `Frontend/src/features/credentials/` (y acceso directo desde detalle de estudiante), respetando visibilidad por rol y confirmaciones en acciones destructivas (revocar/suspender).
  3. Añadir pruebas de integración backend (`CredentialTests.cs`) y frontend (`CredentialsFlow.test.tsx`).
- **Expected changes:** `StudentID.Core` (DTOs/interfaces de credenciales), `StudentID.Infrastructure` (`CredentialService`), `StudentID.Api` (`CredentialsController`), `StudentID.Tests/CredentialTests.cs`, `Frontend/src/features/credentials/`, `Frontend/src/features/students/StudentDetailPage.tsx`, `README.md`, `docs/sprint-reports/sprint-4.md`.
- **Risks:** Garantizar atomicidad transaccional al renovar frente al índice único filtrado `IX_Credentials_StudentId_Current`; validar estrictamente en backend que `Registrar` reciba `403` al intentar reactivar o revocar (`D-009`), y que una credencial `Active` expirada se calcule como `Expired` en todo el sistema.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
