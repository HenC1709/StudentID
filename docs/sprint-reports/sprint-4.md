# Sprint 4 — Report

**Sprint:** 4 — Credential Management
**Date:** 2026-12-19
**Status:** Completed
**Approved by user before starting:** Yes ("para el sprint 4 me dejas hacer el PR a mi, empieza")

## Implemented
- Creada la rama `sprint-4-credential-management` desde `main` (sin commit, merge ni push para que el usuario gestione su PR).
- **Gestión de credenciales (`CredentialService` y `CredentialsController`):**
  - `GET /api/credentials` (búsqueda por número/estudiante, filtro por `effectiveStatus` y `currentOnly`, paginación) y `GET /api/credentials/{id}` y `GET /api/students/{studentId}/credentials` bajo `Policies.StudentManagement` (`Admin`/`Registrar`; `Verifier` → `403`, anónimos → `401`).
  - `POST /api/credentials` (`Policies.StudentManagement`): emite credencial única `CRD-YYYY-NNNN` (`D-008`) con token criptográfico impredecible (`RandomNumberGenerator`, 32 bytes Base64Url de 43 caracteres, no expuesto en DTOs de listado ni en auditoría), vigencia desde `InstitutionSettings.DefaultCredentialValidityMonths` (o `ExpiresAt` futuro explícito), bloqueando estudiantes inactivos (`D-005`) o con credencial actual `Active`/`Suspended`.
  - `POST /api/credentials/{id}/renew` (`Policies.StudentManagement`): ejecutada en **transacción explícita** (`BeginTransactionAsync`) marcando la credencial anterior como `Superseded`, creando la nueva `Active` y enlazando `ReplacedByCredentialId` (`D-006`). Funciona tanto para credenciales vigentes como `Expired` derivadas, y rechaza credenciales `Suspended` (`409`) para evitar omitir la reactivación exclusiva de `Admin` (`D-009`).
  - `POST /api/credentials/{id}/suspend` (`Policies.StudentManagement`): suspende credenciales `Active`.
  - `POST /api/credentials/{id}/reactivate` (**`Policies.AdminOnly`** — `Registrar` recibe `403` per `D-009`): reactiva únicamente credenciales `Suspended` de estudiantes activos; rechaza permanentemente `Revoked` (`409`).
  - `POST /api/credentials/{id}/revoke` (**`Policies.AdminOnly`** — `Registrar` recibe `403` per `D-009`): revoca permanentemente credenciales `Active` o `Suspended`; preserva historial y permite emitir una nueva credencial posterior.
  - Estado derivado `EffectiveStatus` (`Active` con `ExpiresAt <= UtcNow` → `"Expired"`).
  - Eventos persistentes en `AuditLog`: `CredentialIssued`, `CredentialRenewed`, `CredentialSuspended`, `CredentialReactivated` y `CredentialRevoked` (sin almacenar `VerificationToken`).
- **Frontend (`Frontend/src/features/credentials/` y `StudentDetailPage`):**
  - `CredentialsListPage` (`/credentials`): emisión para estudiantes activos elegibles, búsqueda, filtro por estado efectivo y "Solo actuales", tabla desktop + vista móvil responsiva (`>= 320px`) y paginación.
  - `CredentialActions`: acciones por rol (`Registrar` ve `Renovar`/`Suspender`; `Admin` ve además `Reactivar`/`Revocar`) con confirmación explícita para acciones destructivas (`Suspender` y `Revocar permanentemente`).
  - `StudentDetailPage`: sección real **"Credenciales e historial"** mostrando credencial actual e históricas (`Reemplazada por CRD-...`), emisión directa para estudiantes activos sin credencial vigente y bloqueo informativo para estudiantes inactivos (`D-005`).
  - `CredentialStatusBadge` ampliado con estado `Superseded` (`Reemplazada`).
- **Pruebas y documentación:**
  - 5 pruebas de integración backend nuevas en `Backend/StudentID.Tests/CredentialTests.cs` (`28` pruebas backend en total).
  - 3 pruebas de flujo frontend nuevas en `Frontend/src/features/credentials/CredentialsFlow.test.tsx` (`12` pruebas Vitest en total) + actualización de mocks en `StudentsFlow.test.tsx`.
  - Actualizado `README.md` al estado del Sprint 4.
- **Sin dependencias nuevas ni migraciones adicionales** (el esquema y el índice único filtrado `IX_Credentials_StudentId_Current` ya existían desde el Sprint 1).

