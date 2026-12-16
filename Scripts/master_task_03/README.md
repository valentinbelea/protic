# Scripturi SQL – branch `master_task_03` (modulul Orar, etapele 1, 2.1, 2.2, 2.3, 2.4 și 2.5)

Scripturile `01`–`06` sunt generate din migrațiile EF Core ale proiectului (`dotnet ef migrations script --idempotent`)
și completate cu verificări de siguranță. Aplicația **nu** aplică migrații la pornire, deci baza de producție
trebuie actualizată cu aceste scripturi **înainte** de publicarea versiunii noi.

| Ordine | Script | Migrația EF | Ce face |
|---|---|---|---|
| 0 | `00_BaselineMigrationsHistory.sql` | – (cele 6 migrații existente) | O singură dată, pe o bază creată fără migrații EF: creează `__EFMigrationsHistory` și înregistrează migrațiile `InitialCreate` … `AddQuizSubmissions` |
| 1 | `01_AddInstitutions.sql` | `20261214162402_AddInstitutions` | Creează `Institutions`, `InstitutionRequests`, `InstitutionRoles` (cu cele 6 roluri), `UserInstitutions`, `UserInstitutionRoles` |
| 2 | `02_AddSchoolYearsAndCalendar.sql` | `20261214165333_AddSchoolYearsAndCalendar` | Creează `SchoolYears`, `CalendarPeriods` |
| 3 | `03_AddBuildingsAndRooms.sql` | `20261215114508_AddBuildingsAndRooms` | Creează `Buildings`, `BuildingDistances`, `RoomTypes` (cu cele 10 tipuri de sală de sistem), `Rooms` |
| 4 | `04_AddEducationStructure.sql` | `20261215124942_AddEducationStructure` | Creează `EducationCycles`, `GradeLevels`, `EducationTracks`, `EducationTrackCycles`, `Profiles`, `Specializations`, `StudyRegimes` (goale; structura se configurează din aplicație) |
| 5 | `05_AddSubjectsAndActivityTypes.sql` | `20261215143914_AddSubjectsAndActivityTypes` | Creează `Subjects`, `ActivityTypes` (cu cele 6 tipuri de activitate de sistem: Teorie, Laborator, Practică, Seminar, Atelier, Proiect), `SubjectActivityTypes`, `SubjectRoomRequirements` (disciplinele pornesc goale) |
| 6 | `06_AddTeachers.sql` | `20261216095006_AddTeachers` | Creează `Teachers` (identitatea profesorului, comună instituțiilor, cu legătura opțională la un cont de utilizator), `TeacherInstitutions` (cod, denumire compactă, culoare și stare în instituție), `TeacherSubjects` (disciplinele predate, cel mult una principală), `TeacherYearSettings` (încadrarea, norma și limitele pe an școlar); toate pornesc goale |

Scripturile **doar adaugă** tabele noi; nu modifică și nu șterg tabele sau date existente.

## De ce există scriptul 00 (baseline)

Baza de producție a fost creată fără migrații EF, deci nu are tabela `__EFMigrationsHistory`, în care EF
ține evidența migrațiilor aplicate. Scripturile `01`–`06` se bazează pe această evidență. Scriptul `00`:

1. verifică întâi că schema existentă corespunde exact migrației `20260326075724_AddQuizSubmissions`
   (toate tabelele și coloanele, cu tipul, lungimea și nulabilitatea așteptate; cheia primară `Users.Id`)
   și că tabelele etapelor noi nu există încă. La orice diferență afișează lista diferențelor, se oprește
   și **nu modifică nimic**: trimiteți lista echipei de dezvoltare;
2. abia apoi creează `__EFMigrationsHistory` (identică cu cea creată de EF) și înregistrează cele 6 migrații.

Dacă tabela există deja și conține migrațiile de bază (de ex. o bază creată cu `dotnet ef database update`),
scriptul afișează un mesaj și nu face nimic. Tabelele sau coloanele în plus față de model nu sunt verificate.

## Proprietăți

