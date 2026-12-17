# Scripturi SQL – branch `master_task_03` (modulul Orar, etapele 1, 2.1, 2.2, 2.3, 2.4, 2.5, 3.1, 3.2, 4.1.1, 4.1.2 și 4.1.3)

Scripturile `01`–`12` sunt generate din migrațiile EF Core ale proiectului (`dotnet ef migrations script --idempotent`)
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
| 7 | `07_AddShiftsAndTimeSlots.sql` | `20261216111405_AddShiftsAndTimeSlots` | Creează `Shifts` (schimburile anului școlar și parametrii lor), `ShiftBreaks` (pauzele speciale), `TimeSlots` (intervalele orare: programul standard și programele particularizate pe zile), `ShiftGradeLevels` (schimbul implicit al nivelurilor de studiu); toate pornesc goale |
| 8 | `08_AddStudentClassesAndGroups.sql` | `20261216125956_AddStudentClassesAndGroups` | Creează `StudentClasses` (clasele anului școlar: nivel, sufix, specializare, regim, număr de elevi, schimb moștenit sau personalizat, sala de bază, diriginte, legătura cu clasa din anul anterior), `StudentGroupSets`, `StudentGroups` (grupele, doar cu numărul de elevi), `StudentGroupSetSubjects`; toate pornesc goale. Adaugă în `Rooms` constrângerea unică `AK_Rooms_Id_InstitutionId` (Id, InstitutionId) |
| 9 | `09_AddCurriculumTemplates.sql` | `20261216145726_AddCurriculumTemplates` | Creează `StandardNomenclatureItems` (identificatorii standard pentru cicluri, filiere, profiluri, specializări, regimuri, discipline, forme și limbi; 67 de elemente de sistem), `CurriculumComponents` (6 componente de sistem, coduri TC, CD, CDS, CDL, CS, CDEOS), `CurriculumAreas` (7 arii curriculare de sistem), `CurriculumTemplates` (template-urile globale și ale instituțiilor, cu versiuni), `CurriculumTemplateGrades`, `CurriculumTemplateItems`, `CurriculumTemplateItemHours`; template-urile pornesc goale (catalogul oficial **nu** este populat). Adaugă coloana opțională `StandardItemId` (NULL, cu index și cheie străină) în `EducationCycles`, `EducationTracks`, `Profiles`, `Specializations`, `StudyRegimes`, `Subjects` |
| 10 | `10_AddCurriculumTemplateEditor.sql` | `20261217084954_AddCurriculumTemplateEditor` | Pentru editorul matriceal: creează `CurriculumTemplateAreas` (ariile planului și ordinea lor), `CurriculumTemplateComponents` (componentele/coloanele planului și ordinea lor), `CurriculumTemplateReferenceTotals` (totaluri de referință, doar pentru comparație), `CurriculumTemplateActivityHours` (distribuirea orelor pe tipuri de activitate, doar la template-urile instituțiilor); toate pornesc goale. Adaugă în `CurriculumTemplateItems` coloanele `PositionCode` și `RowNumber` (cu constrângere și index unic filtrat) și în `CurriculumTemplateItemHours` coloanele `ValueKind`, `IsNotApplicable`, `Requirement`, `Notes`, `MethodNotes` (cu constrângeri CHECK și cheia alternativă (Id, CurriculumTemplateId)); completează `ValueKind` și `RowNumber` pe liniile existente |
| 11 | `11_AddCurriculumCatalogSync.sql` | `20261217125246_AddCurriculumCatalogSync` | Pentru sincronizarea catalogului global cu planurile-cadru OMEC 4350/2025: adaugă în `CurriculumTemplates` coloanele opționale `SourceContentHash` (amprenta conținutului importat), `ContentVerifiedAt` și `ContentVerifiedByUserId` (confirmarea conținutului de către administrator); elimină constrângerea `CK_CurriculumTemplateReferenceTotals_Scope`, ca un total de referință să poată fi pe arie **și** componentă (subtotalurile ariilor din anexe). Planurile-cadru **nu** sunt populate de script: se importă din aplicație |
| 12 | `12_AddCurriculumSourceIssues.sql` | `20261217134840_AddCurriculumSourceIssues` | Pentru catalogul național de planuri-cadru predefinite (etapa 4.1.3.A–F): adaugă în `CurriculumTemplates` coloana opțională `SourceIssues` (problemele deschise ale sursei oficiale; cât timp este completată, conținutul nu poate fi confirmat sau publicat) și în `CurriculumTemplateItems` coloana opțională `TeacherGroupCode` (grupul de predare al rândului, de ex. `INV` la primar). Nu populează date |

