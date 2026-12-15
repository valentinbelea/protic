# Scripturi SQL – branch `master_task_03` (modulul Orar, etapele 1 și 2.1)

Scripturile sunt generate din migrațiile EF Core ale proiectului (`dotnet ef migrations script --idempotent`)
și completate cu verificări de siguranță. Aplicația **nu** aplică migrații la pornire, deci baza de producție
trebuie actualizată cu aceste scripturi **înainte** de publicarea versiunii noi.

| Ordine | Script | Migrația EF | Ce face |
|---|---|---|---|
| 1 | `01_AddInstitutions.sql` | `20261214162402_AddInstitutions` | Creează `Institutions`, `InstitutionRequests`, `InstitutionRoles` (cu cele 6 roluri), `UserInstitutions`, `UserInstitutionRoles` |
| 2 | `02_AddSchoolYearsAndCalendar.sql` | `20261214165333_AddSchoolYearsAndCalendar` | Creează `SchoolYears`, `CalendarPeriods` |

Scripturile **doar adaugă** tabele noi; nu modifică și nu șterg tabele sau date existente.

## Proprietăți

- **Precondiții:** `01` rulează doar dacă baza este la `20260326075724_AddQuizSubmissions`, iar `02` doar după `01`.
  Altfel scriptul afișează un mesaj și nu execută nimic.
- **Idempotente:** pot fi rulate de mai multe ori; pașii deja aplicați sunt săriți.
- **Tranzacționale** (`XACT_ABORT ON`): la orice eroare nu rămâne nimic aplicat.
- Setările necesare indecșilor filtrați (`QUOTED_IDENTIFIER ON` etc.) sunt incluse în script, deci rulează corect
  și din `sqlcmd` fără opțiuni suplimentare.
- La final fiecare script afișează lista migrațiilor aplicate (`__EFMigrationsHistory`).

## Pași pe serverul de producție

1. **Backup complet** al bazei de date.
2. Verificați starea curentă (ultima linie trebuie să fie `20260326075724_AddQuizSubmissions`):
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
4. Verificați că lista finală se termină cu `20261214165333_AddSchoolYearsAndCalendar`.
5. Publicați aplicația.

Utilizatorul SQL folosit trebuie să aibă drept de creare a tabelelor (de ex. `db_ddladmin` + `db_datawriter`).

## Revenire (rollback)

În `rollback/`, de rulat **în ordine inversă** și doar după backup. Rollback-urile **șterg** tabelele noi
împreună cu datele lor:

1. `rollback/02_Rollback_AddSchoolYearsAndCalendar.sql` – șterge `CalendarPeriods`, `SchoolYears`.
2. `rollback/01_Rollback_AddInstitutions.sql` – șterge tabelele etapei 1 (refuză să ruleze dacă etapa 2.1 este încă aplicată).

După rollback trebuie republicată versiunea anterioară a aplicației.

## Verificare

Scripturile au fost testate pe SQL Server 2022, pe o bază adusă la `AddQuizSubmissions`:
- ordinea greșită este refuzată;
- rularea repetată nu schimbă nimic;
- schema rezultată (coloane, indecși, constrângeri, chei străine, rolurile inserate) este identică
  cu cea creată de `dotnet ef database update`;
- rollback-ul și reaplicarea funcționează;
- EF nu mai raportează migrații în așteptare.

## Regenerare

Dacă migrațiile se schimbă, scripturile EF de bază se pot regenera din `DocumentPortal/DocumentPortal`:
```bash
dotnet ef migrations script AddQuizSubmissions AddInstitutions --idempotent -o 01.sql
```
```bash
dotnet ef migrations script AddInstitutions AddSchoolYearsAndCalendar --idempotent -o 02.sql
```
