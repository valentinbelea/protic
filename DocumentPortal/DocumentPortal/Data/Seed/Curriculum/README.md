# Popularea catalogului global de planuri-cadru

Catalogul global (Administrare › Planuri-cadru globale) se poate popula idempotent dintr-un fișier JSON, cu
`ICurriculumCatalogImporter`, rulat de un operator:

```bash
dotnet DocumentPortal.dll --import-curriculum <fișier.json>
```

Aplicația importă fișierul și se oprește, fără să pornească serverul web. Codul de ieșire este 0 dacă nu sunt
conflicte sau definiții nevalide, altfel 1. Se rulează mai întâi pe o bază de test, niciodată direct pe producție
fără verificare.

## Reguli

- Cheia unei versiuni este `(code, version)`, pentru template-urile globale.
  - O versiune inexistentă **se creează**: `PreviousVersionId` = versiunea anterioară a familiei, dacă există și nu are deja o succesoare.
    Se publică dacă `publish` este `true` și versiunea este completă.
  - O versiune **Draft** se înlocuiește cu definiția.
  - O versiune **publicată sau arhivată nu se modifică niciodată**: rezultatul este `Unchanged` dacă se potrivește cu
    definiția, `Conflict` altfel. O corectură se face printr-o versiune nouă.
- Fiecare template se importă în propria tranzacție, iar rularea repetată nu schimbă nimic.
- Toate codurile (ciclu, filieră, profil, specializare, regim, formă, limbă, disciplină, componentă, arie, tip de activitate)
  trebuie să existe în nomenclatorul standard sau în tipurile de sistem. Un cod necunoscut face definiția nevalidă.
- Ierarhia se deduce din specializare (specializare → profil → filieră).
- Orele nu se împart pe teorie și laborator. `activity` se completează doar dacă documentul sursă o precizează.

## Seturi de date

| `dataset` | Conținut | Restricții |
|---|---|---|
| `test` | **Exclusiv date fictive**, pentru teste și demonstrații | coduri `TEST-…`; niciodată oficiale; refuzat în mediul Production |
| `official` | Planuri-cadru transcrise din documentele oficiale | `isOfficial` cere documentul sursă (denumire și număr sau dată); valorile trebuie verificate cu documentul |

Setul fictiv folosit de teste este `DocumentPortal.Tests/TestData/curriculum-test-catalog.json`.
Planurile-cadru oficiale nu se importă cu acest instrument, ci cu sincronizarea descrisă mai jos.

## Format

```jsonc
{
  "dataset": "test",                 // "test" sau "official"
  "templates": [
    {
      "code": "TEST-DEMO",           // identitatea familiei
      "version": 1,
      "name": "…",
      "description": null,
      "cycle": "LIC",                // obligatoriu
      "track": "TEO", "profile": "REAL", "specialization": "MI",   // opționale; lipsă = oricare
      "regime": "NORMAL",            // implicit NORMAL
      "form": "ZI",                  // implicit ZI
      "language": null,              // opțională; lipsă = oricare
      "entryGrade": 9,
      "grades": [9, 10, 11, 12],
      "applicableFromCohort": 2026,  // generații: anul intrării în clasa de intrare
      "applicableToCohort": null,
      "effectiveFrom": null,         // valabilitate calendaristică: anul de început al anului școlar
      "effectiveTo": null,
      "source": { "name": "…", "number": "…", "date": "2025-01-31", "annex": "…", "url": "https://…" },
      "notes": null,
      "isOfficial": false,
      "publish": true,
      "items": [
        {
          "area": "MSN", "component": "TC",
          "subject": "MATE",         // cod standard de disciplină, sau…
          "label": null,             // …o etichetă pentru un rând fără disciplină (de ex. „Limba modernă 1”)
          "activity": null,          // tip de activitate de sistem, doar dacă documentul îl precizează
          "requirement": "Mandatory",// sau "Optional"
          "order": 10,
          "notes": null,
          "hours": { "9": { "weekly": 4 }, "10": { "weekly": 3.5, "min": 3, "max": 4, "annual": 120 } }
        }
      ]
    }
  ]
}
```

# Planurile-cadru predefinite (OMEC 4350/2025, anexele 2–5)

