# ZDoomWiki2MD

CLI in C# / .NET 11 che converte il dump XML MediaWiki della ZDoom Wiki (ZDoom, GZDoom, UZDoom) in file Markdown pensati per LLM e server MCP. L'output deve essere fedele, facile da cercare e identico a parità di input.

## Input

`zdoom_wiki/zdoom-wiki.xml`: 489 MB, 8 milioni di righe, sola lettura. Non aprirlo per intero: usa `grep`, `head` o uno script in streaming.

Dati misurati sul dump del 28/12/2026 (MediaWiki 1.43, export 0.11):

- 6.860 pagine e 49.552 revisioni: il dump contiene **tutta la cronologia**. Le ultime revisioni sono circa 10 MB di testo su 257.
- Namespace 0: 4.241 pagine effettive e 753 redirect. Mediana 900 caratteri, massimo 96.000.
- Le revisioni sono in ordine cronologico in ogni pagina. Scegli comunque l'ultima per `timestamp`, poi per `id`.
- L'elemento XML `<redirect title="...">` indica i redirect. Alcuni sono doppi: risolvi la catena con protezione dai cicli.

## Comandi

Il codice non esiste ancora. Struttura prevista: `src/ZDoomWiki2MD/`, `tests/ZDoomWiki2MD.Tests/`, output in `output/`.

```powershell
dotnet build
dotnet test
dotnet run --project src/ZDoomWiki2MD -- zdoom_wiki/zdoom-wiki.xml output
```

SDK verificato: 11.0.101. Native AOT è fuori ambito per ora: non attivare `PublishAot`.

## Aggiornamento incrementale

Il dump viene riscaricato periodicamente (circa ogni settimana). Le pagine non modificate rispetto all'esecuzione precedente si **saltano del tutto**: nessun parsing del wikitext, nessuna conversione, nessuna scrittura.

1. Per ogni pagina si considera solo l'ultima revisione.
2. `output/manifest.json` conserva la versione del convertitore e, per ogni pagina, id, titolo, percorso, id della revisione e impronta delle dipendenze.
3. Una pagina si salta se tutti questi dati coincidono e il file `.md` esiste ancora.
4. Le dipendenze sono ciò che cambia l'output senza una nuova revisione della pagina: template e pagine inclusi (anche indirettamente), alias, destinazione dei link interni, `type` calcolato. Se ne cambia una, si riconvertono solo le pagine coinvolte.
5. Se cambia la versione del convertitore, si riconverte tutto. Incrementala a ogni modifica che altera l'output.
6. Una pagina riconvertita si scrive solo se i byte sono diversi. Lo stesso vale per indici e manifest.
7. I file di pagine eliminate o rinominate si cancellano solo se presenti nel manifest precedente. Il manifest si aggiorna per ultimo, con scrittura atomica.
8. Output deterministico: niente data di generazione nei file, ordinamenti ordinali, UTF-8 senza BOM, newline `\n`, `CultureInfo.InvariantCulture`.
9. A fine esecuzione stampa i conteggi: saltate, riconvertite, scritte, cancellate.

L'XML va comunque letto tutto in streaming, perché è un unico file. Le sezioni uguali in pagine diverse restano (sono circa 90): ogni file deve essere comprensibile da solo.

## Cosa esportare

- Namespace 0 (pagine) e 3000 (Raze).
- Namespace 14 (Category): solo per costruire gli indici.
- Namespace 10 (Template): solo per la conversione, mai come output.
- Tutti gli altri (Talk, User, File, MediaWiki, ZDoom...): esclusi.
- Redirect: nessun file. Diventano `aliases` della pagina di destinazione e servono a risolvere i link.

## Classificazione (`type`)

Mod, WAD e progetti della community si esportano come tutto il resto, ma sono marcati e separati in `output/projects/`, così si possono ignorare nelle ricerche.

