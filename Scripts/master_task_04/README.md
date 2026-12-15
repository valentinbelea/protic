# Scripturi SQL – branch `master_task_04` (modulul Orar, etapele 1, 2.1 și 2.2)

Scripturile sunt generate din migrațiile EF Core ale proiectului (`dotnet ef migrations script --idempotent`)
și completate cu verificări de siguranță. Aplicația **nu** aplică migrații la pornire, deci baza de producție
trebuie actualizată cu aceste scripturi **înainte** de publicarea versiunii noi.

| Ordine | Script | Migrația EF | Ce face |
|---|---|---|---|
| 1 | `01_AddInstitutions.sql` | `20261214162402_AddInstitutions` | Creează `Institutions`, `InstitutionRequests`, `InstitutionRoles` (cu cele 6 roluri), `UserInstitutions`, `UserInstitutionRoles` |
| 2 | `02_AddSchoolYearsAndCalendar.sql` | `20261214165333_AddSchoolYearsAndCalendar` | Creează `SchoolYears`, `CalendarPeriods` |
| 3 | `03_AddBuildingsAndRooms.sql` | `20261215114508_AddBuildingsAndRooms` | Creează `Buildings`, `BuildingDistances`, `RoomTypes` (cu cele 10 tipuri de sală de sistem), `Rooms` |

Folderul cuprinde toate migrațiile care nu sunt încă pe producție. Scripturile `01`, `02` și
`rollback/01` sunt identice cu cele din `Scripts/master_task_03`; dacă acelea au fost deja rulate pe producție,
rulați doar `03` (precondiția lui verifică starea bazei). `rollback/02` are în plus verificarea că etapa 2.2
a fost anulată înainte.

Scripturile **doar adaugă** tabele noi; nu modifică și nu șterg tabele sau date existente.

## Proprietăți

- **Precondiții:** `01` rulează doar dacă baza este la `20260326075724_AddQuizSubmissions`, `02` doar după `01`,
  iar `03` doar după `02`.
  Altfel scriptul afișează un mesaj și nu execută nimic.
- **Idempotente:** pot fi rulate de mai multe ori; pașii deja aplicați sunt săriți.
- **Tranzacționale** (`XACT_ABORT ON`): la orice eroare nu rămâne nimic aplicat.
- Setările necesare indecșilor filtrați (`QUOTED_IDENTIFIER ON` etc.) sunt incluse în script, deci rulează corect
  și din `sqlcmd` fără opțiuni suplimentare.
- La final fiecare script afișează lista migrațiilor aplicate (`__EFMigrationsHistory`).

## Pași pe serverul de producție

1. **Backup complet** al bazei de date.
2. Verificați starea curentă (ultima linie arată de unde porniți: `20260326075724_AddQuizSubmissions` → rulați
   toate scripturile; `20261214165333_AddSchoolYearsAndCalendar` → rulați doar `03`):
   ```sql
   SELECT [MigrationId] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];
   ```
3. Rulați scripturile în ordine, pe baza aplicației:
   - **SSMS / Azure Data Studio:** deschideți fișierul, selectați baza corectă și apăsați *Execute*.
     Fișierele sunt UTF-8 (cu BOM), deci diacriticele se citesc corect.
   - **sqlcmd** (opțiunea `-b` oprește la prima eroare):
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 01_AddInstitutions.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 02_AddSchoolYearsAndCalendar.sql
     ```
     ```bash
     sqlcmd -S <server> -d <baza> -U <utilizator> -P <parola> -b -i 03_AddBuildingsAndRooms.sql
     ```
4. Verificați că lista finală se termină cu `20261215114508_AddBuildingsAndRooms` și că există cele 10 tipuri de sală de sistem:
   ```sql
   SELECT [Code], [Name], [Color] FROM [dbo].[RoomTypes] WHERE [IsSystem] = 1 ORDER BY [Id];
   ```
5. Publicați aplicația.

Utilizatorul SQL folosit trebuie să aibă drept de creare a tabelelor (de ex. `db_ddladmin` + `db_datawriter`).

## Revenire (rollback)

În `rollback/`, de rulat **în ordine inversă** și doar după backup. Rollback-urile **șterg** tabelele noi
împreună cu datele lor:

1. `rollback/03_Rollback_AddBuildingsAndRooms.sql` – șterge `BuildingDistances`, `Rooms`, `Buildings`, `RoomTypes`
   (clădirile, timpii de deplasare, sălile și tipurile de sală, inclusiv cele de sistem).
2. `rollback/02_Rollback_AddSchoolYearsAndCalendar.sql` – șterge `CalendarPeriods`, `SchoolYears` (refuză să ruleze dacă etapa 2.2 este încă aplicată).
3. `rollback/01_Rollback_AddInstitutions.sql` – șterge tabelele etapei 1 (refuză să ruleze dacă etapa 2.1 este încă aplicată).

Pentru a anula doar etapa 2.2 rulați numai `rollback/03_Rollback_AddBuildingsAndRooms.sql`.

După rollback trebuie republicată versiunea anterioară a aplicației.

## Verificare

Scripturile au fost testate pe SQL Server 2022, pe o bază adusă la `AddQuizSubmissions`:
- ordinea greșită este refuzată;
- rularea repetată nu schimbă nimic;
- schema rezultată (coloane, indecși și coloanele lor, constrângeri CHECK, chei străine și coloanele lor,
  rolurile și tipurile de sală de sistem inserate) este identică cu cea creată de `dotnet ef database update`;
- rollback-ul (complet sau doar al etapei 2.2) și reaplicarea funcționează; rollback-urile în ordine greșită sunt refuzate;
- EF nu mai raportează migrații în așteptare.

## Regenerare

Dacă migrațiile se schimbă, scripturile EF de bază se pot regenera din `DocumentPortal/DocumentPortal`:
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
dotnet ef migrations script AddBuildingsAndRooms AddSchoolYearsAndCalendar --idempotent -o 03_down.sql
```
