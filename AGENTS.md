# AGENTS.md

Instrucțiuni pentru agenții care lucrează în acest repository.

## Scripturi SQL pentru migrațiile EF Core

Aplicația **nu** aplică migrații la pornire, iar migrațiile **nu se aplică niciodată direct pe producție**
(`dotnet ef database update` doar pe baze locale sau de test). Baza de producție se actualizează manual,
cu scripturi SQL. De aceea, **orice migrație EF nouă vine împreună cu scripturile ei SQL**, în același commit
sau în același branch.

### Unde

- Folderul `Scripts/<branch>/` din rădăcina repository-ului, unde `<branch>` este numele branch-ului
  de lucru (de ex. `Scripts/master_task_03/`).
- Un fișier pentru fiecare migrație, numerotat în ordinea rulării: `NN_<NumeMigrație>.sql`
  (de ex. `01_AddInstitutions.sql`, `02_AddSchoolYearsAndCalendar.sql`).
- Scripturile de revenire în `Scripts/<branch>/rollback/NN_Rollback_<NumeMigrație>.sql`.
- Un `README.md` în folder: ordinea scripturilor, ce face fiecare, pașii de rulare pe producție
  (backup, verificarea stării, rulare din SSMS sau `sqlcmd -b -i`, verificare) și rollback-ul.
- Folderul cuprinde toate migrațiile care nu sunt încă pe producție, de la ultima migrație aplicată acolo.

### Cum se generează

Din `DocumentPortal/DocumentPortal`, câte un script pentru fiecare migrație, față de migrația anterioară:

```bash
dotnet ef migrations script <MigrațiaAnterioară> <Migrația> --idempotent -o <fișier>.sql
```

Rollback-ul se generează în sens invers (`<Migrația> <MigrațiaAnterioară>`). Scripturile generate de EF
nu se modifică manual; peste ele se adaugă doar elementele de mai jos.

### Ce trebuie să conțină fiecare script

1. **Antet** cu comentariu în română: etapa/funcționalitatea, numele migrației EF, ce tabele creează sau
   modifică, precondiția și dacă afectează date existente. Rollback-urile poartă avertismentul
   **ATENȚIE: șterge …** cu datele pierdute.
2. **Setările de sesiune**, într-un batch separat, urmate de `GO`:
   `SET NOCOUNT ON; SET XACT_ABORT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET ANSI_PADDING ON;
   SET ANSI_WARNINGS ON; SET ARITHABORT ON; SET CONCAT_NULL_YIELDS_NULL ON; SET NUMERIC_ROUNDABORT OFF;`
   (necesare indecșilor filtrați și la rularea cu `sqlcmd` fără `-I`).
3. **Verificarea precondiției**, cu `RAISERROR` (mesaj clar în română) și `SET NOEXEC ON`, pentru ca nimic
   din script să nu se execute, în **două loturi separate prin `GO`**:
   - întâi existența tabelei: `IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL` (mesaj: rulați
     scriptul de baseline). Nu se combină cu `OR EXISTS (SELECT … FROM __EFMigrationsHistory)`: SQL Server
     evaluează și a doua condiție, iar pe o bază fără tabelă scriptul cade cu eroarea 208 „Invalid object name”;
   - apoi migrația anterioară lipsă din `__EFMigrationsHistory` (sau, la rollback, o migrație ulterioară încă aplicată).
4. **Corpul generat de EF** (idempotent, într-o tranzacție).
5. **Final:** `SET NOEXEC OFF; GO` și afișarea migrațiilor aplicate, doar dacă tabela există
   (`IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NOT NULL SELECT [MigrationId], [ProductVersion] FROM [dbo].[__EFMigrationsHistory] ORDER BY [MigrationId];`).

### Baza de producție și `__EFMigrationsHistory`

Baza de producție a fost creată fără migrații EF. Evidența migrațiilor se creează pe producție o singură dată, cu
scriptul de baseline (`00_BaselineMigrationsHistory.sql`, introdus în `Scripts/master_task_03/`). Scriptul verifică
întâi că schema existentă corespunde migrației de bază și abia apoi creează tabela și înregistrează migrațiile.
Cât timp baseline-ul nu a fost rulat pe producție, folderul fiecărui branch include și scriptul de baseline,
ca prim script.

Fișierele se salvează în **UTF-8 cu BOM** (diacriticele se afișează corect în SSMS), cu terminații de linie CRLF.

### Verificare obligatorie înainte de commit

Pe un SQL Server local sau de test (niciodată pe producție), pe o bază adusă la starea producției
(schema ultimei migrații aplicate pe producție; **fără** `__EFMigrationsHistory` cât timp baseline-ul
nu a fost rulat acolo), precum și pe o bază creată cu `dotnet ef database update`:

- fără `__EFMigrationsHistory`, scripturile se opresc curat, cu mesaj, fără eroarea 208 „Invalid object name”;

- rularea în ordine greșită este refuzată;
- fiecare script rulează fără erori cu `sqlcmd -b` **fără** opțiunea `-I`;
- rularea repetată nu schimbă nimic (idempotență);
- schema rezultată (coloane, indecși, constrângeri, chei străine, date inserate) este identică cu cea
  creată de `dotnet ef database update` pe o bază separată;
- rollback-ul și reaplicarea funcționează;
- `dotnet ef migrations list` pe baza rezultată nu raportează migrații în așteptare.

### Interdicții

- Nu se rulează niciun script și nicio migrație pe serverul de producție.
- Scripturile nu conțin șiruri de conexiune, parole sau alte date de acces.
- Scripturile unei migrații deja livrate pe producție nu se modifică; corecturile se fac printr-o migrație
  nouă, cu scripturile ei.