- `project`: solo con un segnale esplicito, cioè il template `{{wad}}` oppure una categoria uguale a `ZDoom projects` o sua discendente nell'albero delle categorie (per esempio `Abandoned ZDoom Projects`, `WADs In Progress`). Sono circa 300 pagine.
- `article`: tutte le altre. Non significa "documentazione tecnica certa": alcune mod non hanno alcun segnale (per esempio `HELLDOOM`, `Ninja Duel`).
- Non dedurre il tipo dal titolo o dal testo, e non escludere mai una pagina in base a `type`.

## Formato di output

Obiettivo: un LLM trova la pagina al primo tentativo e legge solo testo utile. I file devono funzionare con il solo accesso al filesystem (glob, grep, lettura). Strumenti come jDocMunch sono facoltativi e indicizzano per titoli: per questo la gerarchia dei titoli deve essere corretta.

### Percorsi

- `output/wiki/` per `type: article`, `output/projects/` per `type: project`. In `output/`: `index.md`, `index.json`, `manifest.json`.
- Il nome deriva dal titolo, con `_` al posto degli spazi: `A BFGSpray` → `wiki/A_BFGSpray.md`.
- Un prefisso seguito da `:` senza spazio diventa una cartella: `Classes:DoomImp` → `wiki/Classes/DoomImp.md`. Vale per `Classes`, `Structs`, `CVARs`, `CCMDs`, `Raze`. Con lo spazio (`Star Wars: Chibi Rebellion`) resta parte del nome.
- Gli altri caratteri vietati su Windows, `/` compreso, diventano `_`. Più `_` consecutivi si riducono a uno; `_` e `.` iniziali e finali si tolgono.
- In caso di collisione, il nome pulito va alla pagina con id minore; le altre aggiungono `~id`. Sul dump attuale succede solo alle tre coppie elencate nelle insidie.

### Front matter

Campi in quest'ordine: `title`, `type`, `description`, `aliases`, `categories`, `source`, `revision`, `updated`. I campi vuoti si omettono.

- `title`: usa `DISPLAYTITLE` (anche quello prodotto da `codepointer`) solo se equivale al titolo della pagina a meno di spazi, `_` e maiuscole. Cinque pagine ne hanno uno copiato da un'altra funzione, per esempio `A TeloSpawnC`: lì si usa il titolo della pagina.
- `aliases`: titoli dei redirect e titolo originale, se diverso da `title`.
- `description`: la prima frase descrittiva del testo, senza markup, al massimo 200 caratteri. Si estrae, non si inventa. Se manca, si omette.

### Corpo

- Un solo `# title`, poi `##` e successivi senza salti di livello. Alcune pagine usano `=` come titolo o saltano livelli: vanno normalizzati.
- Firma di funzioni e metodi in un blocco di codice subito dopo il titolo, ma solo se riconosciuta con certezza. Altrimenti resta testo normale.
- Parametri: nome, tipo e descrizione nella stessa voce di elenco, così un grep restituisce tutto. In origine sono su due righe (`*{{c|tipo nome}}` e poi `: descrizione`).
- Nomi di funzioni, classi, flag, proprietà e CVAR in `codice inline`, scritti esattamente come nel sorgente e senza escape: devono essere trovabili con grep.
- Un paragrafo o una voce di elenco per riga, senza a capo artificiali. Una sola riga vuota tra i blocchi.
- Tabelle senza spazi di allineamento. Niente HTML residuo; entità HTML decodificate.
- Link solo alla prima occorrenza di ogni destinazione nella pagina, poi solo il nome. Percorsi relativi al file, ancore comprese. Se la destinazione non esiste, resta il testo.
- Codice: contenuto, indentazione e commenti invariati, sempre con fence.
- Infobox (`actor`, `wad`) in elenchi compatti `chiave: valore`, senza campi vuoti.
- Avvisi ripetuti ridotti a una riga. Esempio per `ZScriptDefinitionNote`: `> Built-in definition, reference only: do not redefine.`, seguito dal link al sorgente se presente.
- Rimuovi ciò che serve solo alla grafica (icone, colori, `__NOTOC__`, float), gli avvisi di manutenzione (`stub`, `cleanup`, `noexamples`) e le sezioni rimaste vuote.
- Conserva ciò che ha significato: deprecazioni, versioni, port supportato, avvertenze, didascalie delle immagini, link esterni.
- Il testo resta in inglese. Non riassumere e non riscrivere: si ottimizza la forma, mai il contenuto.