## Files changed
- `Backend/StudentID.Core/DTOs/CredentialDtos.cs` (nuevo)
- `Backend/StudentID.Core/Interfaces/ICredentialService.cs` (nuevo)
- `Backend/StudentID.Infrastructure/Services/CredentialService.cs` (nuevo)
- `Backend/StudentID.Api/Controllers/CredentialsController.cs` (nuevo)
- `Backend/StudentID.Api/Program.cs` (registro DI de `ICredentialService`)
- `Backend/StudentID.Tests/CredentialTests.cs` (nuevo)
- `Frontend/src/types/credentials.ts` (nuevo)
- `Frontend/src/services/api.ts`, `Frontend/src/App.tsx` (modificados)
- `Frontend/src/features/students/CredentialStatusBadge.tsx`, `StudentDetailPage.tsx`, `StudentsFlow.test.tsx` (modificados)
- `Frontend/src/features/credentials/CredentialActions.tsx`, `CredentialsListPage.tsx`, `CredentialsFlow.test.tsx` (nuevos)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-4.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`3.50 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 28, Omitido: 0, Total: 28` (`5 s`) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `3 passed (3)`, `Tests 12 passed (12)` (`3.97 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 254ms` (`38 modules transformed`) |

## Failures and corrections
No failures observed.

## Outstanding issues
- La generación de códigos QR y la verificación autenticada corresponden al Sprint 5 (`D-001`), y el diseño visual CR80 / exportación PDF al Sprint 6 (`D-016`).
- Verificación visual en navegador real diferida a Sprint 8 (Playwright / QA).

## Security review
- **Findings:**
  - Matriz de roles `D-009` aplicada en backend: `Reactivate` y `Revoke` usan `[Authorize(Policy = Policies.AdminOnly)]` (`Registrar` recibe `403`), mientras `Issue`/`Renew`/`Suspend` usan `Policies.StudentManagement` (`Verifier` recibe `403`, anónimos `401`).
  - Se bloqueó la renovación sobre credenciales `Suspended` (`409`) para impedir que un `Registrar` obtenga una credencial `Active` saltándose la reactivación exclusiva de `Admin`.
  - Tokens generados con `RandomNumberGenerator` (256 bits, Base64Url sin padding, 43 caracteres), nunca expuestos en DTOs de listado ni registrados en `AuditLog`.
  - Todas las mutaciones `POST` quedan protegidas por `CsrfValidationMiddleware`.
  - Ninguna entidad EF Core expuesta en respuestas API.
- **Mitigations:** Transacción explícita en renovación para garantizar consistencia atómica con `IX_Credentials_StudentId_Current`.
- **Remaining risks:** Ninguno nuevo en Sprint 4; el rate limiting de verificación (`30/min` por usuario, `D-015`) y filtrado de privacidad de verificación se implementarán en Sprint 5.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Credential lifecycle works (issue, renew, suspend, reactivate, revoke) | Passed | `CredentialTests` (5/5 pruebas HTTP+SQLite) y `CredentialsFlow.test.tsx` (3/3 pruebas RTL) |
| Previous credentials are preserved | Passed | `CredentialTests.Renew_PreservesPreviousAsSupersededWithLink_WorksForExpired_RejectsSuspended` (`Superseded` + `ReplacedByCredentialId`, historial completo) y revocación seguida de nueva emisión |
| Tokens are unique and unpredictable | Passed | `CredentialTests.Issue_GeneratesSequentialNumberAndUniqueOpaqueToken_AndAuditsWithoutToken` (43 chars Base64Url de 32 bytes CSPRNG, únicos, ausentes de `AuditLog`) |
| Expiration is calculated correctly | Passed | Vigencia desde `InstitutionSettings` (`~365 días`), `ExpiresAt` pasado reportado como `EffectiveStatus = "Expired"` y renovable |
| Role restrictions (`D-009`) & inactive student block (`D-005`) | Passed | `CredentialTests.Issue_RejectsInactiveStudent_PerD005` (`409`) y `LifecyclePermissions_EnforceD009_AndPermanentRevocation` (`403` Registrar en reactivate/revoke, `403` Verifier, `401` anónimo) |

## Questions raised to the user
- Ninguna ambigüedad nueva durante el Sprint 4. *(Para el Sprint 5 evaluaremos e informaremos la librería de generación de QR antes de instalarla.)*

## Next sprint proposal
- **Scope:** Sprint 5 — Authenticated Verification (`D-001`, `D-010`, `D-012`, `D-014`, `D-015`).
- **Tasks:**
  1. Evaluar y justificar librería de generación de QR (p. ej. `QRCoder` en backend) para generar el QR con `{Frontend:BaseUrl}/verify/{verificationToken}` reutilizable en Sprint 5 y en el PDF CR80 del Sprint 6.
  2. Implementar `VerificationService` y `VerificationController`:
     - `GET /api/verify/{verificationToken}` y endpoint separado de verificación manual por `CredentialNumber` (`GET /api/verify/by-number/{credentialNumber}`), ambos `[Authorize(Policy = Policies.CredentialVerification)]` (`Verifier` y `Admin` únicamente; `Registrar` → `403`, anónimo → `401`).
     - Respuestas `200` con `outcome`: `valid`, `expired`, `suspended`, `revoked`, `student_inactive` (`D-005`), `not_found`; `400` si el token está malformado (`D-010`).
     - DTO estricto de privacidad: solo nombre/apellido, foto autenticada ligada a la credencial (`GET /api/verify/credentials/{credentialNumber}/photo` o por token), `studentCode`, `institutionName`, `programName`, `credentialNumber`, `status`, `expiresAt`. **Nunca** `DocumentNumber`, `Email`, `Phone` ni `Guid`s internos.
     - Rate limiting `30/min` por usuario autenticado (`D-015`).
     - Auditoría `CredentialVerified` en **todos** los intentos (usando `ShortHash` SHA-256 truncado a 16 hex para tokens inexistentes, `D-010`).
  3. Implementar pantallas `/verify` (verificación manual por número o token) y `/verify/:verificationToken` (resultado visual claro + fotografía autenticada) en `Frontend/src/features/verification/`.
  4. Añadir pruebas backend (`VerificationTests.cs`) y frontend (`VerificationFlow.test.tsx`).
- **Expected changes:** `StudentID.Core`, `StudentID.Infrastructure` (`VerificationService`, `VerificationRateLimiter`, `QrCodeService`), `StudentID.Api` (`VerificationController`), `StudentID.Tests/VerificationTests.cs`, `Frontend/src/features/verification/`, `README.md`, `docs/sprint-reports/sprint-5.md`.
- **Risks:** Garantizar que el endpoint de fotografía para `Verifier` (`D-014`) solo sirva fotos vinculadas a una credencial consultable y jamás filtre rutas o `Student.Id`; elegir una librería de QR mantenida, sin vulnerabilidades y compatible con `net10.0`.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
