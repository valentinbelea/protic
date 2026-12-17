# Modulul „Orar” – Analiză și proiectare (Etapa 1)

> Stare: **propunere aprobată; în implementare** (Etapa 1 implementare: instituții, solicitări, roluri, context instituțional).
> Branch analizat: `master_task_02` (commit `f8d91f3`).

### Decizii luate după analiză

| Decizie | Efect în acest document |
|---|---|
| ProTIC **este** aplicația denumită inițial „Jurnal” (`DocumentPortal/DocumentPortal/DocumentPortal.csproj`); nu există alt sistem Jurnal de integrat | Q1 închisă. Modulul Orar se dezvoltă integrat în aplicația existentă |
| Integrarea cu un Jurnal extern, `LessonSessions` și funcționalitățile de catalog electronic **se scot din planificarea actuală** (dezvoltare viitoare) | §2.3, §4.13 și §6 rămân doar ca referință pentru viitor; etapa 10 din §9 este amânată |
| Instituțiile, profesorii, disciplinele, clasele și anii școlari formează un **nucleu educațional comun**, reutilizabil de alte module | Confirmă §2.1 |
| Fluxul instituțiilor: solicitare de înregistrare de către orice utilizator autentificat → aprobare/respingere de către administratorul platformei (sau creare directă) → desemnarea administratorului instituției → configurare instituție → configurare Orar | §4.1 actualizat: `InstitutionRequests` |
| Roluri globale păstrate (`Admin` = administrator platformă); roluri pe instituție distincte: `InstitutionAdmin`, `TimetableManager`, `Director`, `Secretariat`, `Teacher`, `Viewer`, **mai multe pe aceeași instituție** | §3 și §4.1 actualizate: `InstitutionRoles` + `UserInstitutionRoles` în locul coloanei `UserInstitutions.Role`. Q2 închisă |
| Limba implicită: română (cu posibilitatea schimbării) | Q15 închisă |

---

## 0. Rezumat executiv

1. **Proiectul actual nu conține încă domeniul școlar.** Soluția `DocumentPortal` (ProTIC) este un portal de documente și teste (meniuri → secțiuni → documente/quiz-uri) cu autentificare simplă. În cod **nu există** entitățile: instituție, an școlar, profesor, disciplină, clasă, elev sau Jurnal. Singurele elemente reutilizabile sunt `User`, mecanismul de autentificare/autorizare, `ApplicationDbContext`, localizarea (ro/en) și layout-ul/tema UI.
2. Prin urmare, modulul Orar trebuie să introducă un **nucleu școlar comun** (instituții, ani școlari, profesori, discipline, clase), proiectat ca entități ale aplicației, nu ale Orarului, astfel încât alte module (inclusiv un viitor catalog) să le folosească fără duplicare. *Decizie ulterioară: ProTIC este chiar aplicația „Jurnal”; nu există alt sistem de integrat.*
3. Este necesară o **izolare multi-instituție** (tenant = instituție), introdusă de la început prin `InstitutionId` și filtre globale EF Core.
4. Pentru generarea automată se recomandă **Google OR-Tools CP-SAT** (pachetul NuGet `Google.OrTools`), încapsulat în spatele unei interfețe `ITimetableSolver` și rulat ca job în fundal. **Blocaj important:** profilul de publicare actual este `win-x86` (self-contained), iar OR-Tools livrează binare native doar pentru `win-x64`, `linux-x64/arm64` și `osx`. Publicarea trebuie mutată pe x64.
5. ~~Integrarea cu Jurnalul se face prin materializarea orarului publicat în „ore datate” (`LessonSessions`).~~ *Amânat prin decizie: integrarea cu un Jurnal extern și `LessonSessions` sunt dezvoltări viitoare; propunerea rămâne în §6 ca referință.*

---

## 1. Analiza proiectului existent

### 1.1 Arhitectura actuală

| Aspect | Situație |
|---|---|
| Platformă | ASP.NET Core MVC, **.NET 10** (`net10.0`), Razor Views, Bootstrap 5, jQuery |
| Proiecte | Un singur proiect: `DocumentPortal/DocumentPortal` (fără straturi separate Domain/Application/Infrastructure) |
| Acces la date | EF Core 10 + **SQL Server**, `ApplicationDbContext` unic, migrații code-first (`Migrations/`) |
| Logică de business | Direct în controllere (`AdminController`, `HomeController`), fără servicii sau repository-uri |
| Autentificare | Cookie (`CookieAuthenticationDefaults`), login prin `AccountController` contra tabelei `Users` |
| Autorizare | Roluri text în `User.Role` (`"Admin"`, `"User"`), `[Authorize(Roles = "Admin")]` pe `AdminController` |
| Localizare | `IStringLocalizer`/`IViewLocalizer` cu `Resources/SharedResource.{ro,en}.resx`; cultura implicită `en` |
| Navigație | `NavigationViewComponent` construiește meniul principal din tabela `Menus` (conținut), plus link fix spre Administrare |
| Publicare | `FolderProfile.pubxml` → **SelfContained, `win-x86`**, publicare FileSystem (hosting IIS, probabil partajat) |
| Convenții | Entități în `Models/`, PK `int Id` identity, FK `<Entitate>Id`, tabele la plural în engleză (`Users`, `Menus`), proprietăți de navigare nullable, colecții inițializate cu `new List<>()` |

### 1.2 Entități existente

| Entitate | Rol actual | Relevanță pentru Orar |
|---|---|---|
| `User` (Id, Username, Password, Role) | Cont de autentificare | **Reutilizabil**: profesorii se pot lega opțional de un cont; autorii versiunilor/publicării |
| `Menu`, `Section`, `Document` | CMS de conținut | Nu sunt relevante (meniul „Orar” **nu** se va modela ca `Menu` din baza de date, ci ca zonă fixă de aplicație) |
| `Quiz`, `Question`, `AnswerOption`, `QuizSubmission`, `QuizSubmissionAnswer` | Teste | Nu sunt relevante |

### 1.3 Corespondența cu entitățile cerute în brief

| Entitate cerută | Există în cod? | Concluzie |
|---|---|---|
| Instituții de învățământ | Nu | Entitate nouă (nucleu comun) |
| Utilizatori | Da (`User`) | Reutilizat, cu extinderi minime |
| Profesori | Nu | Entitate nouă (nucleu comun) |
| Discipline | Nu | Entitate nouă (nucleu comun) |
| Clase | Nu | Entitate nouă (nucleu comun) |
| Ani școlari | Nu | Entitate nouă (nucleu comun) |
| Jurnal | ProTIC însuși (decizie) | Nu există alt sistem de integrat; catalogul electronic este o dezvoltare viitoare |
| Autentificare/autorizare | Da (cookie + rol text) | Reutilizată, extinsă cu roluri pe instituție |

### 1.4 Observații tehnice relevante (fără refactorizare acum)

- `User.Password` este stocat **în clar**, iar `appsettings.json` conține **connection string-ul de producție cu parola**, versionat în git. Recomand rotirea credențialelor și hash-uirea parolelor (de ex. `PasswordHasher<T>`) **înainte** ca aplicația să stocheze date despre instituții și profesori (date personale, GDPR). Aceasta este o etapă separată, care nu face parte din modulul Orar.
- `User.Role` este un singur șir. Pentru multi-instituție este nevoie de roluri **per instituție** (vezi §3).
- Folderul `wwwroot/uploads/` conține fișiere încărcate de utilizatori care sunt versionate în git.
- Logica de business stă în controllere. Pentru Orar (validări complexe, generare, publicare) **recomand introducerea unui strat de servicii** (`Services/Orar/...`), menținând EF Core direct, fără repository generic. Este o extindere a convențiilor existente, nu o refactorizare a codului existent.

---

## 2. Entități noi necesare

Entitățile sunt grupate pe două niveluri:

- **Nucleu școlar (comun aplicației)**: folosit de Orar, Jurnal și alte module viitoare.
- **Specific Orar**: configurare orar, încadrare, generare, versiuni.

Denumirile urmează convenția existentă: clase C# în engleză, tabele la plural. Etichetele UI sunt în română, prin resurse.

### 2.1 Nucleu școlar

| Entitate | Descriere |
|---|---|
| `Institution` | Instituția de învățământ (tenant) |
| `UserInstitution` | Apartenența unui utilizator la o instituție, cu rol în acea instituție |
| `SchoolYear` | An școlar per instituție (denumire, interval, curent, zile lucrătoare) |
| `CalendarPeriod` | Vacanțe, sărbători, module/semestre, perioade speciale, zile recuperate |
| `Building` | Clădire (pentru săli și minimizarea deplasărilor) |
| `RoomType` | Tip de sală (nomenclator: sistem + configurabile) |
| `Room` | Sală |
| `EducationCycle` | Nivel de învățământ cu interval de clase X–Y (de ex. Gimnaziu V–VIII) |
| `GradeLevel` | An de studiu din ciclu (V, VI, …, IX, …); `0` = clasa pregătitoare |
| `Profile` / `Specialization` | Profil (Real, Uman, Tehnologic…) și specializare (Mate-Info…) |
| `StudentClass` | Clasa de elevi într-un an școlar (de ex. „IX A”) |
| `StudentGroupSet` / `StudentGroup` | Împărțirea clasei în grupe, pe criterii (limbă străină, laborator…) |
| `Subject` | Disciplină |
| `ActivityType` | Tip de activitate: Teorie, Laborator, Practică, Seminar… |
| `Teacher` | Identitatea profesorului, comună instituțiilor (opțional legată de `User`) |
| `TeacherInstitution` | Profesorul într-o instituție (cod, denumire compactă, culoare, stare); referința folosită de orar |
| `TeacherSubject` | Disciplinele pe care le poate preda profesorul în instituție (M:N) |

### 2.2 Specific Orar

| Entitate | Descriere |
|---|---|
| `Shift` | Schimb (Dimineață, După-amiază…) per an școlar, cu parametrii de generare a intervalelor |
| `ShiftBreak` | Pauze speciale (de ex. după ora a 3-a, 20 min) |
| `TimeSlot` | Interval orar concret (ora nr. N, început–sfârșit), opțional diferit pe zi |
| `ShiftGradeLevel` | Schimbul implicit al unui an de studiu (folosit la generarea claselor) |
| `SubjectRoomRequirement` | Disciplină (+ tip activitate) → tip sală: obligatorie / preferată / permisă |
| `TeacherYearSettings` | Norma și limitele profesorului într-un an școlar |
| `AvailabilityRule` | Indisponibilități și preferințe pe zi/interval pentru profesor, sală sau clasă |
| `CurriculumPlan` / `CurriculumPlanItem` | Plan de învățământ (plan-cadru) și liniile lui |
| `ClassCurriculumOverride` | Particularizarea planului pentru o clasă |
| `TeachingAssignment` | **Încadrarea** (entitatea centrală) |
| `TeachingAssignmentCoTeacher` / `TeachingAssignmentAudience` | Extensii opționale: predare în echipă și clase reunite (vezi Q6) |
| `ConstraintDefinition` | Catalog de restricții/preferințe (sistem) |
| `ScheduleRule` | Restricție/preferință configurată pe an școlar, cu pondere și parametri |
| `Timetable` | Versiune de orar (Draft / Publicat / Arhivat) |
| `TimetableEntry` | Poziție în orar (zi + interval + clasă/grupă + disciplină + profesor + sală + IsLocked) |
| `GenerationRun` | Execuție a motorului de generare (parametri, scor, jurnal, durată) |
| `TimetableException` | Modificări punctuale pe dată: anulare, mutare, suplinire, oră suplimentară |

### 2.3 Integrare Jurnal (amânată – dezvoltare viitoare)

> **Decizie:** scos din planificarea actuală. Secțiunea rămâne ca referință pentru un viitor modul de catalog.

| Entitate | Descriere |
|---|---|
| `LessonSession` | Ora datată (instanța concretă a unei poziții din orar la o dată calendaristică), cu stare: Planificată / Realizată / Anulată / Reprogramată / Suplinită |

> Dacă Jurnalul există deja în alt sistem sau repository, `LessonSession` devine **contractul de integrare** (tabelă sau API). Dacă Jurnalul va fi construit în ProTIC, `LessonSession` este chiar „ora din Jurnal”, de care se vor lega prezențele, notele și tema lecției. Vezi Q1.

---

## 3. Modificări necesare entităților existente

Modificările sunt minime și compatibile retroactiv.

| Entitate/Componentă | Modificare | Motiv |
|---|---|---|
| `User` | Fără coloane noi obligatorii. Relație nouă 1:N spre `UserInstitution`; relație opțională 1:0..1 spre `Teacher` (o singură identitate de profesor per cont, comună instituțiilor) | Multi-instituție; legarea profesorului de cont |
| `User.Role` | Se păstrează pentru rolurile globale (`Admin` = administrator de platformă). Rolurile pe instituție (`InstitutionAdmin`, `TimetableManager`, `Director`, `Secretariat`, `Teacher`, `Viewer`) se stochează în `UserInstitutionRoles` (M:N; *decizie: un utilizator poate avea mai multe roluri în aceeași instituție*) | Autorizare per tenant fără a rupe codul existent |
| Login (`AccountController`) | La autentificare se adaugă claim-urile `NameIdentifier` și instituția activă (doar ca preferință). *Implementat:* rolurile pe instituție **nu** se pun în cookie; se citesc din baza de date la fiecare cerere, astfel încât revocarea unui rol sau a apartenenței are efect imediat. Utilizatorii cu mai multe instituții fără una implicită aleg instituția după login | Izolarea datelor |
| `ApplicationDbContext` | `DbSet`-uri noi; configurări Fluent API în clase `IEntityTypeConfiguration<T>` separate (`Data/Configurations/Orar/…`); **filtre globale** `HasQueryFilter(e => e.InstitutionId == _tenant.InstitutionId)` | Izolare; evitarea unui `OnModelCreating` uriaș |
| `Program.cs` | Înregistrare `ITenantContext`, servicii Orar, `BackgroundService` pentru generare, politici de autorizare (`AddAuthorization(o => o.AddPolicy("OrarEdit", …))`) | — |
| Navigație (`_Layout` / `NavigationViewComponent`) | Intrare fixă „Orar”, vizibilă după rol (nu se folosește tabela `Menus`) | Meniul Orar este funcțional, nu de conținut |
| Publicare (`FolderProfile.pubxml`) | `RuntimeIdentifier` `win-x86` → **`win-x64`** (sau `linux-x64`) | OR-Tools nu are binare native x86 |
| Resurse `.resx` | Chei noi ro/en pentru modulul Orar | Convenția de localizare existentă |

---

## 4. Modelul relațional propus

Convenții:

- PK `int Id IDENTITY`, cu excepția tabelelor de legătură (PK compus).
- Toate tabelele tenant au `InstitutionId` direct **sau** prin `SchoolYearId`. Tabelele de nivel înalt denormalizează `InstitutionId` pentru filtrare și indexare.
- Ora din zi se stochează ca `time(0)`, iar datele ca `date`.
- Enum-urile se stochează ca `tinyint`, cu `CHECK` pe valorile permise. EF Core: `HasConversion<byte>()`.
- `DayOfWeek`: 1 = Luni … 7 = Duminică (ISO, nu enum-ul .NET, care începe cu Duminică = 0).
- Ștergeri: `ON DELETE NO ACTION` implicit (SQL Server interzice căile multiple de cascadă). Ștergerea logică se face prin `IsActive` pentru nomenclatoare.
- Concurență: `RowVersion rowversion` pe `Timetable`, `TimetableEntry` și `TeachingAssignment`.
- Audit: `CreatedAt`, `CreatedByUserId`, `UpdatedAt`, `UpdatedByUserId` pe entitățile editabile (omise mai jos pentru concizie).

### 4.1 Nucleu: instituții și utilizatori

> *Actualizat după decizii (implementat în Etapa 1, migrația `AddInstitutions`).* Coloanele de audit `CreatedByUserId`, `UpdatedByUserId`, `ReviewedByUserId`, `AssignedByUserId` nu au FK, intenționat: ștergerea unui utilizator (funcționalitate existentă) nu trebuie blocată de istoric.

**Institutions**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| Name | nvarchar(200) NOT NULL | |
| ShortName | nvarchar(50) NULL | |
| Code | nvarchar(30) NOT NULL | Cod SIIIR sau cod intern, normalizat la majuscule; **UNIQUE** |
| FiscalCode | nvarchar(20) NULL | Opțional |
| Address | nvarchar(250) NOT NULL | |
| City, County | nvarchar(100) NOT NULL | |
| Email | nvarchar(150) NULL | |
| Phone | nvarchar(30) NULL | |
| Website | nvarchar(200) NULL | |
| IsActive | bit NOT NULL DEFAULT 1 | Activare/dezactivare; fără ștergere fizică dacă există date asociate (FK restrictive) |
| CreatedAt, CreatedByUserId | datetime2(0), int NULL | Audit |
| UpdatedAt, UpdatedByUserId | datetime2(0) NULL, int NULL | Audit |