### Esempio di riferimento

`wiki/A_BFGSpray.md`, abbreviato dove c'è `...`:

````markdown
---
title: A_BFGSpray
type: article
description: Performs the secondary, "tracer" attack of the BFG9000.
aliases: [A BFGSpray]
categories: [...]
source: https://zdoom.org/wiki/A_BFGSpray
revision: 53658
updated: 2024-11-11
---
# A_BFGSpray

Class: [`Actor`](Classes/Actor.md)

```zscript
void A_BFGSpray(class<Actor> spraytype = "BFGExtra", int numrays = 40, int damagecnt = 15, double ang = 90, double distance = 16*64, double vrange = 32, int defdamage = 0, int flags = 0)
```

## Usage

Performs the secondary, "tracer" attack of the [`BFG9000`](Classes/BFG9000.md). ...

### Parameters

- `class<Actor> spraytype`: The actor to spawn at the position of each shootable actor that is hit. Default is [`"BFGExtra"`](Classes/BFGExtra.md).
- `int numrays`: Spawns this many of the specified actor across an angle of 90 degrees with the target in the center. ...
- `int flags`: Flags that modify the function's behavior. Multiple flags can be combined with `|`:
  - `BFGF_MISSILEORIGIN`: If set, the tracers are emitted from the projectile rather than the shooter.
````

### Indici

- `index.md`: una riga per pagina, ordinata per percorso: `- [title](percorso) | type | categorie | alias | description`. Deve bastare un grep; con oltre 4.000 righe non è pensato per essere letto intero, e la prima riga del file lo dice.
- `index.json`: gli stessi dati, per programmi e server MCP.
- I contenuti sono sotto GFDL 1.2+: `source` in ogni pagina e nota di licenza in testa a `index.md`.

## Insidie del wikitext

- **Codice con spazio iniziale**: oltre 2.000 pagine hanno righe che iniziano con uno spazio. Le righe consecutive formano un unico blocco. Al loro interno link e template vanno ridotti a testo: `{{Property|Health}} 60;` diventa `Health 60;`.
- **Linguaggi**: `lang="csharp"` e `cs` indicano quasi sempre ZScript, non C#. Usa il fence `zscript`; riconosci anche DECORATE e ACS dal contesto, e nel dubbio lascia il fence senza linguaggio.
- **Falsi tag HTML**: `<actor>`, `<value>`, `<string>` e simili sono segnaposto di sintassi, non HTML. Usa una whitelist di tag HTML noti ed esegui l'escape del resto.
- **Testo letterale**: isola `nowiki`, `pre`, `syntaxhighlight` e `source` prima di ogni altra trasformazione.
- **Template**: circa 1.160 nomi distinti, annidabili. Serve un parser con pila, non regex. Gestisci a mano i più usati (`class`, `c`, `property`, `LE`, `flag`, `actor`, `cvar`, `const`, `function`, `codepointer`, `note`) e per gli altri usa un'espansione generica. Registra quelli non gestiti, non scartarli in silenzio.
- **Categorie nei template**: 29 template assegnano categorie (per esempio `codepointer`, `actor`, `special`). Leggere solo `[[Category:...]]` nella pagina ne perde molte.
- **Transclusioni**: `{{:Pagina}}` include un'altra pagina (circa 210 usi). Rispetta `noinclude`, `includeonly` e `onlyinclude`.
- **Titoli**: solo la prima lettera non distingue maiuscole e minuscole; `_` equivale a spazio.
- **Nomi file su Windows**: circa 1.500 titoli contengono caratteri vietati, soprattutto `Classes:Nome`. Tre coppie differiscono solo per le maiuscole (`SHADERS`/`Shaders`, `Getaspectratio`/`GetAspectRatio`, `A RemoveForcefield`/`A RemoveForceField`). La mappa titolo → percorso deve essere unica, deterministica e insensibile alle maiuscole.
- **Tabelle**: circa 250 pagine. Usa tabelle Markdown se semplici, altrimenti elenchi. Non perdere celle con `rowspan` o `colspan`.