- **Precondiții:** fără `__EFMigrationsHistory`, `01`–`06` și rollback-urile se opresc cu mesajul
  „rulați mai întâi 00_BaselineMigrationsHistory.sql”. `01` rulează doar dacă baza este la
  `20260326075724_AddQuizSubmissions`, `02` doar după `01`, `03` doar după `02`, `04` doar după `03`, `05` doar după `04`, iar `06` doar după `05`.
  Când o precondiție nu este îndeplinită, scriptul afișează un mesaj și nu execută nimic.
- **Idempotente:** pot fi rulate de mai multe ori; pașii deja aplicați sunt săriți.
- **Tranzacționale** (`XACT_ABORT ON`): la orice eroare nu rămâne nimic aplicat.
- Setările necesare indecșilor filtrați (`QUOTED_IDENTIFIER ON` etc.) sunt incluse în script, deci rulează corect
  și din `sqlcmd` fără opțiuni suplimentare.
- La final fiecare script afișează lista migrațiilor aplicate (`__EFMigrationsHistory`).

## Pași pe serverul de producție

1. **Backup complet** al bazei de date.
2. Verificați starea curentă:
   ```sql
   SELECT OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') AS [HistoryTable];
   ```
   - `NULL` (tabela nu există, cazul producției actuale) → rulați `00`, apoi `01`, `02`, `03`, `04`, `05`, `06`;
   - altfel, vedeți ultima migrație aplicată și continuați cu scriptul următor:
     ```sql
     SELECT [MigrationId] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
     ```