Scripturile **doar adaugă** tabele noi; nu modifică și nu șterg tabele sau date existente. Singurele modificări
ale unor tabele existente sunt constrângerea unică `AK_Rooms_Id_InstitutionId` adăugată de `08` în `Rooms`
(`Id` este deja cheie primară, deci nu poate eșua pe datele existente) și coloana opțională `StandardItemId`
adăugată de `09` în șase tabele de structură și discipline (pornește `NULL` pe toate rândurile), precum și coloanele
adăugate de `10` în liniile și orele template-urilor. `10` completează pe rândurile existente doar coloanele noi
`ValueKind` (2 dacă orele au minim/maxim, 3 dacă au doar ore anuale, altfel 1) și `RowNumber` (liniile aceleiași
discipline pe componente diferite primesc același rând); orele, liniile și template-urile existente nu se modifică.
`11` adaugă trei coloane opționale (pornesc `NULL`) și elimină o constrângere CHECK; nu modifică date.
`12` adaugă două coloane opționale (pornesc `NULL`); nu modifică date.

## De ce există scriptul 00 (baseline)

Baza de producție a fost creată fără migrații EF, deci nu are tabela `__EFMigrationsHistory`, în care EF
ține evidența migrațiilor aplicate. Scripturile `01`–`12` se bazează pe această evidență. Scriptul `00`:

1. verifică întâi că schema existentă corespunde exact migrației `20260326075724_AddQuizSubmissions`
   (toate tabelele și coloanele, cu tipul, lungimea și nulabilitatea așteptate; cheia primară `Users.Id`)
   și că tabelele etapelor noi nu există încă. La orice diferență afișează lista diferențelor, se oprește
   și **nu modifică nimic**: trimiteți lista echipei de dezvoltare;
2. abia apoi creează `__EFMigrationsHistory` (identică cu cea creată de EF) și înregistrează cele 6 migrații.

Dacă tabela există deja și conține migrațiile de bază (de ex. o bază creată cu `dotnet ef database update`),
scriptul afișează un mesaj și nu face nimic. Tabelele sau coloanele în plus față de model nu sunt verificate.

## Proprietăți