## Codice

- Leggi l'XML in streaming con `XmlReader`. Mai `XDocument` o `XmlDocument` sull'intero file, e non tenere in memoria le revisioni superate.
- Due passate logiche: prima raccogli ultime revisioni, template, redirect e mappa dei percorsi; poi confronta con il manifest e converti solo le pagine cambiate. La conversione può essere parallela, la scrittura degli indici resta ordinata.
- JSON con source generator e `[GeneratedRegex]` per le regex. Evita la reflection quando non serve.
- `Nullable` attivo e warning trattati come errori. Preferisci la BCL: ogni pacchetto NuGet va motivato.

## Verifica

- Test unitari con frammenti reali e brevi del dump, uno per ogni insidia elencata sopra. I test non devono richiedere l'XML completo.
- Dopo modifiche al convertitore, esegui il dump completo due volte: la seconda deve riportare 0 pagine riconvertite e 0 file scritti.
- Testa l'incrementale con due piccoli dump: pagina invariata, modificata, nuova, eliminata, rinominata, e template modificato.
- Controlla nell'output residui di `{{`, `[[`, `{|` e `'''` fuori dai blocchi di codice, HTML residuo, salti di livello nei titoli e link rotti.
- Prova di reperibilità: `A_BFGSpray`, `DoomImp`, `Actor_flags` e `GetAspectRatio` si trovano cercando il solo nome del file, e un grep del nome su `index.md` restituisce la riga giusta.
- Confronta a occhio pagine rappresentative: `A BFGSpray` (deve corrispondere all'esempio di riferimento), `Classes:DoomImp`, `Actor flags`, `CVARs:Configuration`, `ZScript virtual functions`.

## Lavoro con i sub-agenti

L'utente ha autorizzato i sub-agenti con modelli minori, usati come junior. L'agente principale progetta, integra e ricontrolla tutto.

| Fase | Compito | Chi | Dipende da |
|---|---|---|---|
| 1 | Struttura della soluzione, tipi condivisi e interfacce tra i moduli | Agente principale | - |
| 2 | Raccolta di frammenti reali dal dump per i test, uno per insidia | Junior, `haiku` | 1 |
| 2 | Lettura XML in streaming, redirect, mappa titolo → percorso | Junior, `sonnet` | 1 |
| 2 | Manifest, aggiornamento incrementale, scrittura dei file, indici | Junior, `sonnet` | 1 |
| 2 | Parser del wikitext, espansione dei template, resa in Markdown | Agente principale | 1 |
| 3 | Tabelle e infobox (`actor`, `wad`) | Junior, `sonnet` | parser |
| 4 | Integrazione, dump completo, controlli della sezione "Verifica" | Agente principale | tutto |

Regole:

- I compiti della stessa fase partono in parallelo, ma solo dopo il commit della fase 1. Ogni junior modifica soltanto i file che gli sono assegnati: se deve cambiare un'interfaccia condivisa, si ferma e lo segnala.
- Ogni incarico indica obiettivo, file assegnati, sezioni di questo documento da rispettare, test richiesti e criterio di completamento. Il junior non vede la conversazione.
- I junior scrivono i test del proprio modulo, non fanno commit e non avviano altri agenti.
- L'agente principale legge tutto il codice consegnato ed esegue di persona build e test: il resoconto del junior non basta. Le correzioni piccole le fa direttamente, quelle grandi le rimanda allo stesso junior.
- Un commit locale per ogni fase completata, con build e test verdi. Nessun push senza richiesta dell'utente.

Stato: nessuna fase iniziata. Aggiorna questa riga a ogni fase completata. La fase 1 parte solo quando l'utente dà il via.