3. Rulați scripturile în ordine, pe baza aplicației:
   - **SSMS / Azure Data Studio:** deschideți fișierul, selectați baza corectă și apăsați *Execute*.
     Fișierele sunt UTF-8 (cu BOM), deci diacriticele se citesc corect. După fiecare script verificați
     în *Messages* că nu există erori înainte de a trece la următorul.
   - **sqlcmd** (opțiunea `-b` oprește la prima eroare):
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 00_BaselineMigrationsHistory.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 01_AddInstitutions.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 02_AddSchoolYearsAndCalendar.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 03_AddBuildingsAndRooms.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 04_AddEducationStructure.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 05_AddSubjectsAndActivityTypes.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 06_AddTeachers.sql
     ```
4. Verificați că lista finală se termină cu `20261216095006_AddTeachers` și că există cele 10 tipuri
   de sală și cele 6 tipuri de activitate de sistem:
   ```sql
   SELECT [Code], [Name], [Color] FROM [dbo].[RoomTypes] WHERE [IsSystem] = 1 ORDER BY [Id];
   ```
   ```sql
   SELECT [Code], [Name], [Abbreviation] FROM [dbo].[ActivityTypes] WHERE [IsSystem] = 1 ORDER BY [Id];
   ```
5. Publicați aplicația.

Utilizatorul SQL folosit trebuie să aibă drept de creare a tabelelor (de ex. `db_ddladmin` + `db_datawriter`).

## Revenire (rollback)

În `rollback/`, de rulat **în ordine inversă** și doar după backup. Rollback-urile **șterg** tabelele noi
împreună cu datele lor; fiecare refuză să ruleze dacă o etapă ulterioară este încă aplicată:

1. `rollback/06_Rollback_AddTeachers.sql` – șterge `TeacherSubjects`, `TeacherYearSettings`, `TeacherInstitutions`,
   `Teachers` (profesorii, legăturile cu conturile, disciplinele predate, normele și limitele din toți anii;
   conturile de utilizator rămân).
2. `rollback/05_Rollback_AddSubjectsAndActivityTypes.sql` – șterge `SubjectRoomRequirements`, `SubjectActivityTypes`,
   `ActivityTypes`, `Subjects` (disciplinele, activitățile lor, compatibilitățile cu sălile și tipurile de activitate,
   inclusiv cele de sistem).
3. `rollback/04_Rollback_AddEducationStructure.sql` – șterge `Specializations`, `Profiles`, `EducationTrackCycles`,
   `EducationTracks`, `GradeLevels`, `EducationCycles`, `StudyRegimes` (structura de învățământ configurată).
4. `rollback/03_Rollback_AddBuildingsAndRooms.sql` – șterge `BuildingDistances`, `Rooms`, `Buildings`, `RoomTypes`
   (clădirile, timpii de deplasare, sălile și tipurile de sală, inclusiv cele de sistem).
5. `rollback/02_Rollback_AddSchoolYearsAndCalendar.sql` – șterge `CalendarPeriods`, `SchoolYears`.
6. `rollback/01_Rollback_AddInstitutions.sql` – șterge tabelele etapei 1.
7. `rollback/00_Rollback_BaselineMigrationsHistory.sql` – șterge doar tabela `__EFMigrationsHistory`
   (de regulă nu este nevoie; o păstrați pentru scripturile viitoare).

Pentru a anula doar etapa 2.5 rulați numai `rollback/06_Rollback_AddTeachers.sql`.
După rollback trebuie republicată versiunea anterioară a aplicației.

## Verificare

Scripturile au fost testate pe SQL Server 2022, în trei situații:

- **ca pe producție** (schema de la `AddQuizSubmissions`, fără `__EFMigrationsHistory`):
  - `01`–`06` și rollback-urile se opresc curat, cu mesaj, fără nicio eroare „Invalid object name”;
  - `00` urmat de `01`–`06` produce o schemă identică cu cea creată de `dotnet ef database update`
    (coloane, indecși și coloanele lor, constrângeri CHECK, chei străine și coloanele lor, rolurile,
    tipurile de sală și tipurile de activitate de sistem inserate, lista migrațiilor);
  - rularea repetată nu schimbă nimic; ordinea greșită (scripturi și rollback-uri) este refuzată;
  - rollback-ul complet readuce baza exact la starea inițială, iar reaplicarea funcționează;
  - EF nu mai raportează migrații în așteptare;
- **schemă diferită** (o coloană lipsă, o lungime diferită, o tabelă nouă deja existentă): `00` listează
  diferențele și nu modifică nimic;
- **bază creată cu migrații** (are deja `__EFMigrationsHistory`): `00` nu face nimic, `01`–`06` funcționează;
- **bază aflată deja la etapa 2.4** (scripturile `00`–`05` rulate): doar `06` se aplică; rollback-ul `06` și
  reaplicarea dau aceeași schemă ca EF, iar rularea repetată a lui `06` păstrează datele introduse.

## Regenerare

Scripturile EF de bază se pot regenera din `DocumentPortal/DocumentPortal`:
```bash
dotnet ef migrations script AddQuizSubmissions AddInstitutions --idempotent -o 01.sql
```
```bash
dotnet ef migrations script AddInstitutions AddSchoolYearsAndCalendar --idempotent -o 02.sql
```
```bash
dotnet ef migrations script AddSchoolYearsAndCalendar AddBuildingsAndRooms --idempotent -o 03.sql
```
```bash
dotnet ef migrations script AddBuildingsAndRooms AddEducationStructure --idempotent -o 04.sql
```
```bash
dotnet ef migrations script AddEducationStructure AddSubjectsAndActivityTypes --idempotent -o 05.sql
```
```bash
dotnet ef migrations script AddSubjectsAndActivityTypes AddTeachers --idempotent -o 06.sql
```
Rollback-urile se generează în sens invers (de ex. `AddTeachers AddSubjectsAndActivityTypes`).

## Modificări aduse scripturilor existente (etapa 2.3)

Scripturile `00`–`03` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 2.3 nu există încă;
- `rollback/03_Rollback_AddBuildingsAndRooms.sql` refuză să ruleze cât timp etapa 2.3 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `04`.

Pe o bază unde `00`–`03` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `04`.

## Modificări aduse scripturilor existente (etapa 2.4)

Scripturile `00`–`04` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 2.4 nu există încă;
- `rollback/04_Rollback_AddEducationStructure.sql` refuză să ruleze cât timp etapa 2.4 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `05`.

Pe o bază unde `00`–`04` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `05`.

## Modificări aduse scripturilor existente (etapa 2.5)

Scripturile `00`–`05` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 2.5 nu există încă;
- `rollback/05_Rollback_AddSubjectsAndActivityTypes.sql` refuză să ruleze cât timp etapa 2.5 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `06`.

Pe o bază unde `00`–`05` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `06`.