Folderul `OMEC-4350-2025/` conține transcrierea planurilor-cadru pentru liceu, filiera teoretică, frecvență zi,
aprobate prin OMEC nr. 4.350/20.06.2025 (pagina oficială: <https://www.edu.ro/OMEC_4350_2025_planuri_cadru_liceu_frecventa_zi>):

| Fișier | Anexa | Cod template |
|---|---|---|
| `Annex-02-Mathematics-Informatics.json` | Anexa nr. 2 | `RO-LIC-TEO-REAL-MI-4350-2025` |
| `Annex-03-Natural-Sciences.json` | Anexa nr. 3 | `RO-LIC-TEO-REAL-SN-4350-2025` |
| `Annex-04-Social-Sciences.json` | Anexa nr. 4 | `RO-LIC-TEO-UMAN-SS-4350-2025` |
| `Annex-05-Philology.json` | Anexa nr. 5 | `RO-LIC-TEO-UMAN-FIL-4350-2025` |

Toate sunt template-uri globale (fără instituție), clasa de intrare a IX-a, clasele IX–XII, forma ZI, regimul NORMAL,
aplicabile generațiilor care intră în clasa a IX-a începând cu 2026 (art. 39–40 din ordin: 2026–2027 clasa a IX-a,
2027–2028 IX–X, 2028–2029 IX–XI, 2029–2030 IX–XII). Valorile sunt transcrise din PDF-urile oficiale (amprenta SHA-256
a fiecărui PDF este în `source.sha256`).

**Stare (17.12.2026): neverificate.** OMEC nr. 4.152/17.06.2026 (M. Of. nr. 565 și 565 bis din 09.07.2026) înlocuiește
anexele nr. 1–38 ale ordinului înainte de prima aplicare. Textul aprobat nu este publicat pe edu.ro (acolo este doar
proiectul, care nu se folosește), iar rocnee.eu nu a fost accesibil. Fișierele păstrează forma din 2025, cu
`verification.status` = `unverified` și problema descrisă: se importă ca ciorne, dar conținutul lor nu poate fi confirmat
și nu pot fi publicate până când nu sunt actualizate după anexele aprobate prin OMEC 4152/2026.

# Familii de planuri (etapa 4.1.3.A–F)

Fiecare subfolder este o **familie** (un ordin sau un grup de ordine), cu un fișier `family.json`
(`"format": "protic-curriculum-family"`): denumirea, etapa, aplicabilitatea, baza legală (`legalBasis`: ordinul de bază,
modificările, prevederile tranzitorii, fiecare cu starea `transcribed` / `identified` / `to-identify`) și acoperirea
(`coverage`: planurile prevăzute, cu starea `verified` / `unverified` / `missing-source` și documentul lipsă).
Manifestul este doar informativ; template-urile sunt celelalte fișiere din folder. Inventarul, sursele și ce lipsește
sunt în `docs/ORAR-CURRICULUM-CATALOG.md`. Nu se adaugă planuri fără textul oficial aprobat.

## Sincronizarea

Fișierele sunt copiate la build și la publicare (`DocumentPortal.csproj`); aplicația nu descarcă nimic și nu importă
nimic la pornire. Sincronizarea se face din **Administrare › Planuri-cadru globale › Sincronizează planurile predefinite**
(doar administratorul global), cu `ICurriculumTemplateSeedService`:

1. **Analiza** (fără scrieri) compară fiecare fișier cu catalogul, după cod și o amprentă SHA-256 a conținutului
   (calculată la fel din fișier și din baza de date, pe coduri, fără id-uri): *Nou*, *Există deja*, *Versiune nouă disponibilă*,
   *Conținut modificat*, *Date incomplete*, *Eroare de validare*.
2. **Aplicarea**, pentru planurile selectate, câte unul, fiecare în propria tranzacție:
   - planul lipsă se creează ca **ciornă v1**;
   - o versiune publicată sau arhivată **nu se modifică niciodată**: conținutul schimbat devine o ciornă nouă (vN+1),
     legată de versiunea anterioară;
   - o ciornă importată și needitată se actualizează; una editată după import nu se atinge;
   - copiile instituțiilor nu se modifică niciodată;
   - disciplinele standard lipsă din nomenclator se adaugă (cod și denumire din `standardSubjects`).
   Rularea repetată nu schimbă nimic.
3. **Verificarea**: pe pagina template-ului importat, administratorul deschide documentul oficial, verifică în editor
   conținutul și totalurile și confirmă conținutul. Abia apoi poate „Marca oficial și publica” (într-un singur pas).
   Nimic nu se publică sau nu se marchează oficial automat; orice editare a ciornei retrage confirmarea.
   După publicare, planul apare în Catalogul național.

## Formatul (`"format": "protic-curriculum-template"`, `formatVersion` 1)

- `code`, `name`, `description`, `templateVersion` (versiunea din catalog), `dataVersion` (revizia transcrierii),
  `completeness` (`complete`; altă valoare blochează aplicarea).
- `verification` (opțional): `status` `verified` sau `unverified`, cu `issues` (problemele deschise ale sursei: ce lipsește
  și documentul necesar). Un plan neverificat se importă ca ciornă, cu problemele salvate în `SourceIssues`; conținutul nu
  poate fi confirmat și nici publicat până la o nouă sincronizare cu fișierul corectat. Lipsa blocului înseamnă verificat.
- `source`: denumirea, numărul și data ordinului, anexa, titlul, URL-ul PDF-ului și al paginii, SHA-256, numărul de pagini,
  documentele conexe, data preluării și modificările oficiale verificate.
- `classification` (ciclu, filieră, profil, specializare, formă, regim) și `applicability` (clasa de intrare, prima generație, temeiul).
- `grades`, `components` (`TC`, `CS`, `CDEOS`), `areas` (în ordinea din anexă), `standardSubjects`.
- `rows`, în ordinea din anexă: `area`, `subject` (cod standard) sau `position` + `label` (rânduri fără disciplină concretă),
  `notes`, `hours[componentă][clasă]` = număr (`0.5`), interval (`"1-3"`), `"-"` (nu se aplică) sau `{"annual": n}`
  (ore anuale, de ex. instruire practică, stagii: nu se transformă niciodată în ore săptămânale și nu intră în totalurile
  săptămânale), `cellNotes` opționale, `teacherGroup` opțional (de ex. `INV`: disciplinele predate de învățătorul clasei).
- `references`: totalul pe clasă, totalurile pe componentă și subtotalurile ariilor pe componentă, așa cum apar în anexă.
- `notes` (notele anexei) și `optionalExamples` (exemplele de opționale, doar ca text).
- **Plan derivat** (regimuri intensive și bilingve, variante): `extends` (`code` al planului de bază, opțional
  `templateVersion`) și `changes` (`removeRows`: referințe la rânduri prin `area`/`subject`/`position`/`label`; `rows`:
  rânduri noi sau ore care înlocuiesc orele rândului existent, pe componentă și clasă, cu `after` pentru poziție).
  La sincronizare planul se **materializează**: rezultă o matrice completă și independentă (o modificare ulterioară a
  bazei nu schimbă versiunile deja importate). Clasificarea și aplicabilitatea lipsă se preiau din bază (de regulă se dă
  doar regimul); clasele, componentele și ariile la fel; **totalurile de referință nu se moștenesc** – fiecare plan derivat
  are totalurile din documentul lui. Limba (intensiv/bilingv) nu se fixează în plan: rămâne poziție generică.
  Regimul bilingv nu se confundă cu predarea în limbile minorităților naționale.
- **Clasa pregătitoare** este clasa 0 a ciclului primar.

## Decizii de reprezentare

- **„-”** din anexă devine o celulă „nu se aplică”, nu 0.
- **Subtotalurile ariilor** nu sunt rânduri: devin totaluri de referință pe arie și componentă, verificate de editor
  (nu se adună de două ori în totalul clasei).
- **CS flexibil** și **plaja CDEOȘ** sunt rânduri de buget (`position` `BUG`, fără arie), nu discipline; categoriile de
  opționale CDEOȘ și limitele lor sunt în observațiile celulelor.
- **Limba modernă 1/2** rămân rânduri generice (`LM1`, `LM2`), fără a fixa limba.
- **Informatică**, **TIC** și **Informatică și TIC** sunt discipline distincte. Orele nu se împart pe teorie și laborator.
- „Disciplină socio-umană” și „Discipline din domeniul arte” sunt concretizate conform Anexei nr. 1, Tabelul nr. 4
  (Logică, Psihologie, Sociologie, Filosofie, Economie…; Educație muzicală/vizuală/teatrală), cu nota de proveniență pe rând.
- În clasa a XI-a, anexa enumeră „Educație teatrală” de două ori (0,5 + 0,5): se reprezintă un singur rând cu 1 oră, cu notă.

O corectură a transcrierii se face în fișier, mărind `dataVersion`. La sincronizare, dacă versiunea din catalog este
publicată, se propune o ciornă nouă (vN+1); dacă este o ciornă needitată, ea se actualizează.