**InstitutionRequests** (solicitări de înregistrare)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| Name … Website | ca în `Institutions` | Datele instituției solicitate |
| RequestedByUserId | int FK → Users (CASCADE) NOT NULL | |
| RequestedAt, UpdatedAt | datetime2(0) | |
| Status | tinyint NOT NULL | 0 = Pending, 1 = Approved, 2 = Rejected, 3 = Cancelled; **CHECK** |
| ReviewedByUserId, ReviewedAt | int NULL, datetime2(0) NULL | |
| ReviewNotes | nvarchar(1000) NULL | **CHECK**: obligatoriu (nevid) când Status = Rejected |
| InstitutionId | int FK → Institutions NULL | **CHECK**: obligatoriu când Status = Approved; **UNIQUE filtrat** |
| PreviousRequestId | int FK → InstitutionRequests NULL | Solicitarea respinsă din care a fost creată |
| RowVersion | rowversion | Concurență optimistă la editarea de către solicitant |

Aprobarea rulează într-o singură tranzacție: preluarea atomică a cererii (`UPDATE … WHERE Status = Pending`, care blochează rândul până la commit), verificarea codului, crearea instituției, apartenența solicitantului cu rolul `InstitutionAdmin`, închiderea cererii. Aprobările concurente produc o singură instituție. Un cod deja existent oprește aprobarea și **nu** acordă acces solicitantului.

**InstitutionRoles** (catalog, populat prin seed): Id, Code (**UNIQUE**), Name, SortOrder. Valori: `InstitutionAdmin`, `TimetableManager`, `Director`, `Secretariat`, `Teacher`, `Viewer`.

**UserInstitutions**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| UserId | int FK → Users (CASCADE) | **UNIQUE (UserId, InstitutionId)** |
| InstitutionId | int FK → Institutions (RESTRICT) | |
| IsActive | bit NOT NULL DEFAULT 1 | Dezactivarea apartenenței |
| IsDefault | bit NOT NULL | Instituția selectată implicit la login; **UNIQUE filtrat (UserId) WHERE IsDefault = 1** |
| CreatedAt/By, UpdatedAt/By | | Audit |

**UserInstitutionRoles**: (UserInstitutionId FK CASCADE, InstitutionRoleId FK RESTRICT) PK, AssignedAt, AssignedByUserId.

Regulă de business: ultimul administrator activ al unei instituții active nu poate fi eliminat, dezactivat sau lipsit de rol (verificare într-o tranzacție `SERIALIZABLE`; aceeași regulă blochează ștergerea utilizatorului din Administrare › Utilizatori).

### 4.2 An școlar și calendar *(implementat în etapa 2.1)*

**SchoolYears** (`IInstitutionScoped`, filtru global pe instituția activă)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | **AK (Id, InstitutionId)** – ținta FK compus din `CalendarPeriods` |
| InstitutionId | int FK → Institutions NOT NULL | Restrict; setat întotdeauna din instituția activă, niciodată din formular |
| Name | nvarchar(20) NOT NULL | Propus automat din date („2026–2027”); **UNIQUE (InstitutionId, Name)** |
| StartDate, EndDate | date NOT NULL | **CHECK (EndDate > StartDate)**; maximum 366 de zile; **fără suprapunere** între anii aceleiași instituții (validare în serviciu, sub blocare `UPDLOCK` pe rândul instituției) |
| IsCurrent | bit NOT NULL | **UNIQUE filtrat (InstitutionId) WHERE IsCurrent = 1**; schimbarea anului curent: tranzacție (dezactivare + activare) |
| WorkingDaysMask | tinyint NOT NULL DEFAULT 31 | Bitmask Lu (bit 0) … Du (bit 6); **CHECK 1–127** (cel puțin o zi) |
| WeekMode | tinyint NOT NULL DEFAULT 0 | 0 = săptămână unică, 1 = A/B; **CHECK: WeekMode = 1 ⇒ WeekAReferenceDate NOT NULL** |
| WeekAReferenceDate | date NULL | Luni dintr-o săptămână „A” (validare în serviciu); alternanța este calendaristică, continuă și în vacanțe |
| Status | tinyint NOT NULL DEFAULT 0 | 0 Configurare / 1 Activ / 2 Închis; **CHECK NOT (IsCurrent = 1 AND Status = 2)**; anul închis este read-only |
| CopiedFromSchoolYearId | int FK → SchoolYears NULL | Restrict; aceeași instituție (validare în serviciu); operația de copiere nu este încă implementată |
| CreatedAt/By, UpdatedAt/By, RowVersion | | Audit + concurență optimistă |

Tranziții: Configurare → Activ (activare) → Închis (închidere; nu pentru anul curent) → Activ (redeschidere). Ștergerea fizică doar pentru anii fără perioade, necurenți și nereferiți prin `CopiedFromSchoolYearId`.

**CalendarPeriods** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId, SchoolYearId | int NOT NULL | **FK compus (SchoolYearId, InstitutionId) → SchoolYears (Id, InstitutionId)**, Restrict: o perioadă nu poate aparține unui an din altă instituție |
| Type | tinyint NOT NULL | 1 Modul de învățare, 2 Vacanță, 3 Sărbătoare legală, 4 Școala altfel, 5 Săptămâna verde, 6 Examene, 7 Simulări, 8 Zi de recuperare, 9 Alte activități, 10 Suspendare cursuri |
| Name | nvarchar(150) NOT NULL | |
| StartDate, EndDate | date NOT NULL | **CHECK (EndDate >= StartDate)**; perioade de o zi permise; în intervalul anului (serviciu) |
| HasRegularClasses | bit NOT NULL | Fix după tip pentru module/recuperări (1) și vacanțe/sărbători/suspendări (0, **CHECK**); configurabil pentru activitățile speciale (4–7, 9) |
| ActsAsDayOfWeek | tinyint NULL | Doar pentru recuperări: ziua (1 = Lu … 7 = Du) al cărei orar se aplică; **CHECK: Type = 8 ⇔ ActsAsDayOfWeek 1–7, o singură zi, cu ore**; ziua recuperată trebuie să fie zi lucrătoare |
| Notes | nvarchar(1000) NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | |

Perioadele se aplică întregii instituții; restrângerea pe cicluri/ani de studiu (`AppliesToCycleId` / `AppliesToGradeLevelId`) se adaugă odată cu nomenclatoarele respective. Modificările perioadelor unui an sunt serializate prin `UPDLOCK, HOLDLOCK` pe rândul anului.

**Calcul (`ISchoolCalendarService` / `SchoolCalendar`)** – zilele nu se persistă, se calculează. Pentru orice dată: zi de activitate, orar regulat, tip de activitate, ziua efectivă a orarului, săptămâna A/B, perioadele aplicabile. Prioritate (prima regulă aplicabilă): în afara anului → recuperare (orarul zilei `ActsAsDayOfWeek`) → sărbătoare legală → suspendare → activitate specială într-o zi lucrătoare (activitate școlară; orar regulat doar dacă perioada o cere) → vacanță → zi nelucrătoare → modul (ore). Dacă există module, o zi lucrătoare din afara modulelor nu are ore (intervalul administrativ ≠ intervalele efective de cursuri); fără module, fiecare zi lucrătoare a anului are ore.

Suprapuneri permise: sărbători, suspendări, activități speciale și recuperări în module; sărbători și suspendări în vacanțe sau activități speciale; activități speciale fără ore și recuperări în vacanțe. Respinse: două perioade de același tip; modul ↔ vacanță; două activități speciale diferite; recuperare peste sărbătoare/suspendare/activitate specială; activitate specială cu ore într-o vacanță.

Sumarul (zile cu orar regulat, săptămâni cu ore, zile de vacanță, zile cu activități speciale, zile de recuperare, distribuția pe zile ale săptămânii cu recuperările la ziua efectivă) se calculează pe tipul unic rezultat al fiecărei zile, deci fără dublă numărare.

**Drepturi** (instituția activă, rolurile se cumulează): InstitutionAdmin – tot; TimetableManager – ani (inclusiv anul curent și activarea) și calendar, fără închidere/redeschidere; Director – vizualizare, activare, închidere, redeschidere; Secretariat, Teacher, Viewer – vizualizare.

**Selecția anului** în zona Orar: preferință per browser (cookie „instituție:an”), validată la fiecare cerere; implicit anul curent; nu modifică anul curent al instituției; la schimbarea instituției se revine la anul curent al noii instituții.

> **Idee de viitor (neimplementată):** un catalog național, la nivel de platformă, al structurii anului școlar (module, vacanțe, sărbători legale, vacanța mobilă pe județe, Școala altfel, Săptămâna verde, simulări, perioade diferite pentru clasele terminale, zile de recuperare), din care instituțiile importă și apoi personalizează calendarul propriu. Aceeași filozofie se poate aplica ulterior disciplinelor și planurilor-cadru.

### 4.3 Clădiri, tipuri de săli, săli *(implementat în etapa 2.2)*

Toate entitățile aparțin instituției și **nu depind de anul școlar** (o sală fizică nu se schimbă anual și nu se duplică pe ani); excepție: tipurile de sală de sistem, comune tuturor instituțiilor. Integritatea „aceeași instituție” este garantată în bază prin **chei străine compuse** către cheia alternativă `(Id, InstitutionId)` a clădirilor.

**Buildings** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | **AK (Id, InstitutionId)** – ținta FK compuse din `Rooms` și `BuildingDistances` |
| InstitutionId | int FK → Institutions NOT NULL | Restrict |
| Code | nvarchar(20) NOT NULL | **UNIQUE (InstitutionId, Code)**; majuscule |
| Name | nvarchar(100) NOT NULL | **UNIQUE (InstitutionId, Name)** |
| Address | nvarchar(250) NULL | |
| IsActive | bit NOT NULL | |
| Notes | nvarchar(500) NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | Audit + concurență optimistă |

Clădirile sunt opționale pentru săli. Lista afișează numărul sălilor active și capacitatea lor totală. Ștergerea fizică doar fără săli (se șterg și timpii de deplasare); dezactivarea unei clădiri cu săli active cere o rezolvare explicită: mutarea sălilor în altă clădire activă (sau fără clădire) ori dezactivarea lor.

**BuildingDistances** (`IInstitutionScoped`) – timpi de deplasare, un singur rând pe pereche

| Coloană | Tip | Note |
|---|---|---|
| BuildingAId, BuildingBId | int, PK compus | **CHECK (BuildingAId < BuildingBId)**: perechea este stocată o singură dată, matricea este simetrică |
| InstitutionId | int NOT NULL | **FK compuse (BuildingAId, InstitutionId)** (Cascade) și **(BuildingBId, InstitutionId)** → Buildings (Id, InstitutionId) |
| TravelMinutes | smallint NOT NULL | **CHECK 0–240**; zero este o valoare reală; **lipsa rândului = timp necunoscut** |
| UpdatedAt/By | | |

Editarea se face într-o matrice (clădirile active pe rânduri și coloane, diagonala needitabilă); modificarea unei celule actualizează și celula simetrică, iar celula golită șterge rândul.

**RoomTypes**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NULL | NULL = tip de sistem; **CHECK (IsSystem = 1 AND InstitutionId IS NULL) OR (IsSystem = 0 AND InstitutionId IS NOT NULL)** |
| Code | nvarchar(30) NOT NULL | **UNIQUE (Code) WHERE InstitutionId IS NULL** și **UNIQUE (InstitutionId, Code) WHERE InstitutionId IS NOT NULL**; un tip propriu nu poate folosi codul unui tip de sistem (serviciu) |
| Name | nvarchar(100) NOT NULL | |
| Description | nvarchar(300) NULL | |
| Color | char(7) NOT NULL | HEX, **CHECK LIKE '#[0-9A-Fa-f]×6'**; afișată ca insignă (pastel) |
| IsSystem, IsActive | bit NOT NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | |

Tipuri de sistem inserate prin migrație (idempotent, `HasData`), fiecare cu o culoare pastel distinctă: GENERAL – Sală de clasă, INFO – Laborator informatică, CHIM – Laborator chimie, FIZ – Laborator fizică, BIO – Laborator biologie, SPORT – Sală de sport, TEREN – Teren de sport, MULTI – Sală multifuncțională, ATELIER – Atelier, AMF – Amfiteatru. Sunt **doar citire** pentru instituții (serviciu + verificare în `SaveChanges`); le gestionează administratorul platformei (Administrare › Tipuri de săli de sistem). Filtrul global arată tipurile de sistem și pe cele ale instituției active.

**Rooms** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NOT NULL | Restrict |
| Code | nvarchar(20) NOT NULL | **UNIQUE (InstitutionId, Code)** |
| Name | nvarchar(100) NOT NULL | |
| RoomTypeId | int FK → RoomTypes NOT NULL | Restrict; tip de sistem sau propriu al instituției (serviciu) |
| Capacity | smallint NOT NULL | **CHECK 1–2000** |
| EquippedSeats | smallint NULL | **CHECK NULL sau 0 ≤ EquippedSeats ≤ Capacity** (de ex. nr. de calculatoare) |
| BuildingId | int NULL | **FK compus (BuildingId, InstitutionId) → Buildings (Id, InstitutionId)**, Restrict |
| Floor | smallint NULL | 0 = parter, negativ = subsol; **CHECK −10…200** |
| MaxConcurrentActivities | tinyint NOT NULL DEFAULT 1 | **CHECK 1–50**; >1 pentru sala de sport sau terenuri care găzduiesc mai multe clase (vezi Q7) |
| IsActive | bit NOT NULL | Dezactivarea nu afectează istoricul; o sală nu se poate reactiva cât timp tipul sau clădirea ei este inactivă |
| Notes | nvarchar(500) NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | |

Ștergerea fizică doar fără dependențe (deocamdată nu există; FK-urile viitoare vor fi Restrict). **Generarea în serie**: prefix cod + interval numeric + număr minim de cifre (de ex. A101–A110), prefix denumire și valorile comune; previzualizare cu deselectare individuală, codurile existente evidențiate și excluse, maximum 200 de săli, salvare tranzacțională fără suprascriere. Modificările sunt serializate prin `UPDLOCK, HOLDLOCK` pe rândul instituției.

**Interfața** (Orar › Configurare › Săli și infrastructură): tab-urile Săli (implicit; sumar compact cu sălile active, locurile, locurile echipate și distribuția pe tipuri; filtre după cod/denumire, clădire, etaj, tip, capacitate minimă, stare), Tipuri de săli, Clădiri (cu „Timpi de deplasare”). Adăugarea și editarea se fac în dialoguri; operațiile se salvează asincron, păstrând tab-ul și filtrele.

**Drepturi**: InstitutionAdmin și TimetableManager – tot; Secretariat – săli și clădiri (fără tipuri de săli); Director, Teacher, Viewer – vizualizare; administratorul platformei – tipurile de sistem.

Restricțiile de disponibilitate ale sălilor se definesc ulterior în `AvailabilityRules` (§4.7); asocierea disciplină ↔ tip de sală se face odată cu disciplinele.

### 4.4 Structura de învățământ, clase, grupe *(structura: implementată în etapa 2.3; clasele și grupele: în etapa 3.2)*

Structura de învățământ aparține instituției și **nu depinde de anul școlar** (ca sălile). Tabelele au coloanele comune `InstitutionId` (FK Restrict), `DisplayOrder` (**CHECK 0–9999**), `IsActive`, audit (`CreatedAt/By`, `UpdatedAt/By`) și `RowVersion`, plus cheia alternativă **(Id, InstitutionId)**, ținta cheilor străine compuse care garantează în bază că părintele și copilul aparțin aceleiași instituții. Codurile se salvează cu majuscule.

**EducationCycles** (`IInstitutionScoped`) – ciclu de învățământ cu interval configurabil de clase

| Coloană | Tip | Note |
|---|---|---|
| Code | nvarchar(20) NOT NULL | **UNIQUE (InstitutionId, Code)** |
| Name | nvarchar(100) NOT NULL | **UNIQUE (InstitutionId, Name)** |
| GradeFrom, GradeTo | tinyint NOT NULL | **CHECK (GradeFrom <= GradeTo AND GradeTo <= 14)**; 0 = clasa pregătitoare. Exemple: Primar 0–4, Gimnazial 5–8, Liceal 9–12, Liceal extins 9–13, particular 5–12. Intervalele ciclurilor se pot suprapune |
| Color | char(7) NOT NULL | HEX pastel (**CHECK**) |

**GradeLevels** (`IInstitutionScoped`) – an de studiu al ciclului (V, IX…), **nu** clasă concretă (V A, IX C)

