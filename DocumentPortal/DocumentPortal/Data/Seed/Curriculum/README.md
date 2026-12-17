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

**Catalogul oficial nu este populat în această etapă.** Sursa viitoare sunt anexele 2–5 ale OMEC 4350/2025, publicate
pe edu.ro. Transcrierea lor este o cerință separată: nu se introduc valori aproximative sau inventate.
Setul fictiv folosit de teste este `DocumentPortal.Tests/TestData/curriculum-test-catalog.json`.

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
