# StudentID — Decisiones Arquitectónicas y de Especificación

Registro de decisiones confirmadas por el usuario que resuelven ambigüedades de `docs/MASTER_PROMPT.md`.
Si surge un conflicto entre un documento y una decisión aquí registrada, detenerse y consultar al usuario.

---

## D-001 — Quién puede verificar una credencial *(resuelta en MASTER_PROMPT §2.1)*
- La verificación de credenciales es exclusivamente autenticada. No existe verificación pública ni anónima en este MVP.
- Roles autorizados: **Verifier** y **Admin**.
- **Registrar** recibe HTTP `403`. Usuarios sin sesión reciben HTTP `401` y en el frontend ven únicamente la pantalla de inicio de sesión sin datos de credencial.

## D-002 — Stack y versiones base
- Backend: `.NET 10` (`net10.0`).
- Frontend: `Node 26` (entorno instalado), `Tailwind CSS v4`, `React Router v7`, React, TypeScript, Vite, ESLint.
- Verificar compatibilidad al instalar e informar y documentar las versiones exactas finales (en `README.md` y en el reporte del Sprint 0).
- `Vitest` **no** entra en el Sprint 0.

## D-003 — Organización de documentación del repositorio
- `AGENTS.md` en la raíz del repositorio.
- `docs/sprint-report-template.md` en `docs/`.
- Una única copia de `docs/evaluation-rubric.md` (se conservó la versión alineada con `D-001`; la copia previa en `docs/sprint-reports/evaluation-rubric.md` era anterior a `D-001` y fue eliminada).
- Reportes de sprint en `docs/sprint-reports/sprint-N.md`.

## D-004 — Endpoint de salud (Sprint 0)
- `GET /api/health` devuelve HTTP `200` sin exponer detalles internos.

## D-005 — Desactivación lógica de `Student`
- Añadir campos `IsActive` (`bool`) y `DeactivatedAt` (`DateTime?`, UTC) a la entidad `Student`.
- Al desactivar un estudiante, **no** se modifica su credencial; durante la verificación se comprueba `Student.IsActive` y, si está inactivo, la verificación devuelve `outcome = "student_inactive"` (no válida).
- No se permite emitir credenciales a estudiantes inactivos.

## D-006 — Credencial actual, renovación y estado `Superseded`
- Añadir el estado **`Superseded`** al enum de estado de `Credential` (junto con `Active`, `Suspended`, `Revoked`; `Expired` sigue siendo estado derivado cuando `Active` y `ExpiresAt` ya pasó).
- Añadir el campo `ReplacedByCredentialId` (`Guid?`) a `Credential`.
- Al renovar una credencial, la anterior pasa a `Superseded` y apunta a la nueva mediante `ReplacedByCredentialId`.
- Índice único filtrado en SQLite por `StudentId` para credenciales en estado `Active` o `Suspended` (garantizando a lo sumo una credencial actual activa/suspendida por estudiante).

## D-007 — Entidades `AcademicProgram` e `InstitutionSettings`
- Incluir **`AcademicProgram`** (`Code`, `Name`, `IsActive`) e **`InstitutionSettings`** (fila única) desde la migración inicial (Sprint 1).
- La interfaz de edición de `InstitutionSettings` se implementa en el **Sprint 7**.

## D-008 — Unicidad, formatos y vigencia por defecto
- `Email` del estudiante **no** es único.
- Formatos generados:
  - `StudentCode`: `STU-YYYY-NNNN`
  - `CredentialNumber`: `CRD-YYYY-NNNN`
- Vigencia por defecto de una credencial: **1 año**, configurable.

## D-009 — Matriz de permisos para credenciales y auditoría
- **Registrar:** emite, renueva y suspende credenciales. Ve auditoría de `Student` y `Credential`, **sin** `CredentialVerified` ni registros de `User`/`Role`.
- **Admin:** reactiva credenciales suspendidas y revoca credenciales permanentemente (además del acceso administrativo completo).
- **Verifier:** verifica credenciales (QR y manual) según `D-001`.

## D-010 — Contrato de verificación y hash de tokens inexistentes
- `GET /api/verify/{verificationToken}` devuelve HTTP `200` con campo `outcome` para `valid`, `expired`, `suspended`, `revoked`, `student_inactive` y `not_found`.
- Devuelve HTTP `400` si el token está malformado.
- La verificación manual por número de credencial se expone en un **endpoint separado**, reutilizando el mismo servicio de verificación, auditoría y rate limiting.
- `ShortHash` para tokens inexistentes en auditoría: **SHA-256 truncado a 16 caracteres hexadecimales**.

## D-011 — Autenticación, CSRF y bootstrap de administrador
- Autenticación SPA ↔ API mediante **cookies `HttpOnly` + `SameSite` y protección CSRF**.
- Bootstrap del administrador inicial en entorno `Development` mediante **`dotnet user-secrets`**.

## D-012 — URL base del QR
- La URL base del frontend usada para construir el contenido del QR se lee desde **`Frontend:BaseUrl`** en `appsettings`.

## D-013 — Migraciones y métricas del Dashboard
- Migraciones de EF Core aplicadas **manualmente** con `dotnet ef database update` (no auto-migrar al arrancar).
- Las métricas del Dashboard cuentan únicamente la **credencial actual** por estudiante.

## D-014 — Almacenamiento de fotografías
- Formatos permitidos: **JPEG, PNG, WebP**.
- Tamaño máximo: **2 MB**.
- Almacenadas **fuera de `wwwroot`**.
- Servidas únicamente a roles autorizados a través del endpoint autenticado vinculado a la credencial.

## D-015 — Rate limiting
- Verificación: **30 peticiones/minuto por usuario** autenticado.
- Inicio de sesión: **5 peticiones/minuto por combinación IP + email**.

## D-016 — Exportación PDF de credenciales
- Página con dimensiones exactas **CR80** (`85.60 mm × 53.98 mm`), **una página por cara** (frente y reverso).

## D-017 — Token visual auxiliar (`--color-border`)
- Además de los 9 colores base de `MASTER_PROMPT.md` §6 (`#F5F6F7`, `#FFFFFF`, `#252A31`, `#557C9E`, `#20252B`, `#78818C`, `#27845B`, `#C28A32`, `#C34D4D`), se define `--color-border: #E1E4E8` para divisores y contornos neutros sobre superficies blancas (`#FFFFFF`) sin introducir sombras pesadas ni alterar la paleta base.

## D-018 — Modelo de usuario Identity y pruebas Frontend (Sprint 2)
- `ApplicationUser` extiende `IdentityUser` con `FullName` (`string`, obligatorio) e `IsActive` (`bool`, por defecto `true`) y `CreatedAt` (UTC) desde la migración del Sprint 2, permitiendo desactivar cuentas administrativas en Sprint 7 sin borrar registros de auditoría (`AuditLog.ActorUserId` usa FK opcional con `DeleteBehavior.Restrict`).
- `Vitest` y `React Testing Library` se incorporan a partir del Sprint 2 para probar formularios de autenticación, redirecciones de rutas protegidas y navegación por rol.
