# ProTIC – Catalogul național de planuri-cadru predefinite (etapa 4.1.3.A–F)

Stare la 17.12.2026. Acest document ține evidența planurilor-cadru oficiale din `DocumentPortal/Data/Seed/Curriculum`:
ce este transcris, din ce surse, pentru cine se aplică și ce lipsește. Formatul fișierelor este descris în
`Data/Seed/Curriculum/README.md`. Modelul și sincronizarea sunt descrise în `ORAR-ANALYSIS.md`, §4.8.

**Regula surselor.** Se folosesc numai ordinele aprobate, din surse oficiale: edu.ro, Monitorul Oficial, Portal Legislativ
și instituțiile competente (de ex. CNCE/ROCNEE). Proiectele de ordin nu se folosesc. Când textul aprobat nu este accesibil,
nu se introduce nicio valoare. Planul rămâne în acoperire cu starea „sursă indisponibilă” și cu documentul necesar.
Un fișier transcris dintr-o formă care a fost înlocuită între timp se marchează neverificat. Astfel, se importă ca ciornă,
dar nu poate fi confirmat și nici publicat.

## 1. Inventar

| Etapa | Familie (folder) | Ordinul de bază | Fișiere | Planificate | Verificate | Neverificate | Fără sursă |
|---|---|---|---|---|---|---|---|
| A | `OMEC-4350-2025` | OMEC 4350/2025, modificat prin OMEC 4152/2026 | 4 | 4 | 0 | 4 | 0 |
| B | `OMECI-3410-2009` | OMECI 3410/2009 și modificările | 0 | 4 | 0 | 0 | 4 |
| C | `OMENCS-3590-2016` | OMENCS 3590/2016, OMEN 4828/2018, OMEN 5086/2019 | 0 | 1 | 0 | 0 | 1 |
| D | `REGIMURI-INTENSIVE-BILINGVE` | OMEC 6932/2025 (liceu, planuri noi); gimnaziu și generațiile anterioare: de identificat | 0 | 9 | 0 | 0 | 9 |
| E | `OMEN-3371-2013` | OMEN 3371/2013 și modificările | 0 | 1 | 0 | 0 | 1 |
| F | `OMEC-4350-2025-TEH-VOC` | OMEC 4350/2025, anexele 6–38, modificat prin OMEC 4152/2026 | 0 | 33 | 0 | 0 | 33 |
| F | `LICEU-TEH-VOC-ANTERIOR` | OMECI 3410/2009 (vocațional); tehnologic: de identificat | 0 | 2 | 0 | 0 | 2 |

„Planificate” înseamnă intrările de acoperire din `family.json`. Fișierele de plan sunt doar cele cu date transcrise.
Manifestele se văd în dialogul de sincronizare, în secțiunea „Baza legală și acoperirea” a fiecărei familii.

## 2. Surse legislative

