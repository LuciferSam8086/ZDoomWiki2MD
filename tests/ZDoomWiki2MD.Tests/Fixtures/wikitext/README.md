# Wikitext fixtures

Ogni file è una copia esatta e contigua del wikitext della revisione indicata (estratta dal dump, senza modifiche). Sono usati dai test unitari del convertitore.

| file | page title | revision id | pitfall it shows | what is tricky about it |
|---|---|---|---|---|
| leading-space-code-links-blank-lines.txt | ACS | 42833 | Codice con spazio iniziale: link, template e righe vuote | Blocco indentato con `[[Delay]]` e `{{SType|Open}}`, più una riga composta solo da spazi (riga 12). |
| leading-space-code-templates.txt | ThrustThingZ | 52807 | Codice con spazio iniziale: template | `{{Class|Health}}` e `{{Property|...}}` dentro il codice indentato, da ridurre a testo; riga vuota a spazi alla fine. |
| syntaxhighlight-csharp-decaldef.txt | DECALDEF | 55790 | Linguaggi: `lang="csharp"` | Il tag dice C#, ma il contenuto è DECALDEF/ZScript-like. |
| syntaxhighlight-csharp-powerghost.txt | Classes:PowerGhost | 53734 | Linguaggi: `lang="csharp"` | Definizione ZScript (`class ... : PowerInvisibility`) sotto un tag C#. |
| syntaxhighlight-cs-sprite.txt | Sprite | 55367 | Linguaggi: `lang="cs"` | Sintassi TEXTURES dentro un tag `cs`. |
| syntaxhighlight-c-loadacs.txt | LOADACS | 54117 | Linguaggi: altro linguaggio (`lang="c"`) | Il contenuto è ACS (`script ... ENTER`) con tag `c`; nel dump non esiste un `<syntaxhighlight>` senza `lang` in ns 0. |
| fake-html-prose-value.txt | TEXTURES | 54519 | Falsi tag HTML in prosa | `<value>`, `<horz>`, `<vert>` sono segnaposto in un elenco, non HTML. |
| fake-html-code-pointer.txt | Actor flags | 55792 | Falsi tag HTML dentro `<code>` | Un vero `<code>` che contiene `<pointer>` e `<true/false>` come segnaposto. |
| nowiki-acs-execute-always.txt | ACS ExecuteAlways | 42554 | Testo letterale: `nowiki` | `<nowiki>[</nowiki>` e `<nowiki>]</nowiki>` dentro codice; `{{const|true}}` fuori da nowiki va convertito. |
| pre-scope.txt | Scope | 40398 | Testo letterale: `pre` | Blocco `<pre>` con codice ACS e commenti `//` che non devono essere trasformati. |
| source-zwadconv.txt | ZWADCONV | 30696 | Testo letterale: `<tt>` e segnaposto `<source.wad>` | Nel dump non esiste un tag `<source>` reale in ns 0 (vedi `source-tag-nowiki-acc.txt`); qui `<source.wad>` è solo testo dentro `<tt>`. |
| source-tag-nowiki-acc.txt | ACC | 50875 | Testo letterale: `<source file>` dentro `nowiki` | L'unica occorrenza di `<source ...>` in ns 0 sta dentro `<nowiki>`, quindi è testo. |
| nested-templates-acs-actor-properties.txt | ACS actor properties | 52946 | Template annidati | `{{c|APROP_{{Property|ActiveSound}}}}` e `{{#if:{{{1|}}}||...}}` (funzione parser) con parametro annidato. |
| category-codepointer-a-fastchase.txt | A FastChase | 37740 | Template che assegnano categorie: `codepointer` | La categoria "Monster AI" non compare nel wikitext della pagina ma nel template. |
| infobox-actor-powerghost.txt | Classes:PowerGhost | 53734 | Template che assegnano categorie: `actor`; infobox actor | Infobox `{{actor|...}}` multilinea, con `{{: Powerup definition}}` e categorie implicite. |
| category-special-line-mirror.txt | Line Mirror | 49602 | Template che assegnano categorie: `Special` | `{{Special|182|...}}` con argomenti posizionali e categoria implicita. |
| transclusion-getactorproperty.txt | GetActorProperty | 36601 | Transclusioni `{{:Pagina}}` | `{{:ACS actor properties|nostring}}` con argomento; il sorgente incluso (con `<onlyinclude>`) è nelle righe 3-16 di ACS actor properties, cioè `table-pipe-templates-acs-actor-properties.txt`. |
| transclusion-onlyinclude-source-weaponpiece.txt | WeaponPiece properties | 28643 | Transclusioni: `onlyinclude` | Solo il blocco `<onlyinclude>` viene transcluso; il resto della pagina è ignorato. |
| noinclude-includeonly-a-look.txt | A Look | 53797 | `noinclude` / `includeonly` | `<noinclude>{{codepointer...}}</noinclude><includeonly>A_Look()</includeonly>` nella stessa pagina. |
| noinclude-includeonly-kzdoom.txt | KZDoom | 28667 | `noinclude` / `includeonly` / categoria | Tre blocchi di controllo nella stessa pagina, con una categoria in `noinclude`. |
| link-variants-case-sprite.txt | Sprite | 55367 | Titoli: maiuscole e minuscole nei link | `[[actor]]` in minuscolo punta alla pagina `Actor`; `[[PK3]]` e `[[TEXTURES]]` sono in maiuscolo. |
| link-variants-underscore-ceiling-waggle.txt | Ceiling Waggle | 39024 | Titoli: underscore nei link | `[[Floor_Waggle]]` con `_` al posto dello spazio, mentre il titolo della pagina è `Floor Waggle`. |
| table-simple-line-mirror.txt | Line Mirror | 49602 | Tabelle: semplice con `{{prettytable}}` | Intestazioni `!` con `!!` e una sola riga `|-`. |
| table-rowspan-iwad.txt | IWAD | 55731 | Tabelle: `rowspan` | `rowspan="6"` e `rowspan="4"` su celle che coprono più righe; cella con `{{c|{{dwicon|...}}}}` annidato. |
| table-colspan-node.txt | Node | 49068 | Tabelle: `colspan` | Righe `|colspan="3"` a larghezza piena dentro una tabella a tre colonne. |
| table-pipe-templates-acs-actor-properties.txt | ACS actor properties | 52946 | Tabelle con `{{!}}` | Righe di tabella scritte con `{{!}}` e `{{!}}{{!}}` dentro `{{#if:...}}`. |
| parameter-list-decaldef.txt | DECALDEF | 55790 | Parametri: `*{{c|tipo nome}}` seguito da `: descrizione` | Ogni parametro è su due righe; contiene anche l'entità `&lt;scale&gt;`. |
| parameter-list-nested-colon-star.txt | Thing activation flags | 51389 | Parametri: forma annidata `:*` | Voci `:* {{c|...}}` con trattino lungo come separatore. |
| definition-list-thing-hate.txt | Thing Hate | 32902 | Liste di definizione `;` e `:` | Coppie termine (`;Type 0`) e definizione (`:...`), con righe vuote tra le coppie. |
| infobox-wad-barons-rampage.txt | Barons Rampage | 37661 | Infobox `wad` | Template `{{wad` con campi `| name =`, `| author =`, `| status =`; prima riga è una miniatura. |
| heading-level1-equals-compile-gzdoom-mac.txt | Compile GZDoom on Mac OS X | 55018 | Titoli di primo livello con `=` | Titoli `= ... =` a livello 1 invece di `== ... ==`. |
| heading-level-skip-thrustthingz.txt | ThrustThingZ | 52807 | Gerarchia dei titoli: salto di livello | `==Examples==` seguito direttamente da `==== ZScript example ====`. |
| html-entities-changeskill.txt | ChangeSkill | 37542 | Entità HTML | `&nbsp;&mdash;` nelle voci di elenco da decodificare. |
| br-in-list-hudmessage.txt | HudMessage | 48530 | `<br/>` dentro voci di elenco | Un `<br/>` dentro una voce `*` che spezza la riga in più punti. |
| le-anchors-list-sndinfo.txt | SNDINFO | 55751 | Elenco di ancore `{{LE|...}}` | Voci `*'''${{LE|alias}}'''` con descrizione su riga `:`, e `&lt;volume&gt;` nel testo. |
| external-links-plane-align.txt | Plane Align | 44621 | Link esterni | Link `[http://...]` dentro `{{plainlink|...}}`. |
| image-caption-doom-builder.txt | Doom Builder | 52126 | Immagini con didascalia | `[[File:...|thumb|...]]` con didascalia da conservare. |
| gallery-the-magi.txt | The Magi | 25803 | `<gallery>` | Tre blocchi `<gallery>` con righe `File:...|didascalia`. |

Nel dump ns 0 non esistono: `<syntaxhighlight>` senza `lang`, il template `{{-}}` (esiste solo `{{-|...}}` in MAPINFO) e un `<source>` reale fuori da `nowiki`. Per le regole sulla mappa dei titoli insensibile alle maiuscole non serve un frammento di wikitext: si testa sui titoli.