| Coloană | Tip | Note |
|---|---|---|
| EducationCycleId | int NOT NULL | **FK compus (EducationCycleId, InstitutionId) → EducationCycles**, Cascade |
| GradeNumber | tinyint NOT NULL | **CHECK 0–14**; **UNIQUE (EducationCycleId, GradeNumber)** |
| DisplayName | nvarchar(50) NOT NULL | „Clasa a V-a”, „Clasa pregătitoare”; editabil |
| ShortName | nvarchar(10) NOT NULL | „V”, „P”; editabil |

Nivelurile se **generează automat** la crearea ciclului (5 – Clasa a V-a – V). La **schimbarea intervalului**: se afișează întâi efectul (niveluri adăugate, reactivate, rămase în afara intervalului) și se salvează după confirmare; se adaugă doar nivelurile lipsă, cele existente își păstrează `Id`-ul și denumirile, iar cele rămase în afară **nu se șterg niciodată automat** (implicit se dezactivează, opțional rămân active). Un nivel din afara intervalului nu se poate reactiva, dar se poate șterge explicit; un nivel din interval doar se dezactivează. Ștergerea este blocată de clase prin FK Restrict (`StudentClasses`), iar un nivel cu clase active într-un an neînchis nu se poate dezactiva (etapa 3.2). Un nivel este utilizabil doar dacă el și ciclul lui sunt active.

**EducationTracks** (`IInstitutionScoped`) – filiere: Teoretică, Tehnologică, Vocațională. Code (**UNIQUE (InstitutionId, Code)**), Name (**UNIQUE (InstitutionId, Name)**), Description nvarchar(500) NULL.

**EducationTrackCycles** (`IInstitutionScoped`) – ciclurile în care se folosește filiera (mai multe-la-mai multe, opțional: ciclurile fără filiere nu au rânduri). PK (EducationTrackId, EducationCycleId); **FK compuse** către ambele, Cascade.

**Profiles** (`IInstitutionScoped`) – EducationTrackId (**FK compus (EducationTrackId, InstitutionId)**, Restrict), Code (**UNIQUE (InstitutionId, Code)**), Name (**UNIQUE (EducationTrackId, Name)**), Description. Exemple: Teoretică – Real, Umanist; Tehnologică – Tehnic, Servicii, Resurse naturale și protecția mediului; Vocațională – Artistic, Sportiv, Pedagogic, Teologic, Militar.

**Specializations** (`IInstitutionScoped`) – ProfileId (**FK compus (ProfileId, InstitutionId)**, Restrict), Code (**UNIQUE (InstitutionId, Code)**), Name (**UNIQUE (ProfileId, Name)**), ShortName nvarchar(20) NULL, Description. Exemple: Real – MI Matematică-informatică, SN Științe ale naturii; Umanist – FIL Filologie, SS Științe sociale. Instituțiile își definesc propriile specializări. **Filiera nu se stochează**: se deduce din profil.

**StudyRegimes** (`IInstitutionScoped`) – Normal, Intensiv, Bilingv: Code, Name (unice în instituție), Description. Regimul **nu face parte din denumirea specializării**; disciplina de intensiv și limba de predare se configurează ulterior (pe clasă / planul de învățământ), fără FK către discipline inexistente acum.

**Reguli de activare** (ierarhia filieră → profil → specializare): un copil nu se poate activa cât timp părintele este inactiv; dezactivarea unui părinte dezactivează și copiii activi (cu confirmare care afișează numărul lor); activarea nu se propagă. Ștergerea fizică doar fără copii (filieră fără profiluri, profil fără specializări); dependențele viitoare (clase) vor fi FK Restrict, iar eroarea bazei se transformă în mesajul „dezactivați-l”. Toate scrierile sunt serializate pe instituție (`UPDLOCK, HOLDLOCK` pe rândul instituției), iar unicitatea este verificată în serviciu și garantată de indecșii unici.

**Configurare rapidă**: dialog cu bife pentru Învățământ primar (PRI 0–4), Învățământ gimnazial (GIM 5–8), Învățământ liceal (LIC 9–12), Filiera teoretică / tehnologică / vocațională (cu profilurile de mai sus; filiera teoretică și specializările MI, SN, FIL, SS) și Regimuri de studiu (NORMAL, INTENSIV, BILINGV). Previzualizarea arată ce se creează și ce există deja; aplicarea este tranzacțională, **nu suprascrie nimic** (elementele cu același cod sau aceeași denumire sunt sărite) și poate fi repetată. Filierele noi se asociază ciclului liceal.

**Interfața** (Orar › Configurare › Structura de învățământ): tab-urile Cicluri și niveluri (un card pe ciclu, cu nivelurile lui), Filiere, Profiluri (filtru după filieră), Specializări (filtre după filieră și profil; afișează filiera dedusă), Regimuri de studiu; butonul „Configurare rapidă”. Dialoguri pentru adăugare și editare; operațiile se salvează asincron, păstrând tab-ul și filtrele.

**Drepturi**: InstitutionAdmin și TimetableManager – gestionare; Director, Secretariat, Teacher, Viewer – vizualizare.

### 4.4.1 Clase și grupe de elevi *(implementat în etapa 3.2)*

Clasele și grupele aparțin **anului școlar** (spre deosebire de structura de învățământ). Toate tabelele au `InstitutionId` și chei străine compuse cu `InstitutionId`, astfel încât baza garantează că toate referințele unei clase aparțin aceleiași instituții. Clasele unui an închis sunt doar în citire.

**StudentClasses** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| SchoolYearId | int NOT NULL | FK compus (SchoolYearId, InstitutionId) → SchoolYears, Restrict |
| GradeLevelId | int NOT NULL | FK compus → GradeLevels, Restrict |
| Suffix | nvarchar(10) NOT NULL | „A”…„Z”, „AA”…; majuscule; **UNIQUE (SchoolYearId, GradeLevelId, Suffix)**; CHECK LEN > 0 |
| DisplayName | nvarchar(30) NOT NULL | Persistat: `ShortName` al nivelului + sufix („IX A”); recalculat la redenumirea nivelului (în anii neînchiși) |
| SpecializationId | int NULL | FK compus → Specializations, Restrict; **profilul și filiera se deduc**; specializarea trebuie să aparțină unei filiere asociate ciclului nivelului |
| StudyRegimeId | int NULL | FK compus → StudyRegimes, Restrict; NULL = regim nespecificat (la clasele preluate fără regim) |
| IntensiveSubjectId | int NULL | FK compus → Subjects; obligatorie și folosită doar la regimul intensiv |
| TeachingLanguage | nvarchar(50) NULL | Doar la regimul bilingv |
| StudentCount | smallint NOT NULL | CHECK 0–999 |
| ShiftId | int NOT NULL | **FK compus (ShiftId, SchoolYearId, InstitutionId) → Shifts**: schimbul este obligatoriu din același an |
| IsShiftInherited | bit NOT NULL | 1 = schimbul implicit al nivelului (`ShiftGradeLevels`); 0 = schimb personalizat |
| HomeRoomId | int NULL | FK compus → Rooms (cheie alternativă nouă **Rooms (Id, InstitutionId)**); sala trebuie să fie activă și cu capacitate ≥ nr. elevi |
| FormTeacherInstitutionId | int NULL | FK compus → TeacherInstitutions; profesor activ, cu setări anuale active în anul clasei; dublul rol de diriginte este avertizare, nu eroare |
| PreviousYearClassId | int NULL | FK compus → StudentClasses, Restrict; **index unic filtrat**: o clasă sursă are cel mult o continuare (preluarea repetată nu dublează) |
| Color, IsActive, Notes, audit, RowVersion | | Notes nvarchar(500) |

Numărul de clase pe nivel **nu se stochează**: se numără rândurile.

**Schimbul moștenit și cel personalizat.** La crearea fără schimb ales se folosește schimbul implicit al nivelului (`IsShiftInherited = 1`); un nivel fără schimb implicit cere alegerea explicită. La salvarea schimburilor implicite pe niveluri (etapa 3.1) se oferă, implicit bifat, mutarea claselor care moștenesc schimbul; dacă utilizatorul refuză, clasele rămân pe vechiul schimb și devin personalizate. Clasele cu schimb personalizat nu se modifică. Un schimb folosit de clase nu se poate șterge.

**Reguli pe niveluri.** Un nivel cu clase active într-un an neînchis nu se poate dezactiva; ștergerea unui nivel cu clase este blocată de FK Restrict.

**Generarea claselor** (dialog „Generează clase”): pe fiecare nivel activ se cere **numărul total dorit** (nu numărul de adăugat). Sufixele lipsă se completează întâi în goluri (A, C existente, 4 dorite → B, D), apoi în continuare (A–Z, AA…); sufixele propuse se pot edita. Clasele existente nu se modifică. Previzualizarea este editabilă (nr. elevi, specializare, regim, schimb, sală, diriginte), cu deselectare de rânduri, aplicare în bloc și totaluri (existente, de creat, elevi estimați, distribuția pe schimburi). Salvarea este tranzacțională și **reverifică duplicatele pe server**; nimic nu se salvează înainte de confirmare. Maximum 60 de clase pe nivel.

**Preluarea claselor din anul anterior**: V A → VI A (același ciclu, nivelul următor activ); clasele terminale ale ciclului nu se promovează. Copiere selectivă (nr. elevi, specializare, regim, diriginte, sală, grupe); schimbul urmează schimbul implicit al nivelului țintă; elementele care nu mai sunt valabile (profesor fără setări în anul nou, sală prea mică/inactivă, specializare în afara ciclului) nu se copiază și apar ca note. Rândurile a căror clasă țintă există deja pornesc deselectate. Se setează `PreviousYearClassId`; sursele nu se modifică; o clasă promovată nu se poate șterge cât timp are continuare.

**StudentGroupSets** – Name nvarchar(50) (**UNIQUE (StudentClassId, Name)**), Description, `CoversWholeClass` (1 = setul acoperă toată clasa: suma grupelor trebuie să fie egală cu nr. elevi; 0 = set parțial, de ex. opționale: suma nu poate depăși nr. elevi), IsActive. FK compus (StudentClassId, InstitutionId), Cascade; cheie alternativă **(Id, StudentClassId, InstitutionId)**.

**StudentGroups** – Code nvarchar(10) (**UNIQUE (StudentGroupSetId, Code)**), Name nvarchar(50), StudentCount (CHECK 0–999), `SubjectId` NULL (disciplina proprie a grupei, de ex. limba a II-a: Germană / Franceză), Color, DisplayOrder. `StudentClassId` denormalizat, cu **FK compus (StudentGroupSetId, StudentClassId, InstitutionId)** → StudentGroupSets: grupa, setul și clasa sunt legate în bază; cheie alternativă (Id, StudentClassId) pentru FK-urile viitoare ale încadrării. Se păstrează **doar numerele de elevi**, nu elevii nominal.

**StudentGroupSetSubjects** – disciplinele pentru care se folosește setul, cu tipul de activitate opțional (FK compus (SubjectId, ActivityTypeId) → SubjectActivityTypes); UNIQUE (StudentGroupSetId, SubjectId, ActivityTypeId).

**Generarea grupelor**: după număr de grupe (30/2 → 15+15; 29/2 → 15+14; 31/3 → 11+10+10), după capacitate maximă (30, max. 12 → 10+10+10) sau după o sală (locurile echipate, de ex. laborator de informatică cu 15 locuri → cel puțin 2 grupe). Previzualizare înainte de salvare; un set existent cu același nume se înlocuiește doar cu confirmare. În interfață, seturile sunt bare segmentate proporționale: clic pe segment editează grupa, tragerea separatorului mută elevi între grupe vecine păstrând totalul, iar numerele se pot edita și direct (salvare cu verificare de concurență).

**Semantica grupelor pentru conflicte** (`IStudentGroupConflictService`, folosit de validatorul orarului):

- întreaga clasă și o grupă a ei → conflict;
- aceeași grupă de două ori → conflict;
- grupe **din același set** → fără conflict (pot lucra simultan);
- grupe **din seturi diferite** ale aceleiași clase → conflict (au elevi comuni);
- clase diferite → fără conflict;
- seturile complete trebuie să însumeze nr. elevi ai clasei, iar niciun set nu îl poate depăși. La schimbarea nr. de elevi ai clasei se raportează seturile afectate, fără a fi modificate.

**Repartizarea sălilor de bază** (tab „Repartizare săli”): tragere și plasare sau selector pe clasă. Culori: verde – se potrivește; galben – sala este sala de bază a altei clase dintr-un schimb care **se suprapune în timp** (pe zilele lucrătoare, ținând cont și de programele particularizate pe zile); roșu – capacitate insuficientă; gri – sală inactivă. Sălile inactive sau prea mici nu se pot atribui; suprapunerea este doar avertizare. O sală poate fi sala de bază a mai multor clase din schimburi diferite.

**Interfața** (Orar › Configurare › Clase și grupe): tab-urile Clase (carduri grupate pe cicluri și niveluri, restrângere/extindere, sau tabel sortabil; filtre după denumire, ciclu, nivel, filieră, profil, specializare, regim, schimb, clădire, fără sală, fără diriginte, configurare incompletă, stare; sumar cu clase active, elevi, medie, distribuție pe schimburi, fără sală, fără diriginte), Grupe de elevi și Repartizare săli. Dialogul clasei are tab-urile General, Structură (selecturi în cascadă; disciplina de intensiv doar la Intensiv, limba doar la Bilingv) și Organizare (schimb cu mini-timeline, sală cu clădire/etaj/tip/capacitate/locuri libere, diriginte cu avertizare).

**Drepturi**: InstitutionAdmin, TimetableManager și Secretariat – gestionare; Director, Teacher, Viewer – vizualizare.

### 4.5 Schimburi și intervale orare *(implementat în etapa 3.1)*

Schimburile aparțin instituției și **anului școlar** (Orar › Configurare › Schimburi și intervale orare, cu taburile
Schimburi, Editor intervale orare și Repartizare niveluri). Numărul de schimburi nu este limitat, nu există ore fixe în cod,
iar schimburile se pot suprapune în timp. Integritatea „același an / aceeași instituție” este garantată prin chei străine
compuse: `Shifts (SchoolYearId, InstitutionId) → SchoolYears`, iar tabelele copil folosesc cheile alternative ale schimbului.

**Shifts** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | **AK (Id, InstitutionId)** și **AK (Id, SchoolYearId, InstitutionId)** (ținta FK din `ShiftGradeLevels`) |
| InstitutionId, SchoolYearId | int NOT NULL | **FK compusă → SchoolYears (Id, InstitutionId)**, Restrict |
| Code | nvarchar(10) NOT NULL | **UNIQUE (SchoolYearId, Code)**; majuscule (de ex. DIM, DUP) |
| Name | nvarchar(50) NOT NULL | **UNIQUE (SchoolYearId, Name)** |
| StartTime | time(0) NOT NULL | Ora de început a programului standard |
| LessonDurationMinutes | tinyint NOT NULL | **CHECK 1–180** |
| BreakDurationMinutes | tinyint NOT NULL | Pauza obișnuită; **CHECK ≤ 180** (0 permis) |
| MaxLessonsPerDay | tinyint NOT NULL | Numărul de ore al programului standard; **CHECK 1–14** |
| Color | char(7) NOT NULL | **CHECK** `#RRGGBB`; se propune o culoare pastel nefolosită |
| DisplayOrder | int NOT NULL | **CHECK 0–9999**; cardurile se ordonează după ora de început |
| IsActive | bit NOT NULL | Un schimb inactiv rămâne cu intervalele lui, dar nu poate deveni schimb implicit |
| Notes | nvarchar(500) NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | Audit și concurență optimistă |

Ora de sfârșit **nu se stochează**: rezultă din intervalele efective.

**ShiftBreaks** – pauzele speciale: Id, InstitutionId, ShiftId (FK compusă, Cascade), AfterLessonNo tinyint (**CHECK 1–13**),
DurationMinutes tinyint (**CHECK ≤ 180**), Name nvarchar(50) NULL (de ex. „Pauza mare”). **UNIQUE (ShiftId, AfterLessonNo)**.
O pauză specială **înlocuiește** pauza obișnuită după ora respectivă (nu se adaugă la ea); după ultima oră nu urmează pauză
(validat de serviciu față de `MaxLessonsPerDay`).

**TimeSlots**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | Id-urile se păstrează la regenerare (actualizare după `LessonNo`) |
| InstitutionId, ShiftId | int NOT NULL | FK compusă → Shifts, Cascade |
| DayOfWeek | tinyint NULL | **NULL = programul standard**; 1 = luni … 7 = duminică = program particularizat; **CHECK** |
| LessonNo | tinyint NOT NULL | **CHECK 1–14** |
| StartTime, EndTime | time(0) NOT NULL | **CHECK (EndTime > StartTime)** – exclude și trecerea peste miezul nopții |
| IsManuallyEdited | bit NOT NULL | Punct fix la regenerare |
| IsActive | bit NOT NULL | Păstrat în model; serviciile folosesc doar intervalele active (fără comutator în interfață) |
| CreatedAt/By, UpdatedAt/By | | |