| Act | Rol | Stare | Observații |
|---|---|---|---|
| OMEC nr. 4.350/20.06.2025 – planurile-cadru pentru liceu, frecvență zi | bază (A, F) | anexele 2–5 transcrise | PDF-urile de pe [edu.ro](https://www.edu.ro/OMEC_4350_2025_planuri_cadru_liceu_frecventa_zi). Amprenta SHA-256 a fiecărui PDF este în `source.sha256`. Art. 39–40 stabilesc aplicarea progresivă. |
| OMEC nr. 4.152/17.06.2026 (M. Of. nr. 565 și 565 bis din 09.07.2026) | modificare (A, F) | identificat, text neconsultat | Înlocuiește anexele nr. 1–38 ale OMEC 4350/2025 înainte de prima aplicare. Textul aprobat nu este pe edu.ro, unde este publicat doar proiectul ([node/8641](https://www.edu.ro/node/8641)), care nu se folosește. rocnee.eu a închis conexiunea din mediul de lucru. Sursele secundare menționează ore de Limba modernă 2 în X–XII. Nu s-a aplicat nimic. |
| OMECI nr. 3.410/16.03.2009 | bază (B, F vocațional) | identificat, text neconsultat | Pe edu.ro nu este textul aprobat. Copiile neoficiale nu se folosesc. Modificările ulterioare (ore, istoria Holocaustului / comunismului, CD/CDȘ) sunt de identificat. |
| OMENCS nr. 3.590/2016; OMEN nr. 4.828/2018 și 5.086/2019 | bază și modificări (C) | identificate, text neconsultat | Datele exacte se verifică în textul oficial. |
| OMEC nr. 6.932/2025 (M. Of. nr. 5 bis/2026) | bază (D, liceu) | identificat din surse secundare | Acoperă planurile pentru predarea în limbile minorităților, învățământul special și regimurile intensive/bilingve. Ce acoperă exact se verifică în textul oficial. Planurile pentru minorități nu aparțin familiei D. |
| OMEN nr. 3.371/12.03.2013 | bază (E) | identificat, text neconsultat | Modificările ulterioare sunt de identificat. |
| Planurile pentru liceul tehnologic aplicabile generațiilor anterioare | bază (F) | de identificat | Ordinele nu se completează din memorie. |
| OMEC 4662/2026 (secții germane), OMEC 3722/2026 (planuri alternative pilot) | în afara familiilor actuale | identificate | Pot crea planuri eligibile simultan cu cele standard. Validarea le semnalează doar ca avertisment. |

## 3. Aplicabilitate

| Familia | Generații / ani școlari | Observații |
|---|---|---|
| A | generațiile care intră în clasa a IX-a din 2026–2027 (`fromCohort` 2026) | 2026–2027: IX; 2027–2028: IX–X; 2028–2029: IX–XI; din 2029–2030: IX–XII |
| B | generațiile intrate în clasa a IX-a până în 2025–2026 (`toCohort` 2025) | 2026–2027: X–XII; 2027–2028: XI–XII; 2028–2029: XII; apoi istoric |
| C | gimnaziu V–VIII | aplicabilitatea se stabilește din textul ordinului și al modificărilor |
| D | separat pentru planurile noi și pentru generațiile anterioare | se refolosește planul standard (`extends`), doar regimul diferă; limba rămâne parametru (poziție generică) |
| E | primar, clasa pregătitoare (clasa 0) – IV | rândurile predate de învățător poartă grupul `INV` |
| F | ca A (planurile noi) și ca B (cele anterioare) | orele anuale de practică rămân anuale; modulele dependente de calificare rămân poziții generice; nu se generează combinații care nu apar în anexe |

Aplicația calculează situația unui template într-un an școlar: curent, tranzitoriu, viitor, istoric, în verificare sau
personalizat. Un singur plan de același regim se aplică unei clase: în 2026–2027, A pentru IX și B pentru X–XII.

## 4. Acoperire

- **A** – cele 4 planuri (MI, SN, SS, FIL) au valorile formei din 2025 și totalurile de control, luate independent din
  anexe și verificate la sincronizare. Sunt **neverificate** față de forma aprobată prin OMEC 4152/2026. Se importă ca
  ciorne, nu pot fi confirmate sau publicate și nu se aplică claselor.
- **B, C, D, E, F** – sunt implementate infrastructura, manifestul familiei și acoperirea planificată. **Nu există date.**
  Formatul acceptă de pe acum:
  - componentele TC, CD și CDȘ;
  - planurile derivate (intensiv/bilingv);
  - clasa pregătitoare;
  - orele anuale;
  - grupul de predare.

  Testele folosesc planuri fictive (TEST).

## 5. Date de verificat sau de obținut

| # | Document necesar | Pentru | Ce deblochează |
|---|---|---|---|
| 1 | Anexele nr. 2–5 în forma aprobată prin OMEC 4152/2026 (M. Of. nr. 565 bis/2026) | A | actualizarea celor 4 fișiere (`dataVersion` 3), eliminarea `verification.issues`, apoi confirmarea și publicarea |
| 2 | Anexele nr. 6–38 în forma aprobată prin OMEC 4152/2026 | F | planurile tehnologice și vocaționale noi |
| 3 | OMECI 3410/2009, anexele, și modificările ulterioare (texte oficiale) | B, F | planurile anterioare de liceu (teoretic, vocațional) |
| 4 | Ordinele pentru liceul tehnologic aplicabile generațiilor anterioare | F | planurile tehnologice anterioare |
| 5 | OMENCS 3590/2016 cu OMEN 4828/2018 și 5086/2019 (texte oficiale, date exacte) | C, D | gimnaziul V–VIII și regimurile intensive/bilingve de la gimnaziu |
| 6 | OMEC 6932/2025, anexele pentru regimurile intensiv și bilingv | D | regimurile la liceu, planurile noi |
| 7 | Ordinele pentru regimurile intensiv/bilingv ale generațiilor anterioare de liceu | D | regimurile la liceu, generațiile anterioare |
| 8 | OMEN 3371/2013 și modificările | E | primarul CP–IV |

După obținerea unui document: se transcrie fișierul în folderul familiei, se completează `references` din document
(independent de rânduri), se actualizează acoperirea în `family.json` și se sincronizează. Administratorul verifică
conținutul în editor, îl confirmă și abia apoi îl publică.
