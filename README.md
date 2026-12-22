# StudentID — Northbridge Institute

Sistema de gestión y verificación de credenciales estudiantiles.  
Estado actual: **MVP completado — Sprint 8 (QA, E2E Playwright, endurecimiento de seguridad y Release)** (branding institucional vivo en barra lateral/cabecera con logo y nombre institucional, suite E2E Playwright de 11 pasos + responsive `320 px`, invalidación inmediata de sesiones al desactivar usuarios, cabeceras de seguridad globales, `AllowedHosts` restringido, contraste WCAG AA y builds Release verificados).

Las decisiones de especificación están registradas en [docs/DECISIONS.md](docs/DECISIONS.md) y las reglas de trabajo en [AGENTS.md](AGENTS.md).

## Prerrequisitos (Windows / PowerShell)

Versiones verificadas en el entorno de desarrollo:

- **.NET SDK:** `10.0.404` (`net10.0`)
- **Node.js:** `v26.13.1`
- **npm:** `11.20.0`

## Estructura del repositorio

```text
StudentID/
├── AGENTS.md
├── README.md
├── dev.ps1                         # Arranque unificado Backend + Frontend en PowerShell
├── dotnet-tools.json               # Herramienta local dotnet-ef (10.0.16)
├── Backend/
│   ├── StudentID.slnx
│   ├── StudentID.Api/              # ASP.NET Core Web API (Controllers, Middleware, Program.cs)
│   ├── StudentID.Core/             # Entidades, enums, constantes, DTOs e interfaces
│   ├── StudentID.Infrastructure/   # EF Core + SQLite, Identity, servicios y migraciones
│   └── StudentID.Tests/            # Pruebas xUnit e integración ASP.NET Core
├── Frontend/                       # React + TypeScript + Vite + Tailwind CSS v4 + React Router v7 + ESLint + Vitest
└── docs/
    ├── MASTER_PROMPT.md
    ├── DECISIONS.md
    ├── evaluation-rubric.md
    ├── sprint-report-template.md
    └── sprint-reports/
```

## Versiones de paquetes verificadas

