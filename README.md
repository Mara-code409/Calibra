# Calibra

Calibra este o aplicație web care ajută echipele Scrum să facă estimări mai realiste. La începutul fiecărui sprint, membrii echipei spun cât de probabil cred că este ca fiecare task să fie livrat. La final, aplicația compară estimările cu ce s-a livrat efectiv și arată fiecăruia cât de bine este calibrat, prin scorul Brier, puncte și insigne.

Proiectul este realizat în cadrul cursului de Ingineria Programării (FMI, Universitatea din București, 2026–2027) de echipa 14: Brabete Elena-Bianca, Georgescu Iulia și Tănase Mara-Ruxandra.

## Stadiul proiectului

Sprinturile 1 și 2 acoperă următoarele funcționalități:

- autentificare cu email și parolă, cu trei roluri: Membru, Scrum Master și Administrator;
- o pagină principală adaptată fiecărui rol;
- o zonă de administrare în care se gestionează conturile, rolurile și echipele;
- un jurnal de audit care păstrează fiecare modificare făcută de administrator;
- modelul de date pentru sprinturi, întrebări, estimări, rezultate, contestații, puncte și insigne;
- crearea și publicarea sprinturilor, administrarea întrebărilor și estimările individuale, cu blocare automată la start.

### Demonstrație Sprintul 2

1. Autentifică-te ca Scrum Master. În **Creează sprint**, alege echipa Phoenix și un interval viitor, apoi salvează ciorna.
2. Adaugă întrebări cu categorie, responsabil și criteriu „gata”, apoi publică sprintul.
3. Autentifică-te ca membru. În **Sprinturi**, deschide sprintul publicat și salvează sau modifică propria estimare. La ora de start, aceasta rămâne vizibilă ca estimare blocată.
4. Ca Scrum Master, șterge sau editează o întrebare fără estimări înainte de start. Pentru o întrebare deja estimată, folosește anularea motivată și verifică jurnalul de audit din contul de administrator.

Sprintul publicat trece automat în **Activ** la start și în **Așteaptă rezultate** la termen. Blocarea păstrează ora programată. Responsabilul unei sarcini rămâne identificabil pentru calculul recompenselor, deoarece întrebarea cu estimări nu mai poate fi editată. Confirmarea rezultatelor, calculul Brier, punctele și contestațiile sunt programate pentru Sprintul 3. Dezvăluirea automată a estimărilor este programată pentru Sprintul 4.

Pentru recalcularea din Sprintul 3, raportul cere o singură înregistrare de recompensă per estimare și versiune a rezultatului. La admiterea unei contestații, noul eveniment poate compensa punctele anterioare prin diferența dintre punctajul recalculat și totalul acordat deja acelei estimări. Pentru scorul Brier se folosește valoarea noii versiuni. Recalcularea ulterioară a nivelurilor va folosi aceleași estimări corectate și poate duce la retrogradare.

## Tehnologii

| Nivel | Tehnologie |
|---|---|
| Interfață | React 18, TypeScript, Vite |
| Server | ASP.NET Core 8 Web API, documentat cu Swagger |
| Bază de date | PostgreSQL 16, accesată prin Entity Framework Core 8 |
| Securitate | ASP.NET Core Identity, autentificare prin JWT |
| Teste | xUnit, teste de integrare pe API |
| Rulare | Docker Compose |

## Pornirea aplicației

Pentru rulare este necesar doar Docker Desktop.

1. Se clonează repository-ul și se deschide folderul proiectului.
2. Se creează fișierul de configurare pornind de la exemplul inclus:
   ```bash
   cp .env.example .env
   ```
   Pe Windows comanda este `copy .env.example .env`.
3. În fișierul `.env`, câmpul `JWT_KEY` se completează cu un șir aleatoriu de cel puțin 32 de caractere. Fișierul `.env` conține date sensibile și nu se urcă în Git.
4. Se pornește aplicația:
   ```bash
   docker compose up --build
   ```

Prima pornire durează câteva minute. După aceea, aplicația este disponibilă la:

- http://localhost:3000 pentru interfață;
- http://localhost:8080/swagger pentru documentația API-ului.

Baza de date se creează automat și se populează cu câteva conturi de test.

### Conturi de test

Toate conturile au parola `Calibra2026!`.

