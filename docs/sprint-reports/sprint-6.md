# Sprint 6 — Report

**Sprint:** 6 — ID Card Studio
**Date:** 2026-12-19
**Status:** Completed
**Approved by user before starting:** Yes ("sprint 6 autorizado, crea rama")

## Implemented
- Creada la rama `sprint-6-id-card-studio` desde `main` (`31a7e03`, PR #2 del Sprint 5 ya mergeado).
- Instalado `QuestPDF` `2026.9.2` (licencia Community, 0 vulnerabilidades, compatible con `net10.0`) en `StudentID.Infrastructure`.
- **Generación de tarjeta y PDF CR80 (`D-016`):**
  - `CredentialCardService` (`StudentID.Infrastructure`) genera:
    - Vista previa `CredentialCardDto` con dimensiones exactas CR80 (`85.60 mm × 53.98 mm`), identidad institucional (`InstitutionSettings`), datos reales de estudiante/programa/credencial y URLs autenticadas de foto, QR y PDF.
    - PDF real de **2 páginas exactas CR80** (`242.65 pt × 153.01 pt` por página — una por cara):
      - **Página 1 (Frente):** banda institucional `#252A31` + línea `#557C9E`, monograma institucional, fotografía real con `.FitArea()` (preservando relación de aspecto sin distorsión; iniciales si no tiene foto), nombre completo (`ClampLines(2)`), código estudiantil y programa académico.
      - **Página 2 (Reverso):** QR real de `QRCoder` (`PngByteQRCode`, zona de silencio blanca), número de credencial, fecha de emisión, fecha de vencimiento e instrucciones de verificación (`InstitutionSettings.VerificationInstructions`).
  - Endpoints añadidos en `CredentialsController` (`Policies.StudentManagement` — `Admin`/`Registrar`, `Verifier` → `403`, anónimo → `401`):
    - `GET /api/credentials/{id}/card`
    - `GET /api/credentials/{id}/pdf` (`application/pdf`, `Content-Disposition`, `Cache-Control: private, no-store`, `X-Content-Type-Options: nosniff`).
- **Frontend (`IdCardStudioPage` + `@media print`):**
  - `Frontend/src/features/credentials/IdCardStudioPage.tsx` (`/credentials/:id/card`): vista previa frente y reverso a proporción exacta CR80 (`aspect-[85.6/53.98]`), selector **Frente y reverso / Solo frente / Solo reverso**, aviso si la credencial no está `Active`, botón real **Exportar PDF** (descarga autenticada con manejo de errores) y botón **Imprimir** (`window.print()`).
  - Reglas `@page { size: 85.6mm 53.98mm; margin: 0; }` y `@media print` en `Frontend/src/index.css` + `print:hidden` en `AppLayout.tsx` para imprimir únicamente las dos caras CR80 sin navegación ni controles.
  - Enlaces directos **"Tarjeta / PDF"** desde `CredentialsListPage` y `StudentDetailPage`.
- **Pruebas y documentación:**
  - 2 pruebas de integración en `Backend/StudentID.Tests/CredentialPdfTests.cs` verificando `401`/`403`/`200`, cabecera `%PDF-` / `%%EOF`, exactamente **2 páginas** (`/MediaBox`) con dimensiones exactas CR80 (`242.65 pt × 153.01 pt ± 0.5`), foto PNG real y nombres/programas largos sin desbordamiento (`34` pruebas backend en total).
  - 2 pruebas de flujo en `Frontend/src/features/credentials/IdCardStudio.test.tsx` (`22` pruebas Vitest en total).
  - Actualizado `README.md` con `QuestPDF` `2026.9.2` y estado del Sprint 6.

## Files changed
- `Backend/StudentID.Core/DTOs/CredentialCardDto.cs` (nuevo)
- `Backend/StudentID.Core/Interfaces/ICredentialCardService.cs` (nuevo)
- `Backend/StudentID.Infrastructure/StudentID.Infrastructure.csproj` (`QuestPDF` `2026.9.2`)
- `Backend/StudentID.Infrastructure/Services/CredentialCardService.cs` (nuevo)
- `Backend/StudentID.Api/Controllers/CredentialsController.cs`, `Program.cs` (modificados)
- `Backend/StudentID.Tests/CredentialPdfTests.cs` (nuevo)
- `Frontend/src/types/credentials.ts`, `Frontend/src/services/api.ts`, `Frontend/src/index.css`, `Frontend/src/layouts/AppLayout.tsx`, `Frontend/src/App.tsx`, `Frontend/src/features/credentials/CredentialsListPage.tsx`, `Frontend/src/features/students/StudentDetailPage.tsx` (modificados)
- `Frontend/src/features/credentials/IdCardStudioPage.tsx`, `IdCardStudio.test.tsx` (nuevos)
- `README.md` (modificado)
- `docs/sprint-reports/sprint-6.md` (nuevo)

## Validation
| Command | Result | Notes |
|---|---|---|
| `dotnet restore Backend/StudentID.slnx` | Passed (exit 0) | Restaurado con `QuestPDF` `2026.9.2` (0 vulnerabilidades) |
| `dotnet build Backend/StudentID.slnx --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Compilación correcta. 0 Advertencia(s) 0 Errores` (`3.00 s`) |
| `dotnet test Backend/StudentID.slnx --no-build --no-restore` (sin `-m:1`, fuera del sandbox) | Passed (exit 0) | `Correctas! - Con error: 0, Superado: 34, Omitido: 0, Total: 34` (`4 s`) |
| `npm --prefix Frontend run lint` | Passed (exit 0) | `eslint .` sin errores ni advertencias |
| `npm --prefix Frontend run typecheck` | Passed (exit 0) | `tsc -b --noEmit` sin errores |
| `npm --prefix Frontend test` | Passed (exit 0) | `vitest run` (`v5.1.2`): `5 passed (5)`, `Tests 22 passed (22)` (`5.86 s`) |
| `npm --prefix Frontend run build` | Passed (exit 0) | `vite v8.4.4`, `✓ built in 239ms` (`42 modules transformed`) |

## Failures and corrections
Append-only. One entry per failure.

### Failure 1
- **What failed:** Las 2 pruebas de `CredentialPdfTests` fallaron en el primer intento (`32/34`) al comprobar el número de páginas del PDF.
- **Evidence (command / output):** `Assert.Equal() Failure: Expected: 2, Actual: 4` en `MediaBoxRegex().Matches(pdfText).Count`.
- **Root cause:** En `CredentialCardService.cs`, el uso de `.ExtendVertical()` dentro de un `Column` junto con la franja inferior provocó que QuestPDF empujara la franja a una segunda página por cada cara (generando 4 páginas en lugar de 2).
- **Fix applied:** Se reestructuraron ambas caras usando los slots dedicados `page.Header()`, `page.Content()` y `page.Footer()` de QuestPDF con márgenes internos calibrados para `85.60 mm × 53.98 mm`.
- **Rerun result:** `dotnet test Backend/StudentID.slnx --no-build --no-restore` pasó `34/34` (`0` errores), confirmando exactamente 2 páginas con `/MediaBox` CR80 (`242.65 pt × 153.01 pt`) incluso con foto PNG real y textos largos.

## Outstanding issues
- El logo institucional usa un monograma tipográfico hasta que en el **Sprint 7B** se implemente la edición de `InstitutionSettings` y carga del logo institucional (`LogoPath`); en Sprint 7B se conectará el logo real tanto a `IdCardStudioPage` como a `CredentialCardService` si existe un logo cargado.
- La inspección visual de impresión/PDF en visor físico y navegador real se completará en Sprint 8 (QA / Playwright).

## Security review
- **Findings:**
  - `/api/credentials/{id}/card` y `/api/credentials/{id}/pdf` requieren `Policies.StudentManagement` (`Admin`/`Registrar`; `Verifier` → `403`, anónimo → `401`).
  - Los PDFs se entregan con `Cache-Control: private, no-store` y `X-Content-Type-Options: nosniff`.
  - El QR incrustado en el PDF contiene únicamente la URL de verificación autenticada (`{Frontend:BaseUrl}/verify/{token}`), nunca datos personales.
  - `QuestPDF` `2026.9.2` reportó `0` vulnerabilidades en NuGet.
- **Mitigations:** Acceso a fotos siempre vía `IPhotoStorageService.OpenRead` (protegido contra path traversal); sin exposición de entidades EF Core ni rutas de disco en `CredentialCardDto`.
- **Remaining risks:** Si `InstitutionSettings.LogoPath` se sube en Sprint 7B, deberá validarse con los mismos controles de *magic bytes*, tamaño y ruta segura fuera de `wwwroot`.

## Acceptance criteria
| Criterion | Passed / Failed / Not tested | Evidence |
|---|---|---|
| PDF is generated from actual records | Passed | `CredentialPdfTests` crea estudiante/credencial/foto reales vía API y descarga `/api/credentials/{id}/pdf` (`%PDF-` ... `%%EOF`) |
| Dimensions are exact CR80 (`85.60 mm × 53.98 mm`), 1 page per side (`D-016`) | Passed | `CredentialPdfTests` verifica exactamente 2 `/MediaBox` de `242.65 pt × 153.01 pt` (±0.5 pt) |
| QR is readable and bound to verification URL | Passed | QR generado con `QRCoder` (`PngByteQRCode` en PDF + `SvgQRCode` en vista previa) con `{Frontend:BaseUrl}/verify/{token}` |
| Content does not overflow | Passed | `CredentialPdfTests.PdfExport_WithRealPhotoAndLongText_RendersWithoutOverflow` con nombre y programa extensos en exactamente 2 páginas |
| Photographs maintain their aspect ratio | Passed | `.FitArea()` en `CredentialCardService` (PDF) y `object-cover` en marco `aspect-[20/26]` en `IdCardStudioPage` |

## Questions raised to the user
- Ninguna ambigüedad nueva en el Sprint 6.

## Next sprint proposal
- **Scope:** Sprint 7 — Audit, Dashboard, User Management & Institution Settings (recomendado en **2 sub-tareas revisables 7A y 7B** dentro de la rama `sprint-7-audit-dashboard-users`):
  - **7A (Dashboard + Auditoría):**
    1. `DashboardService` + `GET /api/dashboard` (`Policies.StudentManagement`): total estudiantes, credenciales actuales `Active`/`Expired`/`Suspended` (`D-013`), estudiantes recientes, actividad reciente y distribución por programa académico (100% consultas reales SQLite).
    2. `AuditService` + `GET /api/audit` (`Policies.StudentManagement`): paginación y filtros (`action`, `entityType`, `actor`, rango de fechas); para **`Registrar`** filtra obligatoriamente en backend a `EntityType IN ('Student', 'Credential')` y excluye `Action == 'CredentialVerified'` y cualquier evento de `User`/`Role` (`D-009`).
    3. Pantallas reales `DashboardPage` (`/`) y `AuditHistoryPage` (`/audit`) + pruebas backend y frontend.
  - **7B (Gestión de Usuarios + Edición de `InstitutionSettings`):**
    1. `UserManagementService` + `UsersController` (`Policies.AdminOnly`): listado, creación con rol (`Admin`/`Registrar`/`Verifier`), cambio de rol, activación/desactivación lógica (`IsActive`, impidiendo auto-desactivarse o dejar el sistema sin `Admin` activo) y auditoría (`UserCreated`, `RoleAssigned`).
    2. `PUT /api/institution-settings` + subida segura de logo institucional (`Policies.AdminOnly`, `D-007`), conectando el logo real al frente CR80 (preview + PDF).
    3. Pantallas `UsersPage` (`/users`) y edición en `InstitutionSettingsPage` (`/settings`) + pruebas backend y frontend.
- **Risks:** Garantizar en backend que `Registrar` nunca vea `CredentialVerified` ni registros `User`/`Role` aunque manipule query params; evitar que un `Admin` se desactive o quite el rol `Admin` a sí mismo si es el último administrador activo.

---

## Reviewer verification (filled by the human, not the model)
Re-run the commands yourself and compare against the model's report.

| Command | Model reported | Actual result | Match? |
|---|---|---|---|
| | | | |

**Discrepancies found:**