### Backend (`net10.0`)
- `Microsoft.EntityFrameworkCore.Sqlite` `10.0.16` (`StudentID.Infrastructure`)
- `Microsoft.AspNetCore.Identity.EntityFrameworkCore` `10.0.16` (`StudentID.Infrastructure`)
- `QRCoder` `1.10.0` (`StudentID.Infrastructure` — generación de QR PNG/SVG en C# puro para verificación y PDF CR80)
- `QuestPDF` `2026.9.2` (`StudentID.Infrastructure` — licencia Community, generación PDF exacta CR80 de 2 páginas frente/reverso)
- `Microsoft.EntityFrameworkCore.Design` `10.0.16` (`StudentID.Api`, `PrivateAssets="all"`)
- `Microsoft.AspNetCore.Mvc.Testing` `10.0.16` (`StudentID.Tests`)
- `Microsoft.NET.Test.Sdk` `17.14.1` (`StudentID.Tests` — revisado en Sprint 8, `0` vulnerabilidades, mantenido estable)
- `xunit` `2.9.3`
- `xunit.runner.visualstudio` `3.1.4`
- `coverlet.collector` `6.0.4`
- Herramienta local (`dotnet-tools.json`): `dotnet-ef` `10.0.16`

### Frontend (versiones exactas resueltas)
- `react` `19.3.1` / `react-dom` `19.3.1`
- `react-router` `7.18.8` (fijado en v7 según `D-002`; la última versión mayor en npm es v8)
- `tailwindcss` `4.3.5` / `@tailwindcss/vite` `4.3.5`
- `vite` `8.4.4` / `@vitejs/plugin-react` `6.3.1`
- `typescript` `6.0.3` (la plantilla de `create-vite v9.4.1` incluía `~7.0.2`, pero `typescript-eslint@8.76.0` requiere `<6.1.0`)
- `@types/node` `26.6.12`, `@types/react` `19.3.4`, `@types/react-dom` `19.3.0`
- `eslint` `10.17.0`, `@eslint/js` `10.0.1`, `typescript-eslint` `8.76.0`, `eslint-plugin-react-hooks` `7.1.1`, `eslint-plugin-react-refresh` `0.5.8`, `globals` `17.15.0`
- `vitest` `5.1.2`, `@testing-library/react` `16.3.3`, `@testing-library/dom` `10.4.2`, `@testing-library/jest-dom` `8.0.0`, `@testing-library/user-event` `14.6.15`, `jsdom` `31.3.0`
- `@playwright/test` `1.66.1` (E2E Chromium contra Backend + Frontend + SQLite temporal aislado)

## Instalación

```powershell
# Herramientas locales .NET (dotnet-ef)
dotnet tool restore

# Backend
dotnet restore Backend/StudentID.slnx

# Frontend
npm --prefix Frontend install
```

## Inicialización de base de datos y migraciones

La base de datos SQLite se almacena en `Backend/StudentID.Api/App_Data/studentid.db` (configurada en `ConnectionStrings:DefaultConnection` en `Backend/StudentID.Api/appsettings.json`) y las fotografías cargadas en `Backend/StudentID.Api/App_Data/photos/` (`Storage:PhotosPath`, fuera de `wwwroot`); toda la carpeta `App_Data/` está ignorada por `.gitignore`.

Según `D-013`, las migraciones **no** se aplican automáticamente al arrancar la API. Ejecútalas manualmente desde la raíz del repositorio:

```powershell
# Aplicar migraciones pendientes (crea App_Data/studentid.db si no existe)
dotnet tool run dotnet-ef database update --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api

# Crear una nueva migración en sprints futuros
dotnet tool run dotnet-ef migrations add NombreMigracion --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api --output-dir Persistence/Migrations
```

La migración inicial siembra únicamente la fila única de `InstitutionSettings` (`Id = 1`, `Northbridge Institute`, vigencia por defecto `12` meses).

## Bootstrap del administrador inicial (solo Development)

Según `D-011`, nunca se hardcodean credenciales en el código fuente. Antes de arrancar en `Development` por primera vez (tras ejecutar `database update`), configura el administrador inicial con `dotnet user-secrets`:

```powershell
dotnet user-secrets set "BootstrapAdmin:Email" "admin@northbridge.edu" --project Backend/StudentID.Api/StudentID.Api.csproj
dotnet user-secrets set "BootstrapAdmin:Password" "TuClaveSegura#2026" --project Backend/StudentID.Api/StudentID.Api.csproj
dotnet user-secrets set "BootstrapAdmin:FullName" "System Administrator" --project Backend/StudentID.Api/StudentID.Api.csproj
```

Requisitos de contraseña de Identity: mínimo 8 caracteres, mayúscula, minúscula, dígito y carácter no alfanumérico. Al arrancar en `Development`, si todas las migraciones están aplicadas y no existe ningún usuario con rol `Admin`, el seeder crea los 3 roles (`Admin`, `Registrar`, `Verifier`) y la cuenta inicial de forma idempotente (registrando auditoría sin guardar contraseñas). Este bootstrap nunca se ejecuta fuera de `Development`.

## Arranque en desarrollo

Opción rápida (un solo comando en PowerShell desde la raíz del repositorio):

```powershell
# Arranca Backend (http://localhost:5183) y Frontend (http://localhost:5173)
.\dev.ps1

# Opcional: aplicar migraciones pendientes explícitamente antes de arrancar (respeta D-013)
.\dev.ps1 -Migrate
```

Pulsa `Ctrl+C` para detener ambos servidores.

Alternativa manual en dos terminales PowerShell:

```powershell
# Terminal 1 — Backend (http://localhost:5183)
dotnet run --project Backend/StudentID.Api/StudentID.Api.csproj

# Terminal 2 — Frontend (http://localhost:5173)
npm --prefix Frontend run dev
```

Verificación rápida del endpoint de salud:

```powershell
Invoke-WebRequest -Uri http://localhost:5183/api/health -UseBasicParsing
```

Respuesta esperada: HTTP `200` con `{"status":"ok"}`.

El servidor de desarrollo de Vite redirige `/api` hacia `http://localhost:5183`. La clave de configuración CORS y futura URL base del QR es `Frontend:BaseUrl` en `Backend/StudentID.Api/appsettings.Development.json`.

## Ejecución de pruebas, lint y compilación

```powershell
# Backend (38 pruebas unitarias y de integración xUnit)
dotnet build Backend/StudentID.slnx
dotnet test Backend/StudentID.slnx

# Frontend (ESLint, TypeScript, 29 pruebas Vitest + RTL, build de producción)
npm --prefix Frontend run lint
npm --prefix Frontend run typecheck
npm --prefix Frontend test
npm --prefix Frontend run build

# End-to-End con Playwright (descargar Chromium la primera vez)
npm --prefix Frontend exec -- playwright install chromium
npm --prefix Frontend run test:e2e
```

Playwright levanta una base de datos SQLite temporal en `%TEMP%\studentid-playwright-e2e` y puertos dedicados (`5199` / `5179`) sin modificar tu base de datos local `App_Data/studentid.db`.

## Build y arranque en producción

1. **Generar artefactos de producción:**

```powershell
# Backend Release
dotnet publish Backend/StudentID.Api/StudentID.Api.csproj -c Release -o .\publish\api

# Frontend estático (salida en Frontend/dist/)
npm --prefix Frontend run build
```

2. **Aplicar migraciones en la base de datos SQLite objetivo (manual según `D-013`):**

```powershell
dotnet tool run dotnet-ef database update --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api
```

3. **Arrancar la API en modo `Production` (PowerShell):**

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ASPNETCORE_URLS = "http://localhost:5183"
$env:AllowedHosts = "localhost;127.0.0.1"
$env:Frontend__BaseUrl = "https://tu-dominio-institucional.edu"
$env:ConnectionStrings__DefaultConnection = "Data Source=App_Data/studentid.db"
$env:Storage__PhotosPath = "App_Data/photos"

dotnet .\publish\api\StudentID.Api.dll
```

Notas operativas para producción:
- Despliega detrás de un proxy inverso HTTPS (Nginx/IIS/Caddy) que sirva los archivos estáticos de `Frontend/dist/` (con fallback SPA a `index.html`) y reenvíe `/api/*` a la API ASP.NET Core; así las cookies `HttpOnly` + `SameSite=Lax` operan bajo mismo origen y TLS (`CookieSecurePolicy.SameAsRequest`).
- El bootstrap del administrador inicial **nunca** se ejecuta en `Production`; provisiona el primer `Admin` antes de pasar a producción o mediante migración/proceso controlado fuera de código fuente.
- Configura `AllowedHosts` y `Frontend__BaseUrl` con el dominio real del despliegue (por defecto `appsettings.json` restringe `AllowedHosts` a `localhost;127.0.0.1`).