Unicitate: **un singur index `UX_TimeSlots_Shift_Day_Lesson` UNIQUE (ShiftId, DayOfWeek, LessonNo), fără filtru**. Spre deosebire
de ce presupunea versiunea inițială a analizei, SQL Server tratează valorile NULL ca **egale** într-un index unic, deci același
index împiedică și două intervale cu același număr în programul standard (`DayOfWeek IS NULL`); nu e nevoie de un index
filtrat separat (EF ar fi adăugat implicit filtrul `IS NOT NULL`, eliminat explicit cu `HasFilter(null)`).

**ShiftGradeLevels** – schimbul implicit al unui nivel de studiu: PK (ShiftId, GradeLevelId); SchoolYearId și InstitutionId
denormalizate; FK (ShiftId, SchoolYearId, InstitutionId) → Shifts (Restrict), FK (GradeLevelId, InstitutionId) → GradeLevels
(Cascade). **UNIQUE (SchoolYearId, GradeLevelId)** – un singur schimb implicit pe nivel și an. Clasa va putea suprascrie
valoarea (`StudentClasses.ShiftId`, etapa claselor).

#### Generarea intervalelor (model cu puncte fixe)

Un program = parametri `{început, durata orei, pauza, număr de ore, pauze speciale}` + **puncte fixe** (intervalele modificate
manual). Generarea este liniară: ora *n* începe la `sfârșit(n−1) + pauzăDupă(n−1)`, unde `pauzăDupă` este pauza specială, dacă
există, altfel pauza obișnuită; un punct fix își păstrează orele, iar calculul continuă de la sfârșitul lui. Exemplul de
acceptanță (08:00, 50 min, pauze 10 min, pauză de 20 min după ora 3, 7 ore) dă 08:00–08:50, 09:00–09:50, 10:00–10:50,
11:10–12:00, 12:10–13:00, 13:10–14:00, 14:10–15:00. Un conflict apare când o oră ar începe înainte de sfârșitul celei
anterioare sau ar trece de 23:59; conflictele se raportează exact („Ora 3 ar fi 10:20–11:20, dar ora modificată manual 4
începe la 10:30”). Punctele fixe ale unui program existent = intervalele marcate manual + orice interval care nu este unde
l-ar pune parametrii, astfel încât un program salvat se reproduce identic.

Algoritmul există o singură dată pe server (`TimeSlotMath`, folosit de `ITimeSlotGenerationService`) și este oglindit în
`wwwroot/js/shift-engine.js` pentru previzualizare; testele verifică ambele implementări pe aceleași cazuri. Serverul revalidează
totul la salvare.

**Zilele particularizate** stochează doar intervalele (`DayOfWeek` = ziua); parametrii lor se deduc din intervale (durata și pauza
cele mai frecvente, pauzele diferite devin pauze speciale), fără tabelă suplimentară. Un program particularizat este complet
pentru ziua respectivă (nu se completează automat orele lipsă) și este permis doar în zilele lucrătoare ale anului.

**Regenerarea** (din dialogul schimbului sau „Regenerează”): „păstrând intervalele modificate manual” (implicit) sau „integral”;
se afișează diferențele înainte de confirmare; zilele particularizate se înlocuiesc doar cu bifă explicită; id-urile intervalelor
existente se păstrează.

#### Servicii

- `IShiftService` – lista și cardurile, adăugare (cu generarea intervalelor), duplicare (parametri, pauze, intervale, zile
  particularizate; nu și nivelurile), editare cu regenerare, activare/dezactivare, ștergere (refuzată cât timp schimbul este
  implicit pentru niveluri), salvarea tranzacțională a editorului (toate programele, cu verificarea `RowVersion`), intervalele
  efective pe zi, schimbul implicit al unui nivel, matricea niveluri × schimburi.
- `ITimeSlotGenerationService` – generare, previzualizare, planul de regenerare (diferențe).
- `ITimeSlotValidationService` – validarea parametrilor și a programelor (durata > 0, pauze ≥ 0, 1–14 ore, sfârșit > început,
  fără suprapuneri în același schimb și zi, ordine cronologică, fără trecere peste miezul nopții, fără pauze speciale duble),
  **suprapunerea pe timp real** între schimburi (13:10–14:00 vs 13:00–13:50 = 40 min; intervalele care doar se ating nu se
  suprapun), pauza dintre două ore, ore consecutive, totaluri. Suprapunerile între schimburi diferite sunt permise și doar
  evidențiate.
- `IShiftCopyService` – „Preia schimburile din anul anterior”: selecție, previzualizare (nou / există / denumire ocupată), fără
  dubluri; înlocuirea unui schimb existent cere confirmare explicită; zilele particularizate nelucrătoare în anul țintă nu se copiază;
  schimbul implicit se copiază doar pentru nivelurile fără schimb (sau cu înlocuire).

Drepturi: InstitutionAdmin și TimetableManager administrează; Director, Secretariat, Teacher și Viewer doar vizualizează. Anii
școlari închiși sunt doar pentru citire. Intervalele și cardurile sunt izolate pe instituție (filtru global + chei compuse).

> **Suprapunerile se verifică pe timpul real** (`StartTime`/`EndTime`), nu pe `LessonNo`. Ora a 6-a din schimbul I se poate suprapune cu ora 1 din schimbul II.

### 4.6 Discipline și profesori *(disciplinele: implementate în etapa 2.4; profesorii: implementați în etapa 2.5)*

Disciplinele, tipurile de activitate și compatibilitatea cu sălile aparțin instituției și **nu depind de anul școlar**
(Orar › Configurare › Discipline, cu taburile Discipline, Tipuri de activități și Compatibilitate săli). Integritatea
„aceeași instituție” este garantată în bază prin **chei străine compuse** către cheia alternativă `(Id, InstitutionId)`
a disciplinelor. Numărul de ore pe săptămână nu se stabilește aici, ci în planurile de învățământ (§4.8).

**Subjects** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | **AK (Id, InstitutionId)** – ținta FK compuse din `SubjectActivityTypes` și `SubjectRoomRequirements` |
| InstitutionId | int FK → Institutions NOT NULL | Restrict |
| Code | nvarchar(20) NOT NULL | **UNIQUE (InstitutionId, Code)**; majuscule |
| Name | nvarchar(100) NOT NULL | **UNIQUE (InstitutionId, Name)** |
| Abbreviation | nvarchar(10) NOT NULL | Afișare în grilă |
| Description | nvarchar(500) NULL | |
| DifficultyLevel | tinyint NOT NULL | **CHECK 1–3** (1 Redus, 2 Mediu, 3 Ridicat); folosit de preferința „fără concentrarea disciplinelor solicitante” |
| Color | char(7) NOT NULL | **CHECK** `#RRGGBB`; la adăugare se propune o culoare pastel nefolosită |
| DisplayOrder | int NOT NULL | **CHECK 0–9999** |
| IsActive | bit NOT NULL | |
| CreatedAt/By, UpdatedAt/By, RowVersion | | Audit + concurență optimistă |

Ștergerea fizică este permisă doar fără dependențe (se șterg și activitățile și compatibilitățile disciplinei; etapele
următoare – încadrări, planuri – vor bloca ștergerea prin chei restrictive); altfel disciplina se dezactivează.

