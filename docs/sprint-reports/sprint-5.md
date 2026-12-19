# Sprint 5 — Report

**Sprint:** 5 — Authenticated Verification
**Date:** 2026-12-19
**Status:** Completed
**Approved by user before starting:** Yes ("arranca con el sprint 5, creando la rama y lo empiezas")

## Implemented
- Creada la rama `sprint-5-authenticated-verification` desde `main` (`2e12634`, PR #1 del Sprint 4 ya mergeado).
- Instalado `QRCoder` `1.10.0` (MIT, 0 vulnerabilidades, compatible con `net10.0`, C# puro mediante `PngByteQRCode` y `SvgQRCode` reutilizable en el PDF CR80 del Sprint 6).
- **Verificación autenticada (`D-001`, `D-005`, `D-010`, `D-014`, `D-015`):**
  - `VerificationService`, `VerificationRateLimiter` y `VerificationController` protegidos con `[Authorize(Policy = Policies.CredentialVerification)]` (**solo `Verifier` y `Admin`**; `Registrar` recibe `403`, anónimos `401`, sin endpoint público).
  - `GET /api/verify/{verificationToken}` y endpoint separado `GET /api/verify/by-number/{credentialNumber}` compartiendo el mismo servicio, rate limiter (`30/min` por usuario autenticado) y auditoría.
  - Respuestas `200` con `outcome`: `valid`, `expired`, `suspended`, `revoked` (incluyendo `Superseded`), `student_inactive` (`D-005`) y `not_found` (`credential: null`); `400` para tokens o números malformados (`D-010`).
  - DTO estricto de privacidad (`VerifiedCredentialDto`): devuelve únicamente `firstName`, `lastName`, `studentCode`, `institutionName`, `programName`, `credentialNumber`, `status`, `expiresAt`, `hasPhoto` y `photoUrl` (`/api/verify/credentials/{credentialNumber}/photo`). Nunca expone `DocumentNumber`, `Email`, `Phone`, `Guid`s internos ni `VerificationToken`.
  - `GET /api/verify/credentials/{credentialNumber}/photo` (`Policies.CredentialVerification`): sirve la foto del estudiante exclusivamente vía número de credencial con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.
  - Auditoría `CredentialVerified` en **todos** los intentos; para tokens inexistentes o malformados almacena únicamente `ShortHash` (SHA-256 truncado a 16 hex minúscula, `D-010`), nunca el token enviado.
- **Generación de QR (`D-012`):**
  - `QrCodeService` genera QR PNG y SVG con `{Frontend:BaseUrl}/verify/{verificationToken}` (sin datos personales).
  - `GET /api/credentials/{id}/qr?format=png|svg` (`Policies.StudentManagement`) + vista previa interactiva "Ver QR" en `StudentDetailPage`.
- **Frontend (`Frontend/src/features/verification/`):**
  - `VerifyCredentialPage` (`/verify/:verificationToken`, redirige a `/login` sin mostrar datos si no hay sesión y regresa al token tras autenticar).
  - `ManualVerifyPage` (`/verify`, acepta número `CRD-YYYY-NNNN`, token opaco o URL pegada de QR, enrutando al endpoint correspondiente).
  - `VerificationResultCard` distinguiendo visualmente los 6 resultados y mostrando únicamente los campos permitidos y la foto autenticada.
- **Pruebas y documentación:**
  - 4 pruebas de integración en `Backend/StudentID.Tests/VerificationTests.cs` (`32` pruebas backend en total).
  - 8 pruebas de flujo en `Frontend/src/features/verification/VerificationFlow.test.tsx` + actualización del test `D-001` en `AuthFlow.test.tsx` (`20` pruebas Vitest en total).
  - Actualizado `README.md` con `QRCoder` `1.10.0` y estado del Sprint 5.

## Files changed
- `Backend/StudentID.Core/DTOs/VerificationDtos.cs` (nuevo)
- `Backend/StudentID.Core/Interfaces/IVerificationService.cs`, `IQrCodeService.cs` (nuevos), `ICredentialService.cs` (modificado)
- `Backend/StudentID.Infrastructure/StudentID.Infrastructure.csproj` (`QRCoder` `1.10.0`)
- `Backend/StudentID.Infrastructure/Services/VerificationRateLimiter.cs`, `VerificationService.cs`, `QrCodeService.cs` (nuevos), `CredentialService.cs` (modificado)
- `Backend/StudentID.Api/Controllers/VerificationController.cs` (nuevo), `CredentialsController.cs`, `Program.cs` (modificados)
- `Backend/StudentID.Tests/VerificationTests.cs` (nuevo)
- `Frontend/src/types/verification.ts` (nuevo)
- `Frontend/src/services/api.ts`, `Frontend/src/App.tsx`, `Frontend/src/features/students/StudentDetailPage.tsx`, `Frontend/src/features/auth/AuthFlow.test.tsx`, `Frontend/src/features/students/StudentsFlow.test.tsx` (modificados)
- `Frontend/src/features/verification/VerificationResultCard.tsx`, `VerifyCredentialPage.tsx`, `ManualVerifyPage.tsx`, `VerificationFlow.test.tsx` (nuevos)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-5.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet restore Backend/StudentID.slnx` | Passed (exit 0) | Restaurado con `QRCoder` `1.10.0` (0 vulnerabilidades) |
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`2.60 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 32, Omitido: 0, Total: 32` (`5 s`) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `4 passed (4)`, `Tests 20 passed (20)` (`3.88 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 232ms` (`41 modules transformed`) |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** Las 4 pruebas de `VerificationTests` fallaron en el primer intento (`28/32`).
- **Evidence (command / output):** `System.InvalidOperationException : The LINQ expression '...Where(c => new VerificationCredentialRow(...).VerificationToken == @token)' could not be translated.`
- **Root cause:** En `VerificationService.cs` se aplicó `.Where(...)` después de `.Select(c => new VerificationCredentialRow(...))`, impidiendo que EF Core tradujera el filtro a SQL.
- **Fix applied:** Se aplicó `.Where(...)` directamente sobre `db.Credentials.AsNoTracking()` antes de proyectar con `ProjectVerificationRows(...)`.
- **Rerun result:** `dotnet test Backend/StudentID.slnx --no-build --no-restore` pasó `32/32` (`0` errores, `5 s`).

### Failure 2
- **What failed:** En el primer run de Vitest fallaron 6 casos de `VerificationFlow.test.tsx` y 1 caso de `StudentsFlow.test.tsx` (`13/20`).
- **Evidence (command / output):** `Found multiple elements with the text: Northbridge Institute` y `Found multiple elements with the text: /Ingresa un número de credencial/i` en `VerificationFlow.test.tsx`; en `StudentsFlow.test.tsx:156` el botón `Registrar estudiante` aún no estaba montado porque el formulario estaba en estado `Cargando formulario…`.
- **Root cause:** En `VerificationFlow.test.tsx` las consultas `screen.getByText` coincidían con el encabezado/sidebar del layout además de la tarjeta de resultado y el subtítulo del formulario; en `StudentsFlow.test.tsx` faltaba esperar el botón con `findByRole` tras cargar `listPrograms`.
- **Fix applied:** Se acotaron las aserciones de `VerificationFlow.test.tsx` con `within(screen.getByLabelText('Resultado de verificación'))` y texto exacto de validación, y se cambió `getByRole` por `await screen.findByRole` en `StudentsFlow.test.tsx`.
- **Rerun result:** `npm --prefix Frontend run lint`, `typecheck`, `test` (`20/20`) y `build` (`232 ms`) pasaron con exit 0.

## Outstanding issues
- El diseño visual CR80 (frente/reverso) y la exportación PDF corresponden al Sprint 6 (`D-016`).
- Verificación interactiva en navegador real diferida a Sprint 8 (Playwright / QA).

## Security review
- **Findings:**
  - `D-001` cumplido estrictamente: cero endpoints públicos de verificación; anónimos reciben `401`, `Registrar` recibe `403`, solo `Verifier` y `Admin` acceden (`200`).
  - Privacidad verificada sobre JSON crudo en `VerificationTests`: nunca se exponen `DocumentNumber`, `Email`, `Phone`, `Student.Id`, `Credential.Id` ni `VerificationToken`.
  - Fotos de verificación servidas solo vía `GET /api/verify/credentials/{credentialNumber}/photo` (`Verifier`/`Admin`, `private, no-store`, `nosniff`).
  - Rate limit `30/min` por usuario autenticado verificado en `VerificationTests` (petición 31 → `429` + `Retry-After`, bucket independiente por usuario).
  - Auditoría `CredentialVerified` registra todos los intentos usando únicamente `ShortHash` (SHA-256 16 hex) cuando no existe o es malformado.
  - QR contiene exclusivamente `{Frontend:BaseUrl}/verify/{token}` sin PII.
- **Mitigations:** Todas las comprobaciones (rol, formato, rate limit, estado derivado, `Student.IsActive`) se aplican en backend.
- **Remaining risks:** Ninguno nuevo en Sprint 5.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| Valid, expired, suspended, revoked, student_inactive, and not_found credentials distinguished | Passed | `VerificationTests.Verification_DistinguishesAllOutcomes_AndRejectsMalformedInputsWith400` + `VerificationFlow.test.tsx` (6/6 outcomes) |
| Invalid/malformed tokens return safe responses (`400` malformed / `200 not_found`) | Passed | `VerificationTests` (`short` → `400`, `BAD-NUMBER` → `400`, token inexistente → `200 not_found`, `credential: null`) |
| Unauthenticated receives HTTP 401; Registrar receives HTTP 403 | Passed | `VerificationTests.Verification_EnforcesD001_Anonymous401_Registrar403_VerifierAndAdmin200` + `AuthFlow.test.tsx` redirect a `/login` |
| Sensitive student information is never exposed | Passed | Asserts sobre JSON crudo en `VerificationTests` (sin documento, correo, teléfono, GUIDs ni token) |
| Every verification attempt is audited (with 16-hex ShortHash for nonexistent) | Passed | `VerificationTests` verifica 9 registros `CredentialVerified`, `ShortHash` de 16 hex y ausencia del token crudo |
| Rate limiting `30/min` per user & QR generation work | Passed | `VerificationTests.Verification_RateLimit_Enforces30PerMinutePerAuthenticatedUser` + `QrCodeEndpoint` PNG/SVG |

## Questions raised to the user
- Antes de aprobar el **Sprint 6**, confirmar la librería PDF para `net10.0` (recomendación: **QuestPDF** — API fluida en C# puro, licencia Community gratuita para proyectos/empresas < \$1M ingresos anuales — o **PdfSharp** MIT si prefieres licencia estrictamente MIT).

## Next sprint proposal
- **Scope:** Sprint 6 — ID Card Studio (diseño profesional CR80 `85.60 mm × 53.98 mm`, vista previa frente y reverso, QR real, layout de impresión `@media print` y exportación PDF exacta CR80 de 2 páginas — una por cara, `D-016`).
- **Tasks:**
  1. Instalar la librería PDF aprobada (QuestPDF o PdfSharp) y crear `CredentialPdfService` en `StudentID.Infrastructure` generando un PDF real de 2 páginas con dimensiones exactas CR80 (`85.60 mm × 53.98 mm` = `242.65 pt × 153.01 pt`):
     - **Frente:** identidad/logo institucional (`InstitutionSettings`), fotografía del estudiante manteniendo relación de aspecto (o iniciales si no tiene foto), nombre completo, código estudiantil y programa académico.
     - **Reverso:** QR real (`QRCoder`), número de credencial, fecha de emisión, fecha de vencimiento e instrucciones de verificación (`InstitutionSettings.VerificationInstructions`).
  2. Exponer `GET /api/credentials/{id}/pdf` (`Policies.StudentManagement`) devolviendo `application/pdf` con `Content-Disposition`.
  3. Implementar `IdCardStudioPage` (`/credentials/:id/card`) en `Frontend/src/features/credentials/` con vista previa interactiva frente/reverso a proporción CR80 exacta, botones reales de **Exportar PDF** e **Imprimir** (`@media print` con `@page { size: 85.6mm 53.98mm; margin: 0; }`), y acceso desde `CredentialsListPage` y `StudentDetailPage`.
  4. Añadir pruebas backend (`CredentialPdfTests.cs` verificando cabeceras `%PDF-`, 2 páginas y dimensiones CR80 en puntos) y frontend (`IdCardStudio.test.tsx`).
- **Expected changes:** `StudentID.Core`, `StudentID.Infrastructure` (`CredentialPdfService` + paquete PDF), `StudentID.Api` (`CredentialsController`), `StudentID.Tests/CredentialPdfTests.cs`, `Frontend/src/features/credentials/IdCardStudioPage.tsx` + estilos print, `README.md`, `docs/sprint-reports/sprint-6.md`.
- **Risks:** Evitar desbordamiento de texto en nombres largos / programas largos dentro de `85.60 × 53.98 mm`; preservar relación de aspecto de fotos (`object-cover` / recorte centrado en PDF); verificar compatibilidad de fuentes embebidas o estándar en Windows.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
