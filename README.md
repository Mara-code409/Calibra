# Calibra

Aplicație web pentru estimări calibrate în echipele Scrum: membrii estimează probabilitatea ca fiecare task din sprint să fie livrat, iar la final primesc scor Brier, puncte și insigne.

Echipa 14: Brabete Elena-Bianca, Georgescu Iulia, Tănase Mara-Ruxandra.

## Ce conține Sprintul 1

| Cerință | Ce e implementat |
|---|---|
| SA1 Autentificare și acces pe rol | `POST /api/auth/login`, `GET /api/auth/me`, JWT, aceeași eroare pentru email inexistent / parolă greșită / cont dezactivat, rute protejate în frontend |
| SA2 Administrare conturi și echipe | CRUD conturi (creare, schimbare rol, dezactivare/reactivare), echipe (creare, adăugare/scoatere membri), jurnal de audit pentru fiecare acțiune |
| SP1 Arhitectură pe 3 niveluri | React + TypeScript, ASP.NET Core 8 Web API, PostgreSQL 16, totul în Docker Compose |
| SP2 Identity, RBAC, secrete | ASP.NET Core Identity (parole hash-uite), rolurile MEMBER / SCRUM_MASTER / ADMIN, cheia JWT și parola bazei doar în `.env` |

Ecrane: E01 Autentificare, E02 Pagina principală (meniu diferit pe rol), E13 Administrare.

Modelul de date e complet de acum (sprinturi, întrebări, estimări, rezultate, contestații, puncte, insigne, audit), cu constrângerile din raportul de proiectare: estimare unică per (întrebare, utilizator), probabilitate între 0 și 100, `EndAt > StartAt`, email unic, nume de echipă unic, un singur rezultat per întrebare.

## Pornire rapidă (Docker)

Ai nevoie doar de Docker Desktop.

```bash
cp .env.example .env      # pe Windows: copy .env.example .env
# deschide .env și pune o cheie JWT lungă (minim 32 de caractere)
docker compose up --build
```

- aplicația: http://localhost:3000
- Swagger: http://localhost:8080/swagger
- PostgreSQL: localhost:5432 (calibra / parola din `.env`)

La prima pornire se creează tabelele și datele demo.

### Conturi demo

Parola pentru toate: `Calibra2026!`

| Email | Rol | Echipă |
|---|---|---|
| admin@calibra.test | Administrator | - |
| radu@calibra.test | Scrum Master | Phoenix |
| ana@calibra.test | Membru | Phoenix |
| mihai@calibra.test | Membru | Phoenix |
| ioana@calibra.test | Membru | Phoenix |
| vlad@calibra.test | Membru | Phoenix |

## Dezvoltare locală (fără Docker pentru cod)

Necesită .NET 8 SDK și Node 20+.

```bash
# 1. doar baza de date în Docker
docker compose up -d db

# 2. API-ul (folosește appsettings.Development.json)
cd backend/Calibra.Api
dotnet run                      # http://localhost:5080/swagger

# 3. frontend-ul, în alt terminal
cd frontend
npm install
npm run dev                     # http://localhost:5173, /api merge automat la 5080
```

## Migrarea inițială EF Core

Până există o migrare, API-ul creează schema direct (`EnsureCreated`). Pentru a lucra cu migrări (recomandat înainte de Sprintul 2):

```bash
dotnet tool install -g dotnet-ef
cd backend/Calibra.Api
dotnet ef migrations add Initial
```

Apoi trebuie șters volumul vechi o singură dată (`docker compose down -v`), iar de aici încolo API-ul aplică migrările singur la pornire.

## Teste

```bash
cd backend
dotnet test
```

Testele pornesc API-ul în memorie (bază InMemory) și verifică: login corect, același mesaj de eroare pentru email inexistent și parolă greșită, 401 fără token, 403 pentru Membru și Scrum Master pe zona de administrare, 409 la email sau echipă duplicată, cont dezactivat care nu mai poate intra și al cărui token vechi nu mai e acceptat, înregistrarea în audit, adminul care nu își poate dezactiva propriul cont.

## Structură

```
backend/
  Calibra.Api/
    Controllers/   AuthController, AdminUsersController, TeamsController
    Data/          AppDbContext (constrângeri, indecși), DataSeeder
    Domain/        entitățile
    Dtos/          contractele API
    Services/      TokenService (JWT), AuditService, UserMapper
  Calibra.Tests/   teste xUnit de integrare
frontend/
  src/
    api.ts         client HTTP + tipuri
    auth.tsx       context de autentificare, RequireAuth
    Layout.tsx     meniul pe rol
    pages/         LoginPage (E01), DashboardPage (E02), AdminPage (E13)
docker-compose.yml
```

## Endpoint-uri

| Metodă | Rută | Acces |
|---|---|---|
| POST | /api/auth/login | public |
| GET | /api/auth/me | autentificat |
| GET | /api/teams/mine | autentificat |
| GET, POST | /api/admin/users | ADMIN |
| PUT | /api/admin/users/{id} | ADMIN |
| POST | /api/admin/users/{id}/deactivate, /activate | ADMIN |
| GET, POST | /api/admin/teams | ADMIN |
| POST | /api/admin/teams/{id}/members | ADMIN |
| DELETE | /api/admin/teams/{id}/members/{userId} | ADMIN |
| GET | /api/admin/audit | ADMIN |
| GET | /api/health | public |