| Email | Rol | Echipă |
|---|---|---|
| admin@calibra.test | Administrator | – |
| radu@calibra.test | Scrum Master | Phoenix |
| ana@calibra.test | Membru | Phoenix |
| mihai@calibra.test | Membru | Phoenix |
| ioana@calibra.test | Membru | Phoenix |
| vlad@calibra.test | Membru | Phoenix |

## Dezvoltare locală

Pe durata dezvoltării, este mai practic ca doar baza de date să ruleze în Docker, iar serverul și interfața să fie pornite direct pe calculator. Pentru aceasta sunt necesare .NET 8 SDK și Node.js 20 sau o versiune mai nouă.

```bash
# baza de date
docker compose up -d db

# serverul, disponibil la http://localhost:5080/swagger
cd backend/Calibra.Api
dotnet run

# interfața, disponibilă la http://localhost:5173
cd frontend
npm install
npm run dev
```

În modul de dezvoltare, interfața trimite automat cererile către serverul pornit local.

### Modificări ale bazei de date

Schema bazei de date este gestionată prin migrații Entity Framework, care se aplică automat la pornirea serverului. La modificarea unei entități se creează o migrare nouă:

```bash
dotnet tool install -g dotnet-ef --version 8.0.10   # o singură dată
cd backend/Calibra.Api
dotnet ef migrations add NumeleModificarii
```

## Teste

```bash
cd backend
dotnet test
```

Testele pornesc serverul cu o bază de date în memorie, așa că nu au nevoie de Docker. Ele verifică, printre altele, că:

- autentificarea reușește doar cu date corecte, iar mesajul de eroare nu dezvăluie dacă un cont există;
- zona de administrare este accesibilă doar administratorului;
- nu se pot crea două conturi cu același email sau două echipe cu același nume;
- un cont dezactivat nu se mai poate autentifica, iar sesiunea lui activă este închisă imediat;
- fiecare acțiune de administrare apare în jurnalul de audit;
- sprinturile și estimările sunt vizibile conform rolului și echipei;
- API-ul validează estimările, respinge modificările la start și acceptă o singură salvare concurentă pentru aceeași versiune.

## Organizarea codului

```
backend/
  Calibra.Api/
    Controllers/    punctele de acces ale API-ului
    Data/           contextul bazei de date, migrațiile și datele de test
    Domain/         entitățile aplicației
    Dtos/           obiectele trimise și primite de API
    Services/       generarea tokenurilor, auditul
  Calibra.Tests/    testele de integrare
frontend/
  src/
    pages/          ecranele aplicației
    api.ts          comunicarea cu serverul
    auth.tsx        autentificarea și protejarea paginilor
    Layout.tsx      structura paginii și meniul
docker-compose.yml
```

## API

| Metodă | Rută | Cine are acces |
|---|---|---|
| POST | `/api/auth/login` | oricine |
| GET | `/api/auth/me` | utilizatorii autentificați |
| GET | `/api/teams/mine` | utilizatorii autentificați |
| GET | `/api/sprints`, `/api/sprints/{id}` | membrii și Scrum Masterii din echipă |
| GET | `/api/sprints/assignees/{teamId}` | Scrum Masterul din echipă |
| POST | `/api/sprints`, `/api/sprints/{id}/publish` | Scrum Masterul din echipă |
| POST | `/api/sprints/{id}/questions`, `/api/sprints/{id}/questions/{questionId}/cancel` | Scrum Masterul din echipă |
| PUT, DELETE | `/api/sprints/{id}/questions/{questionId}` | Scrum Masterul din echipă |
| PUT | `/api/sprints/{id}/questions/{questionId}/prediction` | membrul din echipă |
| GET, POST | `/api/admin/users` | administratorul |
| PUT | `/api/admin/users/{id}` | administratorul |
| POST | `/api/admin/users/{id}/deactivate` | administratorul |
| POST | `/api/admin/users/{id}/activate` | administratorul |
| GET, POST | `/api/admin/teams` | administratorul |
| POST | `/api/admin/teams/{id}/members` | administratorul |
| DELETE | `/api/admin/teams/{id}/members/{userId}` | administratorul |
| GET | `/api/admin/audit` | administratorul |
| GET | `/api/health` | oricine |

Descrierea completă a fiecărei rute, cu exemple de cereri și răspunsuri, se găsește în Swagger.
