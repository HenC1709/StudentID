# StudentID — Northbridge Institute

Sistema de gestión y verificación de credenciales estudiantiles.  
Estado actual: **Sprint 1 — Backend Foundation** (entidades de dominio, SQLite + EF Core, migración inicial y pruebas de persistencia; sin autenticación ni endpoints CRUD todavía).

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
├── Backend/
│   ├── StudentID.slnx
│   ├── StudentID.Api/              # ASP.NET Core Web API (GET /api/health)
│   ├── StudentID.Core/             # Biblioteca reservada para entidades/contratos (Sprint 1+)
│   ├── StudentID.Infrastructure/   # Biblioteca reservada para persistencia/servicios (Sprint 1+)
│   └── StudentID.Tests/            # Pruebas xUnit e integración ASP.NET Core
├── Frontend/                       # React + TypeScript + Vite + Tailwind CSS v4 + React Router v7 + ESLint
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
- `Microsoft.EntityFrameworkCore.Design` `10.0.16` (`StudentID.Api`, `PrivateAssets="all"`)
- `Microsoft.AspNetCore.Mvc.Testing` `10.0.16` (`StudentID.Tests`)
- `Microsoft.NET.Test.Sdk` `17.14.1` (`StudentID.Tests` — revisión programada para Sprint 8)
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

La base de datos SQLite se almacena en `Backend/StudentID.Api/App_Data/studentid.db` (configurada en `ConnectionStrings:DefaultConnection` en `Backend/StudentID.Api/appsettings.json` e ignorada por `.gitignore`).

Según `D-013`, las migraciones **no** se aplican automáticamente al arrancar la API. Ejecútalas manualmente desde la raíz del repositorio:

```powershell
# Aplicar migraciones pendientes (crea App_Data/studentid.db si no existe)
dotnet tool run dotnet-ef database update --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api

# Crear una nueva migración en sprints futuros
dotnet tool run dotnet-ef migrations add NombreMigracion --project Backend/StudentID.Infrastructure --startup-project Backend/StudentID.Api --output-dir Persistence/Migrations
```

La migración inicial siembra únicamente la fila única de `InstitutionSettings` (`Id = 1`, `Northbridge Institute`, vigencia por defecto `12` meses).

## Arranque en desarrollo

En dos terminales PowerShell:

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
# Backend
dotnet build Backend/StudentID.slnx
dotnet test Backend/StudentID.slnx

# Frontend
npm --prefix Frontend run lint
npm --prefix Frontend run typecheck
npm --prefix Frontend run build
```

> Nota: `Vitest` no forma parte del Sprint 0 (`D-002`).

## Bootstrap del administrador inicial

Pendiente del **Sprint 2**. Se realizará exclusivamente en `Development` mediante `dotnet user-secrets` (`D-011`).

## Build y arranque en producción

Pendiente de sprints posteriores (Sprint 8). En esta fase solo se generan compilaciones de verificación (`dotnet build` y `npm --prefix Frontend run build`).