**ActivityTypes** (`ISharedNomenclature`, ca `RoomTypes`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NULL | NULL = tip de sistem; **CHECK (IsSystem = 1 AND InstitutionId IS NULL) OR (IsSystem = 0 AND InstitutionId IS NOT NULL)** |
| Code | nvarchar(20) NOT NULL | **UNIQUE filtrat (Code) WHERE InstitutionId IS NULL** și **UNIQUE filtrat (InstitutionId, Code) WHERE InstitutionId IS NOT NULL**; codurile proprii nu pot relua un cod de sistem (verificat în serviciu) |
| Name, Abbreviation, Description | nvarchar | |
| IsSystem, IsActive | bit NOT NULL | |
| DisplayOrder | int NOT NULL | |
| audit, RowVersion | | |

Tipuri de sistem (seed idempotent prin migrație, Id fix): THEORY Teorie, LAB Laborator, PRACTICE Practică, SEMINAR Seminar,
WORKSHOP Atelier, PROJECT Proiect. Sunt doar de citire pentru instituții și se administrează de administratorul platformei
(Administrare › Tipuri de activități de sistem). Filtrul global generic pentru `ISharedNomenclature` arată tipurile de sistem
și pe cele ale instituției active; scrierea unui tip de sistem este permisă doar într-un context de platformă.
Un tip nu poate fi dezactivat dacă ar lăsa o disciplină activă fără niciun tip de activitate activ; Teorie (tipul implicit)
nu poate fi dezactivat; un tip propriu se șterge doar dacă nu este folosit.

**SubjectActivityTypes** (M:N; `IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| SubjectId, ActivityTypeId | int, PK compus | |
| InstitutionId | int NOT NULL | **FK compus (SubjectId, InstitutionId) → Subjects** (Cascade); ActivityTypeId → ActivityTypes (Restrict) |
| CreatedAt/By | | |

Activitățile se aleg cu bife în formularul disciplinei (implicit Teorie). **O disciplină activă are cel puțin un tip de
activitate activ** (verificat la salvare, la activare și la dezactivarea unui tip).

**SubjectRoomRequirements** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int NOT NULL | **FK compus (SubjectId, InstitutionId) → Subjects** (Cascade) |
| SubjectId | int NOT NULL | |
| ActivityTypeId | int NULL | NULL = **regula generală** a disciplinei; altfel **FK compus (SubjectId, ActivityTypeId) → SubjectActivityTypes**: regula unei activități există doar pentru o activitate asociată disciplinei |
| RoomTypeId | int FK → RoomTypes NOT NULL | Restrict |
| Level | tinyint NOT NULL | **CHECK 1–3**: 1 Obligatorie, 2 Preferată, 3 Permisă |
| RequiresEquippedSeat | bit NOT NULL | Capacitatea se măsoară în locuri echipate |
| audit | | |

Unicitate: **UNIQUE filtrat (SubjectId, RoomTypeId) WHERE ActivityTypeId IS NULL** și **UNIQUE filtrat
(SubjectId, ActivityTypeId, RoomTypeId) WHERE ActivityTypeId IS NOT NULL**. La eliminarea unei activități din disciplină,
regulile ei sunt șterse de serviciu.

**Regulile de compatibilitate** (interpretate într-un singur loc, `RoomCompatibility` / `IRoomCompatibilityService`,
reutilizat de verificarea sălilor și, ulterior, de validator și generator; nu sunt duplicate în JavaScript sau controllere):

1. **Moștenire:** regulile unei activități le **înlocuiesc complet** pe cele generale ale disciplinei; o activitate fără reguli
   proprii moștenește regula generală; fără nicio regulă se folosește sala implicită a clasei (după etapa 3) sau o sală
   de clasă obișnuită (`GENERAL`), cu respectarea capacității.
2. **Prioritate:** dacă setul are tipuri **Obligatorii**, doar acestea sunt eligibile (ca alternative); altfel sunt eligibile
   tipurile **Preferate** și **Permise**, întâi cele preferate.
3. **Fără ambiguitate:** un set nu poate amesteca tipuri obligatorii cu tipuri preferate sau permise și nu poate conține
   de două ori același tip de sală (refuzat la salvare, cu mesaj pe rând).
4. **Locuri echipate:** o regulă cu `RequiresEquippedSeat` măsoară sala după `Rooms.EquippedSeats`; dacă valoarea lipsește,
   sala nu este eligibilă. Fără această cerință se folosește capacitatea fizică. Nu se face împărțirea automată în grupe.

Verificarea „Verifică sălile disponibile” (disciplină, tip de activitate, număr de elevi) este **statică** (fără ocuparea din
orar) și grupează sălile instituției în *Săli eligibile preferate*, *Alte săli eligibile* și *Săli neeligibile*, cu motivele:
tip incompatibil, capacitate insuficientă, locuri echipate insuficiente, sală inactivă.

Matricea de compatibilitate: rânduri = discipline (regula generală + câte un rând pe activitate asociată, cu moștenirea
afișată distinct și revenire la moștenire), coloane = tipurile de sală active; nivelurile sunt marcate prin culoare pastel
**și** simbol. Salvarea trimite doar rândurile modificate, într-o singură tranzacție (totul sau nimic, erorile pe rând);
regulile pe tipuri de sală inactive (necompletate ca coloane) se păstrează.

„Preia discipline predefinite” propune 27 de discipline uzuale (cod, abreviere, culoare, grad de solicitare, activități
și compatibilități obișnuite – de ex. Informatică: Teorie + Laborator, laboratorul obligatoriu în laboratorul de informatică
cu loc echipat). Previzualizare cu selecție individuală; disciplinele existente (același cod sau aceeași denumire) sunt
marcate și omise, fără suprascriere; salvarea este tranzacțională; nu se face nicio legătură cu clase sau profiluri.

**Drepturi:** InstitutionAdmin și TimetableManager – complet; Secretariat – discipline și tipuri de activitate proprii (fără
editarea matricei de compatibilitate; duplicarea și preluarea predefinitelor copiază însă și compatibilitățile);
Director, Teacher, Viewer – vizualizare (inclusiv verificarea sălilor); administratorul platformei – tipurile de sistem.

#### Profesori *(implementat în etapa 2.5)*

Orar › Configurare › Profesori, cu taburile **Profesori**, **Discipline predate** și **Norme didactice**; normele folosesc
selectorul de an școlar. Profesorul are o **identitate comună** (`Teachers`, poate preda în mai multe instituții) și o
**înregistrare per instituție** (`TeacherInstitutions`). Toate entitățile viitoare ale orarului (încadrare, disponibilități,
poziții din orar, suplinire) referă **`TeacherInstitutionId`**, nu identitatea comună.

**Teachers** (identitate comună, fără `InstitutionId`; vizibilă într-o instituție doar dacă are acolo un `TeacherInstitution`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| FirstName, LastName | nvarchar(100) NOT NULL | Index (LastName, FirstName) |
| Title | nvarchar(30) NULL | „prof.”, „prof. dr.” |
| Email | nvarchar(200) NULL | |
| Phone | nvarchar(30) NULL | |
| UserId | int FK → Users NULL, `ON DELETE SET NULL` | **UNIQUE filtrat (UserId) WHERE UserId IS NOT NULL**: cel mult o identitate per cont |
| CreatedAt/ByUserId, UpdatedAt/ByUserId, RowVersion | | Audit, concurență optimistă |

**TeacherInstitutions** (`IInstitutionScoped`)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | Cheie alternativă **(Id, InstitutionId)**, ținta FK-urilor compuse |
| TeacherId | int FK → Teachers NOT NULL | **UNIQUE (TeacherId, InstitutionId)** |
| InstitutionId | int FK NOT NULL | |
| ShortCode | nvarchar(10) NOT NULL | Cod pentru grilă (propus din inițiale, de ex. „PA”, cu sufix numeric dacă e ocupat); **UNIQUE (InstitutionId, ShortCode)** |
| DisplayName | nvarchar(50) NOT NULL | Denumire compactă („Popescu A.”) |
| Color | char(7) NOT NULL | **CHECK** format `#RRGGBB` |
| IsActive | bit NOT NULL DEFAULT 1 | Inactivii rămân în istoric, dar nu sunt propuși pentru încadrări noi |
| Notes | nvarchar(1000) NULL | |
| audit, RowVersion | | |

**TeacherSubjects** (`IInstitutionScoped`): PK **(TeacherInstitutionId, SubjectId)**, InstitutionId, IsPrimary, IsActive, audit.
FK compus (TeacherInstitutionId, InstitutionId) → TeacherInstitutions (cascadă) și (SubjectId, InstitutionId) → Subjects
(fără cascadă): profesorul și disciplina aparțin aceleiași instituții. **CHECK (IsPrimary = 0 OR IsActive = 1)** și
**UNIQUE filtrat (TeacherInstitutionId) WHERE IsPrimary = 1 AND IsActive = 1**: cel mult o disciplină principală activă.
Dezasocierea unei discipline șterge rândul (nu există încă încadrări care să-l refere).

**TeacherYearSettings** (`IInstitutionScoped`, norma didactică pe an)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | **UNIQUE (TeacherInstitutionId, SchoolYearId)** |
| TeacherInstitutionId, SchoolYearId | int NOT NULL | FK compuse cu `InstitutionId` → TeacherInstitutions (cascadă) și SchoolYears (fără cascadă) |
| EmploymentType | tinyint NULL | 1 Titular, 2 Suplinitor, 3 Plata cu ora, 4 Cumul, 5 Asociat; **CHECK 1–5** |
| TeachingNormHours | decimal(4,1) NULL | **CHECK 0–80, pas 0,5** |
| MaxWeeklyHours | decimal(4,1) NULL | **CHECK > 0, ≤ 80, pas 0,5**; **CHECK ≥ TeachingNormHours** |
| MinDailyHours, MaxDailyHours | tinyint NULL | ≤ 16; **CHECK Min ≤ Max** |
| MaxGapsPerDay / MaxGapsPerWeek | tinyint NULL | ≤ 10 / ≤ 50; **CHECK PerDay ≤ PerWeek** |
| DesiredFreeDays | tinyint NULL | **Numărul** de zile libere dorite pe săptămână (0–6, preferință), nu o mască de zile |
| IsActive | bit | |
| Notes | nvarchar(1000) NULL | |
| audit, RowVersion | | |

NULL înseamnă „Nespecificat”. Validările de serviciu repetă constrângerile, cu mesaje pe câmp, și adaugă: zilele libere
dorite < numărul zilelor lucrătoare ale anului școlar (din masca zilelor lucrătoare). Un rând golit
complet din grilă șterge setarea. În anii **închiși** setările nu se pot modifica (nici prin preluare), iar anul școlar nu
poate fi șters cât timp are setări.

**Funcționalități:** sumar (total, activi, fără normă, fără discipline, cu cont, total ore normă), filtre (căutare,
disciplină, tip de încadrare, stare, fără normă, fără discipline, cont), dialog cu taburile General / Discipline / Normă
(propune codul, denumirea și culoarea; completează datele din contul selectat), matricea profesori × discipline (clic:
neasociat → asociat → principală; totaluri pe coloană), grila normelor cu aplicare în bloc cu previzualizare și salvare
„totul sau nimic” cu erori pe celulă, **„Preia din anul anterior”** cu previzualizare (Nou / Diferit / Identic / Fără sursă)
în care valorile existente nu se suprascriu decât cu bifare explicită și confirmare.

**Decizii:** o identitate comună mai multor instituții se editează (nume, contact, cont) doar de administratorul
platformei; o instituție nouă care adaugă un profesor deja legat de un cont reutilizează identitatea lui. Eliminarea
profesorului din instituție este refuzată dacă are setări într-un an închis; identitatea rămasă fără instituții și fără cont
se șterge. Valorile fracționare (pas 0,5) se citesc invariant de cultură.

**Drepturi:** InstitutionAdmin – complet, inclusiv **legarea și dezlegarea conturilor** (exclusiv); TimetableManager și
Secretariat – gestionare (date, discipline, norme, preluare); Director – vizualizare completă; Teacher – lista fără date de
contact, note sau date contractuale, cu excepția propriei înregistrări, și propria normă (doar citire); Viewer – lista
limitată (fără contact, note, normă, tip de încadrare și filtrele contractuale). Toate verificările se fac pe server, cu
izolare pe instituție.

### 4.7 Disponibilitate și preferințe de timp

**AvailabilityRules** (tabel unic pentru profesor, sală și clasă)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| SchoolYearId | int FK NOT NULL | |
| TeacherInstitutionId | int FK → TeacherInstitutions NULL | Exact unul dintre cele trei FK este completat: **CHECK ((TeacherInstitutionId IS NOT NULL) + (RoomId IS NOT NULL) + (StudentClassId IS NOT NULL) = 1)**, implementat cu `CASE` |
| RoomId | int FK NULL | |
| StudentClassId | int FK NULL | |
| DayOfWeek | tinyint NOT NULL | |
| StartTime, EndTime | time(0) NOT NULL | Timp real, nu număr de oră, pentru a funcționa peste schimburi |
| Kind | tinyint NOT NULL | 1 = Indisponibil (hard), 2 = Preferat, 3 = De evitat |
| Weight | tinyint NULL | Doar pentru Preferat/De evitat (0–100) |
| WeekType | tinyint NOT NULL DEFAULT 0 | 0 = ambele, 1 = A, 2 = B |
| Reason | nvarchar(200) | |

### 4.8 Planuri de învățământ *(nivelurile 1–2, catalogul de template-uri: implementate în etapa 4.1.1; editorul matriceal: etapa 4.1.2; planurile-cadru predefinite: etapa 4.1.3; catalogul național pe familii: etapa 4.1.3.A–F)*

Configurarea are patru niveluri:
1. **template global** (platformă), întreținut de administratorul platformei;
2. **template instituțional**, al unei instituții: creat manual, duplicat sau preluat dintr-un template global;
3. **plan anual** al instituției, legat de anul școlar *(etapă ulterioară)*;
4. **particularizări pe clasă** *(etapă ulterioară)*.

Template-urile **nu depind de anul școlar**: aplicabilitatea lor se exprimă prin generații și prin valabilitatea calendaristică.

**Identificatori standard.** Template-urile globale nu au chei străine către nomenclatoarele unei instituții. Ele folosesc coduri din **StandardNomenclatureItems**, o tabelă globală cu `Kind` (1 ciclu, 2 filieră, 3 profil, 4 specializare, 5 regim de studiu, 6 disciplină, 7 formă de învățământ, 8 limbă de predare), `Code`, `Name`, `ShortName`, `Description`, `ParentId` (profil → filieră, specializare → profil), `GradeFrom`/`GradeTo` (cicluri), `DisplayOrder`, `IsActive`, audit și `RowVersion`.
- **UNIQUE (Kind, Code)**.
- Un cod nu se mai modifică după creare; elementele se dezactivează, nu se șterg.
- Nivelurile se identifică prin ciclu + `GradeNumber`, iar tipurile de activitate și de sală prin codurile tipurilor de sistem, deci fără tabele noi.
- Seed-ul conține doar nomenclatorul, aliniat la configurarea rapidă (etapa 2.3) și la catalogul de discipline (etapa 2.4): 3 cicluri, 3 filiere, 10 profiluri, 4 specializări, 3 regimuri, 27 de discipline, 3 forme de învățământ și 14 limbi.

**Asocierile cu nomenclatorul instituției.** Asocierea ține de fiecare instituție și se face prin coloana nouă `StandardItemId int NULL` (FK → StandardNomenclatureItems, Restrict) pe `EducationCycles`, `EducationTracks`, `Profiles`, `Specializations`, `StudyRegimes` și `Subjects`.
- **UNIQUE (InstitutionId, StandardItemId)**, filtrat pe NOT NULL: asocierea este unu-la-unu în cadrul unei instituții.
- Coloana nu modifică datele existente (codurile și denumirile instituției rămân neschimbate).
- Nu se presupune că `SubjectId` coincide între instituții. De exemplu, „INFO” (Id 15) și „INF” (Id 71) din două instituții pot fi asociate amândouă cu disciplina standard INFO.
- Asocierile se gestionează din dialogul „Asocieri cu nomenclatorul standard” și se rețin la preluare.

**Nomenclatoare de catalog (globale):**
- **CurriculumComponents**: TC, CD, CDS, CDL, CS, CDEOȘ.
- **CurriculumAreas**: ariile curriculare.

Ambele au `Code` și `Name` unice, plus `Description`, `DisplayOrder`, `IsActive`. Componentele vechi și cele noi coexistă, ca planurile vechi și cele noi să poată fi descrise în paralel.

**CurriculumTemplates** (`ISharedNomenclature`: `InstitutionId` NULL = global)

| Coloană | Tip | Note |
|---|---|---|
| InstitutionId | int NULL | NULL = template global |
| Code | nvarchar(30) | Identitatea familiei; **UNIQUE (InstitutionId, Code, VersionNumber)**, cu NULL inclus (`HasFilter(null)`) |
| Name / Description | nvarchar(200) / nvarchar(1000) NULL | |
| VersionNumber | int | 1–999 |
| PreviousVersionId | int NULL | FK → aceeași tabelă, Restrict; **UNIQUE filtrat**: o versiune are cel mult o succesoare |
| SourceTemplateId | int NULL | FK, Restrict: proveniența unei copii (preluare sau duplicare) |
| Status | tinyint | 1 Draft, 2 Published, 3 Archived |
| EducationCycleCode … TeachingLanguageCode | nvarchar(20) | Coduri standard; filiera, profilul, specializarea, regimul și limba lipsă = „oricare”; `EducationFormCode` implicit ZI |
| EducationCycleId … StudyRegimeId | int NULL | Doar la template-urile instituționale: FK compuse cu `InstitutionId` → nomenclatorul instituției. Codurile standard se deduc din asocieri |
| EntryGradeNumber | tinyint | Clasa de intrare (prima a ciclului, dacă nu se precizează) |
| ApplicableFrom/ToCohortYear | smallint NULL | Generațiile (anul intrării în clasa de intrare) |
| EffectiveFrom/ToSchoolYear | smallint NULL | Valabilitatea calendaristică (anul de început al anului școlar) |
| IsOfficial | bit | **CHECK: doar global**; marcat doar de administratorul platformei, cu documentul sursă completat |
| IsModifiedFromSource | bit | Copia a fost modificată după preluare; o copie nu este niciodată oficială |
| SourceDocumentName/Number/Date, SourceAnnex, SourceUrl | | Documentul sursă (de ex. ordinul și anexa); URL http(s) |
| Notes, PublishedAt/By, ArchivedAt, audit, RowVersion | | |

CHECK-uri suplimentare:
- statusul, versiunea și clasa de intrare;
- intervalele de generații și de valabilitate (cu ani între 1990 și 2100);
- un rând global nu are FK-uri locale, are ciclu și nu este „modificat”;
- un rând instituțional are ciclul local.

**CurriculumTemplateGrades**:
- coloane `TemplateId`, `InstitutionId`, `GradeNumber`, `DisplayOrder`, `Notes`;
- **UNIQUE (TemplateId, GradeNumber)**, ștergere în cascadă.

**CurriculumTemplateItems** (rândurile):
- coloane: arie, componentă, disciplină, `ActivityTypeId` NULL (doar dacă documentul o precizează), `Requirement` (1 obligatoriu, 2 opțional), `DisplayOrder`, `Notes`;
- disciplina este `StandardSubjectId` la template-urile globale sau `SubjectId` (FK compus cu instituția) la cele instituționale; un rând poate avea doar `Label`, de ex. „Limba modernă 1” sau un pachet CDEOȘ;
- CHECK: disciplină standard, disciplină locală sau etichetă; un rând global nu are `SubjectId`.

**CurriculumTemplateItemHours** (orele unui rând pe o clasă):
- coloane `WeeklyHours`, `MinWeeklyHours`, `MaxWeeklyHours` decimal(5,2) (0–60, fracții permise, de ex. 0,5), `AnnualHours` smallint NULL;
- CHECK-uri: valori, minim ≤ maxim, cel puțin o valoare;
- FK compuse (ItemId, TemplateId) și (GradeId, TemplateId): rândul și clasa sunt din același template;
- **UNIQUE (ItemId, GradeId)**.

Datele oficiale sunt separate de organizare: orele **nu se împart niciodată automat** pe teorie și laborator. Orele de laborator, grupele, săptămânile A/B, blocurile și particularizările instituționale se adaugă ulterior, peste aceste date, fără a le modifica.

**Aplicabilitatea pe generații** (`ICurriculumTemplateEligibilityService`):
- verifică anul școlar, generația, clasa, filiera, profilul, specializarea, regimul, forma de învățământ și limba;
- generația estimată este `CohortYear = SchoolYearStartYear − (GradeNumber − EntryGradeNumber)`; o generație dată explicit (de ex. o clasă care repetă anul) are prioritate;
- generația (intervalul de cohorte) este distinctă de valabilitatea calendaristică;
- nu este codificat niciun ordin și niciun an anume.

Exemplu progresiv (date fictive): un plan nou pentru generațiile de la 2026 se aplică în 2026-2027 doar clasei a IX-a, în 2027-2028 claselor IX–X și în 2029-2030 tuturor claselor IX–XII. Restul claselor rămân pe planul vechi (generații ≤ 2025).

**Versiuni:**
- Conținutul publicat este imuabil. Pe o versiune publicată se pot schimba doar trei lucruri: arhivarea, marcajul oficial (la cele globale) și restrângerea sfârșitului aplicabilității.
- Modificările se fac într-o versiune nouă (Draft), cu legătura `PreviousVersionId`. O familie are cel mult o versiune în lucru, iar o versiune nouă se creează doar din cea mai recentă.
- Mai multe versiuni publicate pot coexista.
- Arhivarea nu afectează copiile.
- O versiune goală (fără clase sau rânduri) sau incompletă (rând fără ore, clasă fără ore) nu se poate publica.

**Preluarea în instituție** (expertul în 4 pași: versiune, clase, asocieri, previzualizare):

Stările asocierii unui element standard:

| Stare | Când apare |
|---|---|
| găsit după codul standard | elementul are codul standard și nu este asociat cu alt element standard |
| asociat anterior | elementul a fost confirmat la o preluare sau în dialogul de asocieri |
| necesită asociere manuală | denumire identică (după normalizarea diacriticelor, a majusculelor și a spațiilor); doar sugerată, nu preselectată |
| lipsește din instituție | niciun element corespunzător |
| ambiguu | mai multe potriviri, sau codul este asociat deja cu alt element |

- Denumirile doar asemănătoare nu se folosesc niciodată.
- Elementele lipsă pot fi create explicit, doar de cine are dreptul. Profilurile și specializările se pot crea numai după ce părintele lor este rezolvat.
- Finalizarea este blocată cât timp rămân asocieri nerezolvate.
- Rezultatul, salvat într-o singură tranzacție, este o copie instituțională independentă:
  - are starea Draft și `SourceTemplateId` = versiunea globală;
  - conține doar rândurile cu ore în clasele alese;
  - nu este oficială;
  - asocierile confirmate se rețin.
- O versiune globală se preia cel mult o dată de o instituție (verificat în serviciu).

**Popularea catalogului** (`ICurriculumCatalogImporter`):
- Importul este idempotent, dintr-un fișier JSON (`--import-curriculum <fișier>`, formatul în `Data/Seed/Curriculum/README.md`), după cheia (Code, VersionNumber):
  - o versiune inexistentă se creează (și se publică, dacă se cere);
  - o versiune Draft se înlocuiește;
  - o versiune publicată sau arhivată nu se modifică niciodată: rezultatul este „neschimbat” sau „conflict”.
- Setul `test` conține exclusiv date fictive: coduri `TEST-`, niciodată oficiale, refuzate în mediul Production.
- **Catalogul oficial** se populează în etapa 4.1.3 cu planurile-cadru din anexele 2–5 ale OMEC 4350/2025 (vezi mai jos, „Planurile-cadru predefinite”). Nu se introduc valori aproximative.

**Drepturi:**

| Rol | Drepturi |
|---|---|
| Administrator platformă | Catalogul global (Administrare › Planuri-cadru globale): template-uri, versiuni, publicare, marcaj oficial, nomenclatorul standard, componente și arii |
| InstitutionAdmin, TimetableManager | Template-urile instituției, preluarea, asocierile |
| Director | Vizualizare și publicare instituțională |
| Secretariat, Teacher, Viewer | Vizualizare |

Instituțiile văd doar template-urile globale publicate și pe ale lor. Scrierea unui rând global în afara contextului de platformă este refuzată chiar de `DbContext`.

**Editorul matriceal al conținutului** *(etapa 4.1.2)*. Butonul „Editează conținut” (versiuni Draft, pentru cine are dreptul de editare) sau „Vizualizează conținut” (versiuni publicate sau arhivate, ori fără drept de editare) deschide, din catalogul global și din template-urile instituției, aceeași componentă (`wwwroot/js/curriculum-editor.js` + `curriculum-editor-core.js`), editabilă sau doar pentru citire.
- Dialog suprapus (~95% din ecran, maximizare/restaurare), cu antet fix, bară de instrumente (disciplină, arie, clase, componente, mod compact/detaliat, extindere/restrângere, căutare, undo/redo, verificare), matrice și subsol fix (sumar, numărul de erori și avertizări, modificări nesalvate, renunțare, salvare, publicare).
- Matricea are antet pe două niveluri (clasă › componente); în modul compact, totalul unei clase se editează direct dacă provine dintr-o singură componentă, altfel se deschide distribuția pe componente. Rândurile sunt grupate pe arii, reordonabile prin tragere (ordinea se reține doar în template).
- Editare ca în Excel: tastare directă, F2/dublu clic, Tab/Enter/săgeți/Esc/Delete, Ctrl+Z/Y; virgulă sau punct zecimal, pași de 0,5, fără valori negative; se disting celula goală, 0, valoarea fixă, intervalul, orele anuale și „nu se aplică”. Selecție dreptunghiulară, copiere/lipire (inclusiv din Excel, TSV), o valoare pentru toată selecția, umplere la dreapta/în jos. Proprietățile celulei (tip, caracter, observații, note metodologice) într-un popover; orele anuale nu se transformă niciodată în ore săptămânale.
- Totaluri recalculate imediat (săptămânal, cu minim/maxim pentru intervale, anual, număr de discipline), rânduri fixe de referință și diferențe colorate (verde = conform, portocaliu = incomplet, roșu = depășit).
- Distribuirea orelor pe tipuri de activitate, doar la template-urile instituțiilor, în subrânduri; nu se adună de două ori la totaluri și poate rămâne parțială (rândul „nedistribuit”).
- Panoul de verificare (erori, avertizări, informații) duce la celula în cauză. O versiune Draft incompletă se poate salva; publicarea este blocată de erori.
- Salvare AJAX doar a modificărilor (`EditorSave`), cu `RowVersion` al template-ului: o modificare concurentă dă 409 și dialogul de conflict (reîncărcare). Avertizare la închiderea cu modificări nesalvate; „Creează versiune nouă” deschide editorul pe noua versiune.

Completări de model (migrația `AddCurriculumTemplateEditor`):
- `CurriculumTemplateItems`: `RowNumber` (rândul matricei; liniile aceleiași discipline pe componente diferite au același număr, **UNIQUE filtrat (TemplateId, RowNumber, ComponentId)**) și `PositionCode` (poziții generice LM1, LM2, OPT, OPTI, POS);
- `CurriculumTemplateItemHours`: `ValueKind` (1 fix, 2 interval, 3 anual), `IsNotApplicable`, `Requirement` pe celulă (NULL = ca rândul), `Notes`, `MethodNotes`; CHECK-urile acceptă celulele „nu se aplică” fără ore;
- tabele noi: `CurriculumTemplateAreas` și `CurriculumTemplateComponents` (ariile și componentele planului, cu ordinea lor), `CurriculumTemplateReferenceTotals` (totaluri de referință pe clasă, componentă sau arie; doar comparate, nu adunate), `CurriculumTemplateActivityHours` (distribuirea pe tipuri de activitate).
- Serviciile: `ICurriculumEditorService` (încărcare, salvarea diferențelor, `keyMap` pentru rândurile noi), `ICurriculumValidationService`, `CurriculumMatrix` (calculul totalurilor). Copiile, preluările și versiunile noi preiau tot conținutul.
- Migrația completează pe datele existente `ValueKind` și `RowNumber`. Instrucțiunile de date rulează prin `EXEC(N'…')`, deoarece în scriptul SQL idempotent sunt în același lot cu `ALTER TABLE` care adaugă coloanele.

**Planurile-cadru predefinite** *(etapa 4.1.3)*. Planurile-cadru din OMEC 4350/2025, anexele 2–5 (liceu, filiera teoretică, frecvență zi: matematică-informatică, științe ale naturii, științe sociale, filologie), sunt transcrise în fișiere JSON autonome, cu coduri stabile (`Data/Seed/Curriculum/OMEC-4350-2025/`, formatul și deciziile de reprezentare în `Data/Seed/Curriculum/README.md`). Sunt template-uri globale, clasa de intrare a IX-a, aplicabile generațiilor din 2026 (art. 39–40: 2026–2027 IX, 2027–2028 IX–X, 2028–2029 IX–XI, 2029–2030 IX–XII).
- `ICurriculumTemplateSeedService`: analiza (fără scrieri) și aplicarea idempotentă, pe baza unei amprente SHA-256 a conținutului. Planul lipsă se creează ca ciornă; o versiune publicată nu se modifică (conținutul schimbat devine o ciornă nouă, legată de versiunea anterioară); o ciornă needitată se actualizează; copiile instituțiilor nu se ating; disciplinele standard lipsă se adaugă în nomenclator. Nimic nu se descarcă și nimic nu se importă la pornire.
- Interfața: Administrare › Planuri-cadru globale › „Sincronizează planurile predefinite” (administratorul global): previzualizare (Plan, Anexă, Versiune, Stare, Acțiune), selecție, aplicare cu progres și rezumat. Pe pagina template-ului importat, un panou de verificare: documentul oficial, verificarea în editor, confirmarea conținutului și „Marchează oficial și publică”. Publicarea și marcarea oficială sunt refuzate până la confirmare; orice editare retrage confirmarea.
- Completări de model (migrația `AddCurriculumCatalogSync`): poziția `BUG` (buget de ore: CS flexibil, plaja CDEOȘ; nu este disciplină), totaluri de referință pe arie **și** componentă (subtotalurile ariilor din anexe; s-a eliminat CHECK-ul care limita domeniul referinței), coloanele `SourceContentHash`, `ContentVerifiedAt`, `ContentVerifiedByUserId` pe `CurriculumTemplates`. Categoriile de opționale CDEOȘ sunt păstrate ca text în observațiile celulelor.

**Catalogul național pe familii de planuri** *(etapa 4.1.3.A–F; inventarul, sursele și acoperirea: `docs/ORAR-CURRICULUM-CATALOG.md`)*.
- Familii: câte un subfolder în `Data/Seed/Curriculum`, cu manifest `family.json` (baza legală, aplicabilitatea, acoperirea și documentele lipsă). Sincronizarea se face pe o familie sau pe toate (previzualizare grupată, selecție pe familie, progres); template-urile importate al căror fișier a dispărut sunt doar listate, niciodată șterse.
- Surse: anexele 2–5 ale OMEC 4350/2025 au fost înlocuite prin OMEC 4152/2026 înainte de aplicare; textul aprobat nu a fost accesibil, deci fișierele sunt marcate neverificate (`SourceIssues`): se importă ca ciorne, dar nu pot fi confirmate și publicate. Familiile B–F (planurile anterioare de liceu, gimnaziu, regimuri intensive/bilingve, primar, tehnologic/vocațional) au doar manifestul, cu acoperirea „sursă indisponibilă”; nu s-au introdus date fără text oficial.
- Format: plan derivat (`extends` + `changes`) materializat la sincronizare într-o matrice completă și independentă (regimurile intensiv și bilingv refolosesc planul standard; limba nu se fixează); ore anuale (`{"annual": n}`), niciodată convertite în ore săptămânale; grupul de predare al rândului (`TeacherGroupCode`, de ex. `INV` la primar); clasa pregătitoare = clasa 0.
- Situația unui template într-un an școlar (calculată, nu salvată): curent (urmat de generația care intră), tranzitoriu (doar generațiile din clasele mari), viitor, istoric, în verificare (ciornă globală), personalizat (al instituției). Lista are filtre pe situație și pe ordinul ministrului. În 2026–2027 un plan nou (generații din 2026) și unul anterior (generații până în 2025) coexistă: IX pe cel nou, X–XII pe cel vechi; din 2029–2030 doar cel nou.
- Validare: un al doilea template publicat eligibil pentru aceeași combinație, generații și clase este semnalat ca avertisment (poate fi legitim: plan pilot, secție specială).
- Migrația `AddCurriculumSourceIssues`: coloanele opționale `CurriculumTemplates.SourceIssues` și `CurriculumTemplateItems.TeacherGroupCode`.

**Niveluri ulterioare (3–4), propunerea inițială revizuită.** Planul anual (`CurriculumPlans`, legat de `SchoolYearId`) va porni dintr-un template instituțional publicat și va adăuga organizarea:
- orele de teorie și laborator;
- împărțirea pe grupe;
- săptămânile A/B;
- blocurile.

Particularizările pe clasă (`ClassCurriculumOverrides`: adăugare, modificare sau eliminare cu motiv) se aplică peste planul anual. Planul efectiv al clasei este planul anual plus particularizările, iar încadrarea se validează față de planul efectiv.

### 4.9 Încadrarea profesorilor (entitatea centrală)

**TeachingAssignments**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NOT NULL | Denormalizat |
| SchoolYearId | int FK NOT NULL | |
| StudentClassId | int FK NOT NULL | |
| StudentGroupId | int NULL | **FK compus (StudentGroupId, StudentClassId) → StudentGroups(Id, StudentClassId)**: grupa aparține obligatoriu clasei |
| SubjectId | int NOT NULL | |
| ActivityTypeId | int FK NOT NULL | |
| TeacherInstitutionId | int NOT NULL | **FK compus (TeacherInstitutionId, SubjectId) → TeacherSubjects**: profesorul poate preda disciplina în instituție, impus de baza de date (etapa 2.5). Se validează în serviciu și că asocierea și profesorul sunt active |
| WeeklyHours | decimal(3,1) NOT NULL | **CHECK (WeeklyHours > 0)** |
| WeekPattern | tinyint NOT NULL DEFAULT 0 | 0 = săptămânal, 1 = doar A, 2 = doar B |
| BlockSize | tinyint NOT NULL DEFAULT 1 | Ore consecutive obligatorii (de ex. laborator 2 ore) |
| MaxPerDay | tinyint NOT NULL DEFAULT 1 | Câte ore din această încadrare pe zi |
| RequiredRoomTypeId | int FK NULL | Suprascrie `SubjectRoomRequirements` |
| PreferredRoomId | int FK NULL | |
| CurriculumPlanItemId | int FK NULL | Trasabilitate față de plan |
| Notes | nvarchar(300) | |
| RowVersion | rowversion | |

Unicitate: **UNIQUE (StudentClassId, StudentGroupId, SubjectId, ActivityTypeId, TeacherInstitutionId)**. Pentru `StudentGroupId` NULL se adaugă un index filtrat.

**Extensii opționale** (vezi Q6, pentru clase reunite și predare în echipă):

- `TeachingAssignmentCoTeachers` (TeachingAssignmentId, TeacherInstitutionId) PK
- `TeachingAssignmentAudiences` (TeachingAssignmentId, StudentClassId, StudentGroupId NULL): clase sau grupe suplimentare care participă la aceeași oră (de ex. religie sau limbi străine pe grupe formate din elevi din IX A și IX B)

Validări de serviciu (nu pot fi exprimate prin constrângeri SQL simple):

- Σ ore încadrare per (clasă, disciplină, tip) = plan efectiv. Pe grupe: fiecare grupă din set primește numărul de ore.
- Σ ore per profesor ≤ `TeacherYearSettings.MaxWeeklyHours` (dacă este specificat). Avertisment față de `TeachingNormHours` (sub sau peste normă).
- Capacitatea sălilor de tipul cerut ≥ numărul de elevi din clasă/grupă (sau numărul de locuri echipate).

### 4.10 Restricții și preferințe configurabile

**ConstraintDefinitions** (catalog de sistem, populat prin seed)

| Coloană | Tip | Note |
|---|---|---|
| Code | varchar(50) PK | de ex. `TEACHER_GAPS`, `CLASS_GAPS`, `SUBJECT_SPREAD`, `HARD_SUBJECTS_SAME_DAY`, `TEACHER_PREFERENCES`, `ROOM_CHANGES`, `BUILDING_CHANGES`, `LAB_CONSECUTIVE`, `DAILY_LOAD_BALANCE`, `STABILITY_VS_PREVIOUS` |
| Category | tinyint | Hard / Soft |
| IsHardConfigurable | bit | Dacă poate fi comutată între hard și soft |
| DefaultWeight | smallint | |
| ParametersSchema | nvarchar(max) | Schemă JSON a parametrilor (pentru UI) |

**ScheduleRules** (configurarea pe an școlar)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| SchoolYearId | int FK NOT NULL | |
| ConstraintCode | varchar(50) FK NOT NULL | |
| IsEnabled | bit | |
| IsHard | bit | Doar dacă definiția permite |
| Weight | smallint NOT NULL | **CHECK (Weight BETWEEN 0 AND 100)** |
| SubjectId / TeacherInstitutionId / StudentClassId / GradeLevelId | int FK NULL | Domeniu opțional (de ex. „Matematică nu după ora a 5-a, la clasele IX”) |
| ParametersJson | nvarchar(max) NULL | **CHECK (ISJSON(ParametersJson) = 1)** |

Restricțiile hard din brief (profesor, sală, clasă, schimb, disponibilitate, poziții blocate, număr de ore) sunt **intrinseci modelului** și nu se pot dezactiva. `ScheduleRules` controlează doar preferințele și restricțiile suplimentare.

### 4.11 Orarul, versiuni, generare

**Timetables** (versiuni)

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NOT NULL | |
| SchoolYearId | int FK NOT NULL | |
| VersionNo | int NOT NULL | **UNIQUE (SchoolYearId, VersionNo)** |
| Name | nvarchar(100) | „Sem. I – v3” |
| Status | tinyint NOT NULL | 0 = Draft, 1 = Publicat, 2 = Arhivat |
| ValidFrom, ValidTo | date NULL | Obligatorii la publicare. **CHECK (ValidTo IS NULL OR ValidTo >= ValidFrom)** |
| BasedOnTimetableId | int FK → Timetables NULL | Versiunea din care a fost clonată |
| PublishedAt / PublishedByUserId | datetime2 / int FK NULL | |
| LastGenerationRunId | int FK NULL | |
| HardViolations, SoftScore | int NULL | Ultima evaluare |
| RowVersion | rowversion | |

Reguli:

- O versiune **Publicată este imuabilă**. Orice editare creează un Draft nou (clonă), care la publicare o înlocuiește pe cea precedentă de la o dată dată.
- Versiunile publicate pentru același an școlar nu au intervale de valabilitate suprapuse. Regula se impune în serviciul de publicare, într-o tranzacție `SERIALIZABLE`.

**TimetableEntries**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| TimetableId | int FK NOT NULL (cascadă de la Timetable Draft) | |
| TeachingAssignmentId | int FK NOT NULL | Sursa |
| DayOfWeek | tinyint NOT NULL | |
| TimeSlotId | int FK NOT NULL | |
| StartTime, EndTime | time(0) NOT NULL | Copie a intervalului: verificarea suprapunerilor pe timp real și stabilitate dacă intervalele se editează ulterior |
| WeekType | tinyint NOT NULL DEFAULT 0 | 0 = ambele, 1 = A, 2 = B |
| StudentClassId | int FK NOT NULL | Snapshot din încadrare |
| StudentGroupId | int NULL | Snapshot |
| SubjectId, ActivityTypeId | int FK NOT NULL | Snapshot |
| TeacherInstitutionId | int FK NOT NULL | Snapshot |
| RoomId | int FK NULL | NULL = sală nealocată (avertisment) |
| BlockId | uniqueidentifier NULL | Leagă orele consecutive ale unui laborator |
| IsLocked | bit NOT NULL DEFAULT 0 | Poziția nu se modifică la regenerare |
| Source | tinyint | Generat / Manual |

Indecși:

- (TimetableId, TeacherInstitutionId, DayOfWeek)
- (TimetableId, StudentClassId, DayOfWeek)
- (TimetableId, RoomId, DayOfWeek)

Plasă de siguranță: **UNIQUE filtrat (TimetableId, TeacherInstitutionId, DayOfWeek, TimeSlotId) WHERE WeekType = 0**. Prinde dublurile banale. Restul conflictelor (timp real între schimburi, A/B, grupe, săli cu capacitate multiplă) sunt verificate de **validatorul de domeniu** (`TimetableValidator`), comun pentru editarea manuală și pentru generator.

De ce se păstrează snapshot-ul (Teacher/Class/Subject) în `TimetableEntries`: dacă încadrarea se schimbă (de ex. un profesor nou din semestrul II), versiunea publicată anterior rămâne corectă din punct de vedere istoric.

**GenerationRuns**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| TimetableId | int FK NOT NULL | Draft-ul țintă |
| Scope | tinyint | Integral / Parțial |
| ScopeFilterJson | nvarchar(max) | Clase, profesori sau zile de regenerat |
| Status | tinyint | În coadă / Rulează / Reușit / Fezabil (fără optim demonstrat) / Infezabil / Anulat / Eroare |
| Solver | varchar(30) | „CP-SAT” |
| TimeLimitSeconds, RandomSeed, Workers | int | |
| ObjectiveValue, BestBound | bigint NULL | |
| HardViolations | int | 0 la succes |
| SoftBreakdownJson | nvarchar(max) | Scor pe fiecare preferință (pentru raport) |
| DiagnosticsJson | nvarchar(max) | Cauze de infezabilitate |
| RequestedByUserId | int FK | |
| QueuedAt, StartedAt, FinishedAt | datetime2 | |

### 4.12 Modificări punctuale (pe dată)

**TimetableExceptions**

| Coloană | Tip | Note |
|---|---|---|
| Id | int PK | |
| InstitutionId | int FK NOT NULL | |
| TimetableId | int FK NOT NULL | Versiunea publicată la care se referă |
| TimetableEntryId | int FK NULL | NULL pentru ore suplimentare |
| Date | date NOT NULL | |
| Type | tinyint NOT NULL | Anulare, Mutare (reprogramare), Suplinire, Schimbare sală, Oră suplimentară |
| NewDate, NewStartTime, NewEndTime | NULL | Pentru mutare |
| NewRoomId | int FK NULL | |
| SubstituteTeacherInstitutionId | int FK → TeacherInstitutions NULL | Pentru suplinire |
| Reason | nvarchar(300) | |

**UNIQUE (TimetableEntryId, Date)**, filtrat pentru `TimetableEntryId` NOT NULL: o singură excepție per oră și dată.

### 4.13 Integrare Jurnal: ore datate (amânată – dezvoltare viitoare)

> **Decizie:** `LessonSessions` nu face parte din planificarea actuală. Modelul rămâne ca referință.

**LessonSessions**

| Coloană | Tip | Note |
|---|---|---|
| Id | bigint PK | Volum mare: ~30 clase × 30 ore × 36 săpt. ≈ 32.000 rânduri/an/instituție |
| InstitutionId, SchoolYearId | int FK NOT NULL | |
| Date | date NOT NULL | |
| StartTime, EndTime | time(0) NOT NULL | Snapshot |
| StudentClassId | int FK NOT NULL | Snapshot |
| StudentGroupId | int NULL | Snapshot |
| SubjectId, ActivityTypeId | int FK NOT NULL | Snapshot |
| PlannedTeacherInstitutionId | int FK NOT NULL | Din orar |
| ActualTeacherInstitutionId | int FK NULL | Cine a ținut efectiv ora (≠ planificat → suplinire) |
| RoomId | int FK NULL | |
| Status | tinyint NOT NULL | 0 = Planificată, 1 = Realizată, 2 = Anulată, 3 = Reprogramată, 4 = Suplinită |
| SourceTimetableId | int FK NULL | Versiunea din care provine |
| SourceTimetableEntryId | int FK NULL | `ON DELETE SET NULL`: ștergerea unei poziții nu afectează istoricul |
| TimetableExceptionId | int FK NULL | |
| RescheduledFromSessionId / RescheduledToSessionId | bigint FK NULL | Legătura dintre ora anulată și cea recuperată |
| IsExtra | bit | Oră neplanificată în orar |
| Topic | nvarchar(500) NULL | Tema lecției (Jurnal) |
| ConfirmedAt / ConfirmedByUserId | NULL | Momentul în care ora devine „Realizată” |
| HasJournalData | bit (calculat sau întreținut) | Există prezențe, note sau temă; protejează rândul la resincronizare |

Indecși:

- **UNIQUE (SourceTimetableEntryId, Date)** filtrat NOT NULL, pentru idempotența materializării
- (InstitutionId, Date)
- (StudentClassId, Date)
- (PlannedTeacherInstitutionId, Date)
- (ActualTeacherInstitutionId, Date)

---

## 5. Diagrama ER (Mermaid)

> *Actualizată:* rolurile pe instituție sunt M:N, s-au adăugat solicitările de înregistrare, iar `LessonSessions` (amânat) a fost scos din diagramă.

```mermaid
erDiagram
    Users ||--o{ UserInstitutions : "membru"
    Institutions ||--o{ UserInstitutions : ""
    UserInstitutions ||--o{ UserInstitutionRoles : ""
    InstitutionRoles ||--o{ UserInstitutionRoles : ""
    Users ||--o{ InstitutionRequests : "solicita"
    Institutions |o--o| InstitutionRequests : "creata din"
    InstitutionRequests |o--o{ InstitutionRequests : "retrimisa din"
    Institutions ||--o{ SchoolYears : ""
    Institutions ||--o{ Buildings : ""
    Institutions ||--o{ Rooms : ""
    Institutions ||--o{ RoomTypes : "tipuri proprii"
    Institutions ||--o{ EducationCycles : ""
    Institutions ||--o{ EducationTracks : ""
    Institutions ||--o{ StudyRegimes : ""
    Institutions ||--o{ Subjects : ""
    Institutions ||--o{ TeacherInstitutions : ""

    SchoolYears ||--o{ CalendarPeriods : ""
    SchoolYears |o--o{ SchoolYears : "copiat din"
    SchoolYears ||--o{ Shifts : ""
    SchoolYears ||--o{ StudentClasses : ""
    SchoolYears ||--o{ CurriculumPlans : ""
    SchoolYears ||--o{ TeachingAssignments : ""
    SchoolYears ||--o{ TeacherYearSettings : ""
    SchoolYears ||--o{ AvailabilityRules : ""
    SchoolYears ||--o{ ScheduleRules : ""
    SchoolYears ||--o{ Timetables : ""

    Buildings ||--o{ Rooms : ""
    RoomTypes ||--o{ Rooms : ""

    EducationCycles ||--o{ GradeLevels : ""
    EducationTracks ||--o{ EducationTrackCycles : ""
    EducationCycles ||--o{ EducationTrackCycles : ""
    EducationTracks ||--o{ Profiles : ""
    Profiles ||--o{ Specializations : ""
    GradeLevels ||--o{ StudentClasses : ""
    Specializations |o--o{ StudentClasses : ""
    StudyRegimes |o--o{ StudentClasses : ""
    Shifts ||--o{ StudentClasses : "schimbul clasei"
    Rooms |o--o{ StudentClasses : "sala implicita"
    StudentClasses ||--o{ StudentGroupSets : ""
    StudentGroupSets ||--o{ StudentGroups : ""

    Shifts ||--o{ ShiftBreaks : ""
    Shifts ||--o{ TimeSlots : ""
    Shifts ||--o{ ShiftGradeLevels : ""
    GradeLevels ||--o{ ShiftGradeLevels : ""

    Subjects ||--o{ SubjectActivityTypes : ""
    ActivityTypes ||--o{ SubjectActivityTypes : ""
    Subjects ||--o{ SubjectRoomRequirements : "regula generala"
    SubjectActivityTypes ||--o{ SubjectRoomRequirements : "regula activitatii"
    RoomTypes ||--o{ SubjectRoomRequirements : ""

    Users |o--o| Teachers : "cont optional"
    Teachers ||--o{ TeacherInstitutions : "identitate comuna"
    TeacherInstitutions ||--o{ TeacherSubjects : ""
    Subjects ||--o{ TeacherSubjects : ""
    TeacherInstitutions ||--o{ TeacherYearSettings : ""
    TeacherInstitutions |o--o{ AvailabilityRules : ""
    Rooms |o--o{ AvailabilityRules : ""
    StudentClasses |o--o{ AvailabilityRules : ""

    CurriculumPlans ||--o{ CurriculumPlanItems : ""
    GradeLevels ||--o{ CurriculumPlans : ""
    Subjects ||--o{ CurriculumPlanItems : ""
    ActivityTypes ||--o{ CurriculumPlanItems : ""
    StudentClasses ||--o{ ClassCurriculumOverrides : ""

    StudentClasses ||--o{ TeachingAssignments : ""
    StudentGroups |o--o{ TeachingAssignments : ""
    TeacherSubjects ||--o{ TeachingAssignments : "profesor+disciplina"
    ActivityTypes ||--o{ TeachingAssignments : ""
    CurriculumPlanItems |o--o{ TeachingAssignments : ""

    ConstraintDefinitions ||--o{ ScheduleRules : ""

    Timetables ||--o{ TimetableEntries : ""
    Timetables |o--o{ Timetables : "bazat pe"
    Timetables ||--o{ GenerationRuns : ""
    TeachingAssignments ||--o{ TimetableEntries : ""
    TimeSlots ||--o{ TimetableEntries : ""
    Rooms |o--o{ TimetableEntries : ""

    Timetables ||--o{ TimetableExceptions : ""
    TimetableEntries |o--o{ TimetableExceptions : ""

```

---

## 6. Strategia de integrare cu Jurnalul (amânată – dezvoltare viitoare)

> **Decizie:** ProTIC este aplicația „Jurnal”; nu există un Jurnal extern de integrat. Integrarea orelor planificate cu activitățile efective (catalog) este scoasă din planificarea actuală. Strategia de mai jos rămâne ca propunere pentru un modul viitor.

### 6.1 Principiu

**Orarul descrie săptămâna-tip. Jurnalul înregistrează ce s-a întâmplat la o dată concretă.** Legătura dintre ele este `LessonSession`, o instanță datată creată din orarul publicat, cu **copie completă** a datelor (snapshot). Prezențele, notele și tema se leagă **numai** de `LessonSession`, niciodată direct de `TimetableEntry`.

### 6.2 Fluxul

1. **Publicare.** Versiunea V devine „Publicată” cu `ValidFrom`/`ValidTo`. Versiunea publicată anterior primește `ValidTo = ValidFrom(V) − 1` și, după expirare, trece în „Arhivat”.
2. **Materializare.** Un serviciu `LessonSessionMaterializer` generează orele datate pentru intervalul `[max(azi, ValidFrom), ValidTo]`:
   - pentru fiecare zi lucrătoare din calendar (`WorkingDaysMask` − vacanțe − sărbători + zile recuperate cu `ActsAsDayOfWeek`), calculează săptămâna A/B;
   - pentru fiecare `TimetableEntry` compatibil, creează un `LessonSession` cu status *Planificată*.

   Recomand o **fereastră glisantă** (de ex. următoarele 4 săptămâni, extinsă zilnic de un job), în loc de anul întreg. Este mai ieftin și mai rezistent la republicări. Varianta „anul întreg la publicare” este și ea posibilă (vezi Q8).
3. **Republicare** (orar modificat). Se resincronizează **doar** orele cu `Date >= ValidFrom(V nouă)` **și** `Status = Planificată` **și** fără date de Jurnal (`HasJournalData = 0`):
   - cele care nu mai există în noul orar se șterg (sunt doar planificate);
   - cele noi se creează;
   - cele care au deja prezențe, note sau temă **nu se ating**. Ele sunt semnalate ca „orfane” într-un raport de reconciliere.
4. **Modificări punctuale** (`TimetableException`) se aplică pe `LessonSession`:
   - *Anulare* → Status = Anulată;
   - *Mutare* → ora originală devine Reprogramată, iar pentru noua dată/interval se creează un `LessonSession` legat prin `RescheduledFrom/To`;
   - *Suplinire* → `ActualTeacherInstitutionId = suplinitor`, Status = Suplinită (după confirmare);
   - *Oră suplimentară* → `LessonSession` cu `IsExtra = 1` și fără sursă în orar.
5. **Realizare.** Profesorul (sau suplinitorul) deschide ora în Jurnal, completează tema și prezențele → Status = Realizată (sau Suplinită dacă `ActualTeacherInstitutionId ≠ PlannedTeacherInstitutionId`). Ora devine imuabilă după o perioadă configurabilă.

### 6.3 Diferențierea stărilor

| Stare | Condiție |
|---|---|
| Planificată | Generată din orar, încă nedesfășurată sau neconfirmată |
| Realizată | Confirmată de profesorul planificat |
| Anulată | Excepție de anulare (sau zi declarată nelucrătoare după materializare) |
| Reprogramată | Mutată; are `RescheduledToSessionId` |
| Suplinită | Confirmată, cu `ActualTeacherInstitutionId ≠ PlannedTeacherInstitutionId` |

### 6.4 Garanții privind istoricul

- `LessonSession` conține snapshot-ul (clasă, disciplină, profesor, interval, sală). Ștergerea sau modificarea `TimetableEntry`, `TeachingAssignment` sau `TimeSlot` nu schimbă înregistrările trecute.
- FK-ul spre sursă are `ON DELETE SET NULL`. Versiunile publicate nu se șterg, se arhivează.
- Orele cu date de Jurnal nu sunt niciodată șterse automat.
- Rapoarte posibile: ore planificate vs. realizate per profesor/clasă/disciplină, ore suplinite (pentru plata cu ora) și ore nerecuperate.

---

## 7. Motorul de generare automată – recomandare tehnică

### 7.1 Opțiuni evaluate

| Opțiune | Avantaje | Dezavantaje | Verdict |
|---|---|---|---|
| **Google OR-Tools CP-SAT** (NuGet `Google.OrTools`, Apache 2.0) | Solver de top (câștigă constant MiniZinc Challenge); API .NET nativ; restricții hard exacte, obiectiv ponderat pentru soft; hint-uri (stabilitate față de versiunea anterioară); fixarea variabilelor (poziții blocate, regenerare parțială); multi-thread; limită de timp; diagnostic de infezabilitate prin *assumptions* | Dependență nativă (~30–50 MB); **fără `win-x86`**; consum CPU/RAM semnificativ pe durata rulării; modelarea cere expertiză | **Recomandat** |
| FET (open-source, specializat pe orare școlare) | Matur, folosit în școli din România | GPL v2+ (incompatibil cu integrarea în produs închis); aplicație separată C++/Qt, integrare doar prin import/export XML; modelul de date nu se mapează direct | Doar ca import/export opțional |
| Timefold Solver (fost OptaPlanner) | Excelent pentru orare, scor hard/soft nativ | Java/Python, fără .NET; ar necesita microserviciu separat | Alternativă dacă se acceptă un serviciu Java |
| Euristică proprie (greedy + tabu search / simulated annealing) | Fără dependențe; control total | Efort mare; calitate și fiabilitate greu de garantat; fără demonstrație de infezabilitate | Doar ca fallback |
| MIP comercial (Gurobi/CPLEX) | Foarte puternic | Licențe costisitoare | Nejustificat |

### 7.2 Arhitectura propusă

```
UI „Generare” ──► GenerationService.Enqueue() ──► GenerationRuns (Status = În coadă)
                                                        │
                         TimetableGenerationWorker (BackgroundService, 1 job concurent)
                                                        │
          ProblemBuilder (EF → model în memorie: lecții, sloturi, săli, restricții)
                                                        │
                    PreValidator (verificări rapide de fezabilitate, mesaje clare)
                                                        │
                ITimetableSolver ──► CpSatTimetableSolver (OR-Tools)
                                                        │
          ResultWriter (TimetableEntries în Draft) + TimetableValidator (re-verificare)
```

- `ITimetableSolver` izolează OR-Tools: motorul poate fi schimbat sau mutat într-un serviciu separat (Worker Service/container) fără a afecta restul.
- Rulare asincronă, cu progres (`SolutionCallback` → actualizează `GenerationRuns`) și anulare.
- **Hosting:** un pool IIS partajat poate recicla procesul sau limita CPU-ul. Recomand: limită de timp configurabilă (60–300 s), `num_workers` ajustat la mediul de găzduire și, dacă hostingul este restrictiv, mutarea solverului într-un proces sau serviciu dedicat. Vezi Q9.

### 7.3 Schița modelului CP-SAT

**Unitate de planificare:** „lecția” = o oră (sau un bloc de `BlockSize` ore) dintr-o încadrare. De exemplu, IX A Informatică Lab 3 h, cu bloc de 2 → un bloc de 2 h + o lecție de 1 h.

**Variabile:**

- `x[l,d,s] ∈ {0,1}`: lecția *l* începe în ziua *d*, la intervalul *s*. Sunt create doar pentru combinațiile permise (schimbul clasei, disponibilitate profesor/clasă, sloturi consecutive pentru blocuri). Aceasta reduce masiv modelul.
- `r[l,k] ∈ {0,1}`: lecția *l* folosește sala *k* (doar sălile compatibile ca tip și capacitate). Pentru lecțiile fără cerințe speciale care stau în sala clasei, sala se fixează și variabila nu se mai creează.
- Variabile de produs `y[l,d,s,k]` doar unde sunt necesare (săli rare: laboratoare, sală de sport). Alternativ, sălile se modelează prin `AddCumulative`/numărare pe tip, apoi se atribuie săli concrete într-o fază a doua (*two-phase*). Recomand abordarea **hibridă**: sălile rare sunt integrate în model, sălile generale se atribuie în a doua fază.

**Restricții hard:**

| Restricție | Implementare |
|---|---|
| Numărul de ore din plan | `Σ_{d,s} x[l,d,s] = 1` pentru fiecare lecție |
| Profesor fără suprapunere | Pentru fiecare profesor și fiecare **moment real** (intervalele se proiectează pe o axă de timp comună, pentru suprapunerile între schimburi): `Σ x ≤ 1` |
| Clasă/grupă fără suprapunere | Clasă întreagă + toate grupele ≤ 1; grupele din același set pot rula în paralel |
| Sală | `Σ ≤ MaxConcurrentActivities`; tip și capacitate prin filtrarea domeniului |
| Disponibilitate și schimb | Variabilele interzise nu se creează |
| Poziții blocate | `x = 1` fixat (și sala fixată) |
| Regenerare parțială | Toate pozițiile din afara domeniului ales sunt fixate |
| Limite zilnice/săptămânale profesor; `MaxPerDay` per încadrare | Sume liniare |
| Săptămâni A/B | Dublarea axei de timp (A și B); `WeekType = 0` ocupă ambele |

**Preferințe soft** (obiectiv: `minimize Σ wᵢ · penalizareᵢ`, cu `wᵢ` din `ScheduleRules.Weight`):

| Preferință | Modelare |
|---|---|
| Ferestre profesori/elevi | Per (resursă, zi): `first`, `last`, `count`; ferestre = `last − first + 1 − count`. Pentru clase se folosește de obicei restricție hard „fără ferestre” plus ore începând de la prima oră a schimbului |
| Distribuirea disciplinelor în săptămână | Penalizare pentru mai multe ore din aceeași disciplină în aceeași zi; penalizare pentru zile consecutive |
| Discipline solicitante | `Σ DifficultyLevel` per clasă și zi peste un prag → penalizare |
| Preferințele profesorilor | `AvailabilityRules` de tip Preferat/De evitat → bonus/penalizare pe `x` |
| Deplasări | Indicator de schimbare a clădirii între ore consecutive ale profesorului × `TravelMinutes` |
| Laboratoare consecutive | Impus hard prin `BlockSize`; soft pentru gruparea mai multor blocuri |
| Echilibru zilnic | `max − min` ore pe zi per clasă/profesor |
| Stabilitate | Penalizare pentru pozițiile diferite față de versiunea de bază, plus `AddHint` din versiunea anterioară |

### 7.4 Diagnostic și calitate

- **Pre-validare** (înainte de solver), cu mesaje concrete:
  - ore necesare per profesor ≤ sloturi disponibile;
  - ore per clasă ≤ sloturi ale schimbului;
  - per tip de sală: cerere ≤ capacitate × sloturi;
  - încadrare incompletă față de plan.
- **Infezabilitate:** grupurile de restricții (per profesor, per sală, blocări) se activează prin literali de presupunere. `SufficientAssumptionsForInfeasibility()` indică ce grupuri sunt incompatibile („Prof. X: 24 h încadrate, dar doar 20 sloturi disponibile”).
- **Dimensiune estimată:** liceu mediu, 30 clase × 30 h ≈ 900 lecții, 5 zile × 7 sloturi. După filtrare rezultă ~10–30 mii de variabile booleene pentru timp. CP-SAT găsește de regulă soluții bune în 30–120 s pe 4–8 nuclee.
- **Determinism:** `random_seed` salvat în `GenerationRuns` pentru reproductibilitate.
- **Prototip recomandat** în etapa de implementare: un set de date real, anonimizat (Q10), pentru calibrarea timpului și a ponderilor înainte de UI.

---

## 8. Structura funcțională (meniul „Orar”)

| Ecran | Conținut principal | Roluri |
|---|---|---|
| Panou general | Anul curent, stadiul configurării (checklist), versiunea publicată, conflicte, ultimele rulări | Toți |
| Configurare an școlar | Ani, curent, zile lucrătoare, A/B, calendar (vacanțe, sărbători, module), **preluare din anul anterior** | OrarAdmin |
| Săli | Clădiri, tipuri de săli, săli, indisponibilități | OrarAdmin |
| Niveluri și clase | Cicluri X–Y, ani de studiu, profiluri și specializări, clase (generare automată), grupe | OrarAdmin, Secretariat |
| Discipline | Discipline, tipuri de activitate, cerințe de sală | OrarAdmin |
| Profesori | Date, cont asociat, discipline, normă și limite, disponibilitate (grilă clic) | OrarAdmin; profesorul își poate propune disponibilitatea (Q3) |
| Schimburi și intervale | Schimburi, pauze speciale, generare și editare intervale, asociere cu nivelurile | OrarAdmin |
| Planuri de învățământ | Planuri-cadru, linii, particularizări per clasă | OrarAdmin |
| Încadrare profesori | Grilă clasă × disciplină, totaluri per profesor vs. normă, validare față de plan | OrarAdmin, Director |
| Restricții și preferințe | Activare și ponderi (slidere), reguli cu domeniu | OrarAdmin |
| Generare orar | Integral/parțial, limită de timp, progres, rezultat, diagnostic | OrarAdmin |
| Vizualizare și editare | Grile per clasă / profesor / sală, drag & drop cu validare live, blocare/deblocare, istoric modificări | OrarAdmin; ceilalți doar citire |
| Versiuni și publicare | Listă versiuni, comparare (diff), clonare, publicare cu `ValidFrom`, arhivare; excepții punctuale și suplinire | OrarAdmin, Director |
| Rapoarte | Orar per clasă / profesor / sală (PDF/Excel), încărcare profesori, ocupare săli, ferestre, planificat vs. realizat | Toți (după rol) |

**Preluarea din anul anterior** este un asistent pe pași (wizard) care copiază selectiv: calendar (cu decalarea datelor) → schimburi și intervale → planuri → clase promovate (IX A → X A; clasele terminale se elimină, se adaugă clase noi la nivelul de intrare) → setările profesorilor → încadrare (mapată pe clasele promovate) → reguli. Fiecare pas este opțional, iar `CopiedFromSchoolYearId` asigură trasabilitatea.

---

## 9. Ordinea etapelor de implementare

| # | Etapă | Livrabile | Dependențe |
|---|---|---|---|
| 0 | Prerechizite | Decizii Q1–Q12; rotirea credențialelor din `appsettings.json` și hash-uirea parolelor (recomandat); publicare `win-x64` | — |
| 1 | Multi-instituție și autorizare **(implementată)** | `Institutions`, `InstitutionRequests`, `InstitutionRoles`, `UserInstitutions`, `UserInstitutionRoles`, `ITenantContext`, filtre globale, politici, selector de instituție | 0 |
| 2.1 | An școlar și calendar școlar **(implementată)** | `SchoolYears`, `CalendarPeriods`, `ISchoolCalendarService`, meniul Orar › Configurare (Ani școlari, Calendar școlar), selectorul de an, calendarul anual interactiv cu sumar | 1 |
| 2.2 | Clădiri, săli și nomenclatoare de infrastructură **(implementată)** | `Buildings`, `BuildingDistances` (matricea timpilor de deplasare), `RoomTypes` (10 tipuri de sistem + tipuri proprii), `Rooms` (inclusiv generare în serie); Orar › Configurare › Săli și infrastructură; Administrare › Tipuri de săli de sistem | 1 |
| 2.3 | Structura de învățământ **(implementată)** | `EducationCycles`, `GradeLevels` (generate din interval), `EducationTracks` + `EducationTrackCycles`, `Profiles`, `Specializations`, `StudyRegimes`; Orar › Configurare › Structura de învățământ, cu „Configurare rapidă” | 1 |
| 2.4 | Discipline **(implementată)** | `Subjects`, `ActivityTypes` (6 tipuri de sistem + tipuri proprii), `SubjectActivityTypes`, `SubjectRoomRequirements` (compatibilitatea cu tipurile de sală, cu moștenire și locuri echipate), `IRoomCompatibilityService` și verificarea statică a sălilor, preluarea a 27 de discipline predefinite; Orar › Configurare › Discipline; Administrare › Tipuri de activități de sistem | 1, 2.2 |
| 2.5 | Profesori **(implementată)** | `Teachers` (identitate comună), `TeacherInstitutions`, `TeacherSubjects` (discipline predate, cu disciplina principală), `TeacherYearSettings` (norme didactice și limite pe an), legarea de conturile de utilizator, „Preia din anul anterior”; Orar › Configurare › Profesori (Profesori, Discipline predate, Norme didactice) | 1, 2.1, 2.4 |
| 3.1 | Schimburi și intervale orare **(implementată)** | `Shifts`, `ShiftBreaks` (pauze speciale), `TimeSlots` (program standard + programe particularizate pe zile, intervale modificate manual), `ShiftGradeLevels` (schimbul implicit al nivelurilor); generare cu previzualizare și regenerare cu puncte fixe; editorul vizual (timeline interactiv + tabel sincronizat, undo/redo); „Preia schimburile din anul anterior”; Orar › Configurare › Schimburi și intervale orare | 2.1, 2.3 |
| 3.2 | Clase și grupe **(implementată)** | `StudentClasses` (schimb moștenit/personalizat, sală de bază, diriginte, legătura cu anul anterior), `StudentGroupSets`, `StudentGroups`, `StudentGroupSetSubjects`, `IStudentGroupConflictService`; generarea claselor (total dorit, completarea golurilor, previzualizare editabilă), generarea grupelor (după număr, capacitate sau sală), bare segmentate editabile prin tragere, repartizarea sălilor de bază, „Preia clasele din anul anterior”; Orar › Configurare › Clase și grupe | 3.1 |
| 4.1.1 | Catalogul de template-uri pentru planurile de învățământ **(implementată)** | `StandardNomenclatureItems` (identificatori standard) și asocierile `StandardItemId` din nomenclatoarele instituției, `CurriculumComponents`, `CurriculumAreas`, `CurriculumTemplates` (globale și instituționale, versiuni, proveniență, generații), `CurriculumTemplateGrades`, `CurriculumTemplateItems`, `CurriculumTemplateItemHours`; `ICurriculumTemplateEligibilityService` (aplicabilitate progresivă pe generații), preluarea în instituție cu asocieri, importul idempotent al catalogului (doar date fictive de test; catalogul oficial este o cerință separată); Administrare › Planuri-cadru globale; Orar › Planuri de învățământ (Catalog național, Template-urile instituției) | 2.3, 2.4 |
| 4.1.2 | Editorul matriceal al template-urilor **(implementată)** | Editorul suprapus (editabil sau doar citire) din catalogul global și din template-urile instituției: matrice clase × componente, arii reordonabile, editare ca în Excel (selecție, copiere/lipire, umplere, undo/redo), proprietăți pe celulă (fix, interval, anual, nu se aplică), totaluri și referințe, distribuirea pe activități (doar instituțional), panoul de verificare, salvarea diferențelor cu `RowVersion`, publicare și versiune nouă; `CurriculumTemplateAreas`, `CurriculumTemplateComponents`, `CurriculumTemplateReferenceTotals`, `CurriculumTemplateActivityHours`, coloanele noi pe linii și ore | 4.1.1 |
| 4.1.3 | Planurile-cadru predefinite (OMEC 4350/2025, anexele 2–5) **(implementată)** | Fișierele JSON ale celor patru planuri, `ICurriculumTemplateSeedService` (analiză, aplicare idempotentă, protecția versiunilor publicate și a copiilor instituționale), dialogul de sincronizare, verificarea și publicarea ca oficial; poziția `BUG`, referințele pe arie și componentă, coloanele de amprentă și de confirmare | 4.1.2 |
| 4.1.3.A–F | Catalogul național de planuri-cadru predefinite – infrastructura **(implementată)** | Familii de planuri cu manifest (bază legală, acoperire, documente lipsă), sincronizare pe familii, template-uri orfane listate, planuri derivate materializate (intensiv/bilingv), ore anuale, grup de predare, surse neverificate (fără confirmare/publicare), situația în anul școlar și filtrele pe situație și ordin, avertismentul de suprapunere; datele planurilor B–F așteaptă textele oficiale (vezi `ORAR-CURRICULUM-CATALOG.md`) | 4.1.3 |
| 4 | Planuri anuale, particularizări și încadrare | Planul anual pornind din template-ul instituțional, particularizările pe clasă, încadrarea cu validări și totaluri | 3, 4.1.3 |
| 5 | Disponibilități și reguli | `AvailabilityRules` (pe `TeacherInstitutionId`), `ConstraintDefinitions` (seed) și `ScheduleRules`; folosește limitele din `TeacherYearSettings` (etapa 2.5) | 4 |
| 6 | Orar manual și validator | `Timetables`, `TimetableEntries`, `TimetableValidator`, grile de vizualizare, editare manuală, blocare | 5 |
| 7 | Prototipul motorului CP-SAT | Proiect separat de test/consolă pe date reale; calibrare | 5 (paralel cu 6) |
| 8 | Generare integrată | `GenerationRuns`, worker, generare integrală/parțială, diagnostic | 6, 7 |
| 9 | Versiuni și publicare | Clonare, comparare, publicare, arhivare | 6 |
| 10 | ~~Integrare Jurnal~~ (amânată prin decizie) | `TimetableExceptions` și suplinirile rămân în etapa 9; `LessonSessions` și materializarea sunt dezvoltare viitoare | 9 |
| 11 | Preluare din anul anterior | Wizard de copiere (folosește `CopiedFromSchoolYearId`); opțional import din catalogul național al structurii anului școlar | 2–5 |
| 12 | Rapoarte și export | PDF/Excel, rapoarte de încărcare (rapoartele de realizare depind de modulul viitor de catalog) | 9 |

Fiecare etapă vine cu migrația EF proprie, testele de serviciu (proiect de teste nou, xUnit) și resursele ro/en.

---

## 10. Probleme și decizii care necesită clarificare

| # | Întrebare | Recomandarea mea |
|---|---|---|
| **Q1** ✅ | *Închisă: ProTIC este Jurnalul; integrarea externă este amânată.* **Unde este „Jurnalul”?** Nu există în acest repository (nici în branch-uri). Este alt sistem sau repository, o bază de date separată, sau urmează să fie construit în ProTIC? | Dacă se construiește în ProTIC: `LessonSession` = ora din Jurnal. Dacă este extern: `LessonSession` + API/export ca punct de integrare. Am nevoie de acces la modelul lui pentru a evita duplicarea profesorilor, claselor și disciplinelor |
| **Q2** ✅ | *Închisă: rolurile `InstitutionAdmin`, `TimetableManager`, `Director`, `Secretariat`, `Teacher`, `Viewer`, mai multe per instituție; drepturile pe module se stabilesc la fiecare etapă.* Ce roluri pe instituție și ce drepturi (cine configurează, cine publică, ce vede profesorul, ce văd elevii/părinții)? | OrarAdmin (tot), Director (aprobă/publică), Secretariat (clase, profesori), Profesor (vede orarul, își propune disponibilitatea), Vizualizare |
| **Q3** | Își introduc profesorii singuri disponibilitatea și preferințele, cu aprobare? | Da, cu aprobare din partea OrarAdmin |
| **Q4** | Un profesor care predă la mai multe instituții din platformă (cumul): verificăm conflictele **între instituții**? Ar însemna o identitate comună (`Person`/`User`) peste tenanți | Faza 1: indisponibilitățile externe se introduc manual ca `AvailabilityRules`. Ulterior: detectare automată prin `UserId` comun |
| **Q5** | Ce înseamnă exact „nivel de învățământ X–Y”: ciclul (gimnaziu V–VIII) sau anul de studiu? Avem nevoie și de primar și preșcolar? | Modelul propus are ambele: `EducationCycle` (interval) + `GradeLevel` (an) |
| **Q6** | Există **clase reunite** (o oră cu elevi din mai multe clase, de ex. religie sau limbi străine pe grupe mixte) și **predare în echipă** (2 profesori în aceeași oră)? | Dacă da, includem extensiile `TeachingAssignmentAudiences` / `CoTeachers` de la început, pentru că sunt greu de adăugat după motor |
| **Q7** | Sala de sport sau terenul pot găzdui mai multe clase simultan? Care sunt „activitățile incompatibile” dintr-o sală? | `MaxConcurrentActivities` per sală; implicit 1 |
| **Q8** ⏸ | *Amânată odată cu integrarea Jurnal.* Materializarea orelor în Jurnal: fereastră glisantă (de ex. 4 săptămâni) sau anul întreg la publicare? | Fereastră glisantă |
| **Q9** | Unde rulează aplicația în producție (IIS partajat? câte nuclee și ce limită de memorie)? Se poate trece pe x64 și accepta un proces sau serviciu separat pentru solver? | Trecere pe x64 obligatorie pentru OR-Tools; solver în proces cu limită de timp, cu opțiunea de serviciu separat |
| **Q10** | Putem primi un set de date real (anonimizat) al unei școli: clase, încadrare, planuri, săli? | Necesar pentru prototip și calibrarea ponderilor |
| **Q11** | Săptămâni A/B: sunt necesare din prima versiune sau ulterior? Ore de 0,5/săpt.? | Modelul le suportă; în UI și în motor le putem amâna pentru faza 2 |
| **Q12** | Cine introduce planurile-cadru: manual per școală, sau dorim un catalog central (la nivel de platformă) al planurilor-cadru ministeriale, copiat în fiecare instituție? | Catalog central opțional, copiat în instituție (păstrează izolarea) |
| **Q13** | Ora de dirigenție: oră obișnuită din încadrare, sau cu regulă specială (de ex. fixă, cu dirigintele)? | Oră obișnuită + regulă opțională de poziționare |
| **Q14** ⏸ | *Amânată odată cu integrarea Jurnal.* Interval de editare a Jurnalului: după cât timp o oră „Realizată” devine needitabilă? Cine poate confirma o suplinire? | Configurabil per instituție (de ex. 7 zile); confirmarea de către Director/Secretariat |
| **Q15** ✅ | *Închisă: română implicit (implementat).* Limba implicită a aplicației este `en`. Modulul Orar va fi folosit preponderent în română: schimbăm cultura implicită în `ro`? | Da, `ro` implicit (schimbare de configurare, separată) |
| **Q16** | Securitate: rotim credențialele SQL expuse în git și introducem hash-ul parolelor înainte de a stoca date personale ale profesorilor? | Da, ca etapă 0 separată |
