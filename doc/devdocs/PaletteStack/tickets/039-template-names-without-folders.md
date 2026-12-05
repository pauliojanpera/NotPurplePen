# SVG-viennin pohjakartan kartan nimi on Linuxilla ja macOS:llä koko Windows-polku kansioineen

**Konteksti**  
`Map.LoadVisibleTemplates` antaa kullekin ladatulle pohjakartalle (`TemplateInfo`) nimen
`System.IO.Path.GetFileName`illa. Palettipino antaa nimen pohjakartan kartalle (`PaletteStackMap.Label`) ja merkinnälle
(`PaletteStackEntry.TemplateLabel`), ja rakenteen säilyttävä kohde saa sen (`IStructuredGraphicsTarget.BeginMap`).
SVG-vienti kirjoittaa sen pohjakartan kartan tietueen `npp:map` attribuuttiin `label` (`SvgMapRecord`).
`Path.GetFileName` erottaa kansiot vain sen alustan erottimista, jolla ohjelma ajetaan. Linuxilla ja macOS:llä
Windows-polulla nimetyn pohjakartan nimi on siksi koko polku kansioineen: `template.ocd`:n pohjakartan
`C:\Users\Peter\Documents\Programs\MapModel\src\TestFiles\rendering\t2.ocd` nimi on se koko polku, kun se Windowsilla on
`t2.ocd`. Saman pohjakartan sisällön tietue `npp:template` kantaa nimen ilman kansiota
(`MapContentWriter.FileNameWithoutFolder`, tiketti [035](035-vector-file-structure.md)), ja se viittaa tähän kartan
tietueeseen.

```csharp
loaded.Add(new KeyValuePair<LoadedTemplate, string>(loadedTemplates[i], System.IO.Path.GetFileName(templates[i].absoluteFileName)));
```

- **Vaikutus.** Linuxilla ja macOS:llä viety SVG kertoo kansiot sen koneen, jolla kartta tehtiin, ja nimeää pohjakartan
  kartan eri tavalla kuin Windowsilla ja kuin oma `npp:template`-tietueensa. Tiketin 035 valinnan mukaan tietue kantaa
  tiedoston nimen ilman hakemistoa, koska absoluuttinen polku kertoisi käyttäjän hakemistot. Piirto ei muutu.
- **Alkuperä.** Rivi tuli tiketin [030](030-svg-encoding.md) SVG-viennin mukana `Map.DrawTemplates`iin, ja tiketti
  [037](037-one-palette-stack.md) siirsi sen `Map.LoadVisibleTemplates`iin. Koodi on haarukan oma, ei upstreamin.
- **Tiketti 038.** Ennen tiketin [038](038-backslashes-in-referenced-file-paths.md) korjausta tällainen pohjakartta ei
  latautunut Linuxilla eikä macOS:llä. Korjauksen jälkeen se latautuu ja piirtyy, ja SVG kantaa sen kartan nimen.
- **Muut kohdat.** Upstreamin `OpenMapperExport` nimeää pohjakartan Mapper-tiedostoon samoin `Path.GetFileName`illa.
  Se ei kuulu tähän tikettiin.

Vika löytyi tiketin 038 työssä 5.12., ja korjauksen testi tarkisti sen Linuxilla.

**Toistamisohjeet**  
1. Linuxilla tai macOS:llä, tiketin 038 korjauksen kanssa: lue `src/MapModel/TestFiles/rendering/template.ocd`
   `Map`iin, jonka lataaja on `new Skia_FileLoader(<kartan kansio>)`.
2. Piirrä kartta rakenteen säilyttävään kohteeseen tai vie siitä SVG, ja katso pohjakartan `t2.ocd` kartan nimi
   (`BeginMap`in `label`, `npp:map`in `label`).

**Odotettu vs. Todellinen käytös**  
`odotettu:` nimi on `t2.ocd` kaikilla alustoilla, kuten pohjakartan `npp:template`-tietueessa.  
`todellinen:` Linuxilla ja macOS:llä nimi on
`C:\Users\Peter\Documents\Programs\MapModel\src\TestFiles\rendering\t2.ocd`.

**Versio / commit / järjestelmätiedot**  
`NotPurplePen dev b3ba3c92 / dev / Linux ja macOS`

(_valinnainen_) **Ehdotettu korjaus / hypoteesi**  
Korjaus on haarassa `fix/template-names-without-folders` (0afb3aff), joka juurtuu `dev`iin (06a17865), koska koodi on
haarukan oma:
- `Map.LoadVisibleTemplates` antaa pohjakartalle nimen `Util.FileNameWithoutFolder`illa, joka erottaa kansiot sekä
  `\`- että `/`-merkistä, kuten sisällön tietue. `FileNameWithoutFolder` siirtyy `MapContentWriter`ista `Util`iin ja
  antaa nullille nullin, koska `MapContentWriter.WriteTemplate` sallii pohjakartan ilman polkua. `MapContentWriter` ja
  paluukierron vertailu (`MapContentComparison`) käyttävät sitä sieltä.
- `PaletteStackOrderTests.TemplatesAreLabeledWithTheNamesOfTheirFilesWithoutTheirFolders` nimeää pohjakartat
  Windows- ja Unix-poluilla. Linuxilla se epäonnistuu ilman korjausta: nimi on `C:\Users\Someone\Maps\below.ocd`
  eikä `below.ocd`. Windowsilla nimet eivät muutu, joten SVG-baselinet eivät siirry.
- Paikallinen ajo (`linux-renderings.sh`, 5.12.): 826 testiä meni läpi, 0 kaatui (5 min 28 s). `compare-renderings.py`
  ajoa vastaan, jossa ei ole korjausta: yksikään renderöinti ei siirry, ja vain uuden testin tulos eroaa.
- Täysi ajo `wip/linux/template-names-without-folders` (78df1fc4, `--base dev`) meni läpi ilman keräävää ajoa, koska
  piirto ei muutu: Tests 47532103246, Build 47532103262; Skia 846, MapModel 423, PurplePen 1 298, PDF 134 ja WPF 76
  testiä. SVG-silmukka 47532132878: 1 064 läpi, 3 epäonnistunutta, 4 odottavaa ja 16 selaimelle erotettua.
  Epäonnistuneet ovat tiketin [040](040-svg-loop-differences-of-templates-found-on-linux.md) kolme tapausta, jotka
  silmukan ajo 47528985526 näytti jo ennen tätä korjausta.

**Tila.** Korjattu haarassa `fix/template-names-without-folders` (0afb3aff) @Paulin pyynnöstä 5.12.: "Tee
korjaamatta jääneelle bugitiketti. Korjaat sen seuraavaksi". Yhdistetty `dev`iin 5.12. (239437da) @Paulin sanalla:
"yhdistä 039 deviin". Yhdistämisen puu on täyden ajon 78df1fc4 puu, ja `dev`in Tests-ajo 47536071194 meni läpi
(Skia 846, MapModel 423, PurplePen 1 298, PDF 134 ja WPF 76 testiä).

(_valinnainen_) **Erotetut alatehtävät**  
<!-- Tästä tiketistä erotetut korjaukset ja ominaisuudet: tiketti, haara ja se, onko haara yhdistetty tämän tiketin haaraan -->