- **Precondiții:** fără `__EFMigrationsHistory`, `01`–`12` și rollback-urile se opresc cu mesajul
  „rulați mai întâi 00_BaselineMigrationsHistory.sql”. `01` rulează doar dacă baza este la
  `20260326075724_AddQuizSubmissions`, `02` doar după `01`, `03` doar după `02`, `04` doar după `03`, `05` doar după `04`, `06` doar după `05`, `07` doar după `06`, `08` doar după `07`, `09` doar după `08`, `10` doar după `09`, `11` doar după `10`, iar `12` doar după `11`.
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
   - `NULL` (tabela nu există, cazul producției actuale) → rulați `00`, apoi `01`, `02`, `03`, `04`, `05`, `06`, `07`, `08`, `09`, `10`, `11`, `12`;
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
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 07_AddShiftsAndTimeSlots.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 08_AddStudentClassesAndGroups.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 09_AddCurriculumTemplates.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 10_AddCurriculumTemplateEditor.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 11_AddCurriculumCatalogSync.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 12_AddCurriculumSourceIssues.sql
     ```
4. Verificați că lista finală se termină cu `20261217134840_AddCurriculumSourceIssues` și că există cele 10 tipuri
   de sală, cele 6 tipuri de activitate de sistem, iar nomenclatoarele planurilor au 67 / 6 / 7 elemente:
   ```sql
   SELECT [Code], [Name], [Color] FROM [dbo].[RoomTypes] WHERE [IsSystem] = 1 ORDER BY [Id];
   ```
   ```sql
   SELECT [Code], [Name], [Abbreviation] FROM [dbo].[ActivityTypes] WHERE [IsSystem] = 1 ORDER BY [Id];
   ```
   ```sql
   SELECT (SELECT COUNT(*) FROM [dbo].[StandardNomenclatureItems]) AS [Standard],
          (SELECT COUNT(*) FROM [dbo].[CurriculumComponents]) AS [Components],
          (SELECT COUNT(*) FROM [dbo].[CurriculumAreas]) AS [Areas];
   ```
5. Publicați aplicația. Planurile-cadru predefinite (familiile din `Data/Seed/Curriculum`) se importă apoi din aplicație, de un administrator global
   (Administrare › Planuri-cadru globale › *Sincronizează planurile predefinite*); importul creează doar versiuni Draft.

Utilizatorul SQL folosit trebuie să aibă drept de creare a tabelelor (de ex. `db_ddladmin` + `db_datawriter`).

## Revenire (rollback)

În `rollback/`, de rulat **în ordine inversă** și doar după backup. Rollback-urile **șterg** tabelele noi
împreună cu datele lor; fiecare refuză să ruleze dacă o etapă ulterioară este încă aplicată:

1. `rollback/12_Rollback_AddCurriculumSourceIssues.sql` – elimină coloanele `SourceIssues` din `CurriculumTemplates` (se pierd
   problemele deschise ale surselor; după reaplicare sincronizați din nou planurile predefinite) și `TeacherGroupCode` din
   `CurriculumTemplateItems` (se pierde gruparea rândurilor pe cadrul didactic); template-urile, liniile și orele rămân.
2. `rollback/11_Rollback_AddCurriculumCatalogSync.sql` – elimină coloanele `SourceContentHash`, `ContentVerifiedAt`,
   `ContentVerifiedByUserId` (se pierd amprenta importului și confirmările conținutului; template-urile rămân), **șterge
   totalurile de referință pe arie și componentă** (de ex. subtotalurile ariilor din planurile OMEC importate) și recreează
   constrângerea `CK_CurriculumTemplateReferenceTotals_Scope`.
3. `rollback/10_Rollback_AddCurriculumTemplateEditor.sql` – șterge `CurriculumTemplateActivityHours`, `CurriculumTemplateReferenceTotals`,
   `CurriculumTemplateComponents`, `CurriculumTemplateAreas` (distribuirea pe activități, totalurile de referință, ordinea
   componentelor și ariilor din planuri), șterge celulele marcate „nu se aplică” și elimină coloanele adăugate de `10`
   (se pierd tipul valorilor, cerința și observațiile pe celule, pozițiile generice și gruparea pe rânduri; liniile și orele rămân).
4. `rollback/09_Rollback_AddCurriculumTemplates.sql` – șterge `CurriculumTemplateItemHours`, `CurriculumTemplateItems`,
   `CurriculumTemplateGrades`, `CurriculumTemplates`, `CurriculumAreas`, `CurriculumComponents`,
   `StandardNomenclatureItems` (template-urile globale și ale instituțiilor cu toate versiunile, componentele și ariile,
   identificatorii standard) și elimină coloana `StandardItemId` din cele șase tabele (se pierd asocierile cu
   identificatorii standard; rândurile rămân).
5. `rollback/08_Rollback_AddStudentClassesAndGroups.sql` – șterge `StudentGroups`, `StudentGroupSetSubjects`,
   `StudentGroupSets`, `StudentClasses` (clasele din toți anii școlari, cu sălile de bază, diriginții și legăturile
   cu anul anterior; seturile de grupe și grupele) și elimină constrângerea `AK_Rooms_Id_InstitutionId` (sălile rămân).
6. `rollback/07_Rollback_AddShiftsAndTimeSlots.sql` – șterge `ShiftGradeLevels`, `TimeSlots`, `ShiftBreaks`, `Shifts`
   (schimburile din toți anii școlari, pauzele speciale, intervalele orare standard și particularizate,
   schimbul implicit al nivelurilor).
7. `rollback/06_Rollback_AddTeachers.sql` – șterge `TeacherSubjects`, `TeacherYearSettings`, `TeacherInstitutions`,
   `Teachers` (profesorii, legăturile cu conturile, disciplinele predate, normele și limitele din toți anii;
   conturile de utilizator rămân).
8. `rollback/05_Rollback_AddSubjectsAndActivityTypes.sql` – șterge `SubjectRoomRequirements`, `SubjectActivityTypes`,
   `ActivityTypes`, `Subjects` (disciplinele, activitățile lor, compatibilitățile cu sălile și tipurile de activitate,
   inclusiv cele de sistem).
9. `rollback/04_Rollback_AddEducationStructure.sql` – șterge `Specializations`, `Profiles`, `EducationTrackCycles`,
   `EducationTracks`, `GradeLevels`, `EducationCycles`, `StudyRegimes` (structura de învățământ configurată).
10. `rollback/03_Rollback_AddBuildingsAndRooms.sql` – șterge `BuildingDistances`, `Rooms`, `Buildings`, `RoomTypes`
   (clădirile, timpii de deplasare, sălile și tipurile de sală, inclusiv cele de sistem).
11. `rollback/02_Rollback_AddSchoolYearsAndCalendar.sql` – șterge `CalendarPeriods`, `SchoolYears`.
12. `rollback/01_Rollback_AddInstitutions.sql` – șterge tabelele etapei 1.
13. `rollback/00_Rollback_BaselineMigrationsHistory.sql` – șterge doar tabela `__EFMigrationsHistory`
   (de regulă nu este nevoie; o păstrați pentru scripturile viitoare).

Pentru a anula doar etapa 4.1.3.A–F rulați numai `rollback/12_Rollback_AddCurriculumSourceIssues.sql`; pentru 4.1.3, apoi și
`rollback/11_Rollback_AddCurriculumCatalogSync.sql`; pentru 4.1.2, apoi și
`rollback/10_Rollback_AddCurriculumTemplateEditor.sql`; pentru 4.1.1, apoi și
`rollback/09_Rollback_AddCurriculumTemplates.sql`.
După rollback trebuie republicată versiunea anterioară a aplicației.

## Verificare

Scripturile au fost testate pe SQL Server 2022, în trei situații:

- **ca pe producție** (schema de la `AddQuizSubmissions`, fără `__EFMigrationsHistory`):
  - `01`–`12` și rollback-urile se opresc curat, cu mesaj, fără nicio eroare „Invalid object name”;
  - `00` urmat de `01`–`12` produce o schemă identică cu cea creată de `dotnet ef database update`
    (coloane, indecși și coloanele lor, constrângeri CHECK, chei străine și coloanele lor, rolurile,
    tipurile de sală și tipurile de activitate de sistem, identificatorii standard, componentele și ariile inserate,
    lista migrațiilor);
  - rularea repetată nu schimbă nimic; ordinea greșită (scripturi și rollback-uri) este refuzată;
  - rollback-ul complet readuce baza exact la starea inițială, iar reaplicarea funcționează;
  - EF nu mai raportează migrații în așteptare;
- **schemă diferită** (o coloană lipsă, o lungime diferită, o tabelă nouă deja existentă): `00` listează
  diferențele și nu modifică nimic;
- **bază creată cu migrații** (are deja `__EFMigrationsHistory`): `00` nu face nimic, `01`–`12` funcționează;
- **bază aflată deja la etapa 2.5** (scripturile `00`–`06` rulate): doar `07` se aplică; rollback-ul `07` și
  reaplicarea dau aceeași schemă ca EF (inclusiv indexul unic `UX_TimeSlots_Shift_Day_Lesson`, fără filtru,
  care tratează și programul standard cu `DayOfWeek` NULL), iar rularea repetată a lui `07` păstrează datele introduse;
- **bază aflată deja la etapa 3.1** (scripturile `00`–`07` rulate, cu săli și schimburi introduse): doar `08` se aplică;
  rollback-ul `08` (refuzat de rollback-ul `07` cât timp `08` este aplicat) și reaplicarea dau aceeași schemă ca EF
  (inclusiv indexul unic filtrat pe `PreviousYearClassId` și cheile străine compuse ale grupelor), iar rularea
  repetată a lui `08` păstrează clasele și grupele introduse;
- **bază aflată deja la etapa 3.2** (scripturile `00`–`08` rulate, cu o instituție, un ciclu și o disciplină):
  doar `09` se aplică; disciplina rămâne, cu `StandardItemId` `NULL`; rollback-ul `09` (refuzat de rollback-ul `08`
  cât timp `09` este aplicat) și reaplicarea dau aceeași schemă ca EF, inclusiv datele de sistem inserate;
  cheia străină refuză un identificator standard inexistent;
- **bază aflată deja la etapa 4.1.1** (scripturile `00`–`09` rulate, cu un template care are linii repetate, aceeași
  disciplină pe două componente, ore fixe, interval și doar ore anuale): doar `10` se aplică; `ValueKind` primește 1 / 2 / 3,
  liniile aceleiași discipline pe componente diferite au același `RowNumber`, linia repetată un rând nou; orele rămân
  neschimbate; rollback-ul `10` (care păstrează liniile și orele și șterge doar celulele „nu se aplică”; rollback-ul `09`
  îl refuză cât timp `10` este aplicat), rularea lui de două ori și reaplicarea dau aceeași schemă ca EF;
- **bază aflată deja la etapa 4.1.2** (scripturile `00`–`10` rulate, cu un template care are totaluri de referință pe clasă,
  pe componentă, pe arie și pe arie + componentă, amprentă și confirmare): doar `11` se aplică; rollback-ul `10` îl refuză cât
  timp `11` este aplicat; rollback-ul `11` șterge doar totalul pe arie + componentă (celelalte și template-ul rămân),
  rularea lui de două ori și reaplicarea dau aceeași schemă ca EF; `dotnet ef database update` în jos și în sus funcționează;
- **bază aflată deja la etapa 4.1.3** (scripturile `00`–`11` rulate, cu template-uri și totaluri de referință): doar `12` se
  aplică; rollback-ul `11` îl refuză cât timp `12` este aplicat; rollback-ul `12` (rulat și de două ori) și reaplicarea dau
  aceeași schemă ca EF, datele rămân; `dotnet ef migrations list` nu raportează migrații în așteptare.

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
```bash
dotnet ef migrations script AddTeachers AddShiftsAndTimeSlots --idempotent -o 07.sql
```
```bash
dotnet ef migrations script AddShiftsAndTimeSlots AddStudentClassesAndGroups --idempotent -o 08.sql
```
```bash
dotnet ef migrations script AddStudentClassesAndGroups AddCurriculumTemplates --idempotent -o 09.sql
```
```bash
dotnet ef migrations script AddCurriculumTemplates AddCurriculumTemplateEditor --idempotent -o 10.sql
```
```bash
dotnet ef migrations script AddCurriculumTemplateEditor AddCurriculumCatalogSync --idempotent -o 11.sql
```
```bash
dotnet ef migrations script AddCurriculumCatalogSync AddCurriculumSourceIssues --idempotent -o 12.sql
```
Rollback-urile se generează în sens invers (de ex. `AddShiftsAndTimeSlots AddTeachers`).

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

## Modificări aduse scripturilor existente (etapa 3.1)

Scripturile `00`–`06` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 3.1 nu există încă;
- `rollback/06_Rollback_AddTeachers.sql` refuză să ruleze cât timp etapa 3.1 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `07`.

Pe o bază unde `00`–`06` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `07`.

## Modificări aduse scripturilor existente (etapa 3.2)

Scripturile `00`–`07` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 3.2 nu există încă;
- `rollback/07_Rollback_AddShiftsAndTimeSlots.sql` refuză să ruleze cât timp etapa 3.2 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `08`.

Pe o bază unde `00`–`07` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `08`.

## Modificări aduse scripturilor existente (etapa 4.1.1)

Scripturile `00`–`08` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 4.1.1 nu există încă;
- `rollback/08_Rollback_AddStudentClassesAndGroups.sql` refuză să ruleze cât timp etapa 4.1.1 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `09`.

Pe o bază unde `00`–`08` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `09`.

## Modificări aduse scripturilor existente (etapa 4.1.2)

Scripturile `00`–`09` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql` verifică și că tabelele etapei 4.1.2 nu există încă (mesajul indică scripturile `01`–`10`);
- `rollback/09_Rollback_AddCurriculumTemplates.sql` refuză să ruleze cât timp etapa 4.1.2 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `10`.

Pe o bază unde `00`–`09` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `10`.

## Modificări aduse scripturilor existente (etapa 4.1.3)

Scripturile `00`–`10` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql`: mesajul indică scripturile `01`–`11` (etapa nu adaugă tabele noi);
- `rollback/10_Rollback_AddCurriculumTemplateEditor.sql` refuză să ruleze cât timp etapa 4.1.3 este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `11`.

Pe o bază unde `00`–`10` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `11`.

## Modificări aduse scripturilor existente (etapa 4.1.3.A–F)

Scripturile `00`–`11` nu au fost rulate pe producție, deci au fost completate (fără schimbări ale corpului EF):

- `00_BaselineMigrationsHistory.sql`: mesajul indică scripturile `01`–`12` (etapa nu adaugă tabele noi);
- `rollback/11_Rollback_AddCurriculumCatalogSync.sql` refuză să ruleze cât timp etapa 4.1.3.A–F este aplicată;
- `rollback/00_Rollback_BaselineMigrationsHistory.sql`: mesajul indică și rollback-ul `12`.

Pe o bază unde `00`–`11` au fost deja rulate (de ex. baza de dezvoltare) se rulează doar `12`.
