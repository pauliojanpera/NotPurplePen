# Windows-polulla nimetty tiedosto ei löydy kartan vierestä Linuxilla ja macOS:llä

**Konteksti**  
`Skia_FileLoader.SearchForFile` hakee tiedostoa ensin sen polusta ja sitten tiedostonimellä lataajan kansiosta
(`basePath`, kartan kansio). Tiedostonimen se ottaa `Path.GetFileName`illa, joka erottaa kansiot vain sen alustan
erottimista, jolla ohjelma ajetaan. Windowsilla tehty kartta nimeää pohjakarttansa (`TemplateInfo`) ja asettelutason
kuvansa (`ImageBitmapSymbol`) Windows-poluilla, esimerkiksi
`C:\Users\Peter\Documents\Programs\MapModel\src\TestFiles\rendering\t2.ocd`. Linuxilla ja macOS:llä `\` ei ole
erotin, joten tiedostonimi on koko polku, eikä tiedostoa löydy, vaikka se on kartan vieressä. `OcadImport` liittää
polun kartan kansioon, koska polku ei näillä alustoilla ole juurellinen, ja tuloksen tiedostonimi on taas
Windows-polku.

```csharp
if (basePath != null) {
    string baseName = Path.GetFileName(path);
    string revisedPath = Path.Combine(basePath, baseName);
```

- **Vaikutus.** AvPurplePen käyttää tätä lataajaa (`SkiaFileLoaderProvider`), ja kartan näkymä piirtää pohjakartat
  (`MapDisplay`, `RenderTemplateOption.MapAndTemplates`). Linuxilla ja macOS:llä Windowsilla tehdyn kartan tällainen
  pohjakartta jää piirtämättä, samoin sisäkkäisen pohjakartan omat pohjakartat, ja tällainen asettelutason kuva
  merkitsee itsensä näkymättömäksi. Windowsilla ne piirtyvät.
- **Testit.** Linuxilla `Map_Skia.Tests`in tapaukset `TemplateRendering`, `TemplateRendering2`, `TemplateFraction1`,
  `TemplateFraction2`, `LayoutBitmapObjects` ja `Roboto` piirtyvät ilman pohjakarttoja tai kuvia
  ([Record.md](../Record.md), "Local tests", 23.11.). Tiketin [035](035-vector-file-structure.md) sisällön
  paluukierros (`RenderingUtil.CheckContentRoundTrip`) kaataa niistä neljä `dev`in paikallisessa Linux-ajossa:
  `TemplateRendering`, `TemplateRendering2`, `TemplateFraction1` ja `Roboto`. Tietue kantaa tiedostonimen ilman
  kansiota (`MapContentWriter.FileNameWithoutFolder` erottaa kansiot sekä `\`- että `/`-merkistä), joten tietueista
  luettu kartta löytää pohjakartan, jota alkuperäinen ei löydä. `TemplateFraction2`:n alueella näkyy vain
  `Winter.jpg`, jonka ketju `t2.ocd` → `t1.ocd` → `Winter.jpg` nimeää Windows-poluilla, eikä luetunkaan kartan
  `t2.ocd` löydä `t1.ocd`:tä. `LayoutBitmapObjects`in kuva, jota ei löydy, on tietueessa näkymätön. GitHub Actions
  ajaa testit Windowsilla, jossa kumpikin kartta löytää tiedostot.
- **Upstream.** Vika on upstreamissa (d48f4456). Upstreamin iOS-lataaja hakee tiedostoa toisen kerran kenoviivat
  kauttaviivoiksi vaihdettuina (`IOS_FileLoader.SearchForFileAnySlash`).

Vika löytyi 5.12., kun `dev`in paikallinen Linux-ajo kaatui tiketin 035 jälkeen neljässä paluukierron testissä.

**Toistamisohjeet**  
1. Linuxilla tai macOS:llä: lue `src/MapModel/TestFiles/rendering/template.ocd` `Map`iin, jonka lataaja on
   `new Skia_FileLoader(<kartan kansio>)` (`InputOutput.ReadFile`).
2. Pyydä kartalta tiedostot, joihin se viittaa (`Map.GetReferencedFiles`).

**Odotettu vs. Todellinen käytös**  
`odotettu:` kartta löytää vierestään tiedostot `t2.ocd`, `t1.ocd`, `Water lilies.jpg` ja `Winter.jpg` kuten
Windowsilla.  
`todellinen:` kartta löytää vain `Water lilies.jpg`:n, jonka `template.ocd` nimeää ilman kansiota. Tämä on
tarkistettu paikallisella testillä 5.12.

**Versio / commit / järjestelmätiedot**  
`Purple Pen upstream d48f4456 / base, basewithfixes, dev / Linux ja macOS`

(_valinnainen_) **Ehdotettu korjaus / hypoteesi**  
Korjaus on haarassa `fix/backslashes-in-referenced-file-paths` (8224bad0), joka juurtuu siihen, missä `base` kohtaa
upstreamin (d48f4456):
- `SearchForFile` hakee tiedostoa, jota ei löydy ja jonka polussa on kenoviivoja, toisen kerran kenoviivat
  kauttaviivoiksi vaihdettuina, kuten iOS-lataaja. Polku sellaisenaan kokeillaan ensin. Windowsilla kumpikin merkki
  on jo erotin, joten tulos ei muutu siellä, eikä yksikään Windowsin baseline siirry.
- `BitmapTests`in testit `SkiaFileLoaderFindsFileNamedWithWindowsPathInBasePath` ja
  `SkiaFileLoaderFindsTemplatesOfMapMadeOnWindows` epäonnistuvat Linuxilla ilman korjausta ja menevät läpi sen
  kanssa.
- Paikallinen ajo `dev`in ja haaran yhdistelmällä (`linux-renderings.sh`, 5.12.): 820 testiä meni läpi, 0 kaatui
  (8 min 57 s). Ilman korjausta `dev`issä (a84a846d) 814 meni läpi ja neljä paluukierron testiä kaatui (9 min 1 s).
  `compare-renderings.py`: korjaus siirtää yhdeksän Linux-renderöintiä. Kahdeksan vastaa nyt Windows-baselineaan
  (`template`, `template_light`, `template2`, `template2_light`, `template_fraction1`, `template_fraction2`,
  `layoutbitmap11` ja `layoutbitmap11_light`), ja `RobotoTest` saa pohjakarttansa ja eroaa baselinesta enää
  teksteissään.
- Täysi ajo `wip/linux/backslashes-in-referenced-file-paths` (a72e7e51, `--base dev`) meni läpi ilman keräävää ajoa,
  koska Windowsin piirto ei muutu: Tests 47525705039, Build 47525705045, koepaketti 4.0.458.220; Skia 840, MapModel
  423, PurplePen 1 290, PDF 134 ja WPF 76 testiä.

**Tila.** Yhdistetty `dev`iin 5.12. (06a17865) @Paulin sanalla: "yhdistä tämä työ deviin nyt".
- SVG-silmukka ajetaan Linuxilla, joten sen viitekuvat (`src/MapModel/TestFiles/svg_reference`) siirtyvät
  tapauksissa, joiden pohjakartat tai kuvat Linux nyt löytää. Yhdistäminen tallentaa niistä yhdeksän silmukan ajosta
  47528985526, jossa ne eivät olleet: `template`, `template_light`, `template2`, `template2_light`,
  `template_fraction1`, `template_fraction2`, `RobotoTest`, `layoutbitmap11` ja `layoutbitmap11_light`. Silmukan
  jäljelle jäävät erot ovat tiketissä [040](040-svg-loop-differences-of-templates-found-on-linux.md).
- Yhdistämisen puu ilman näitä viitekuvia ajettiin täydessä ajossa (`wip/linux/backslashes-in-referenced-file-paths`
  5a967a6e: Tests 47528437922, Build 47528437926; Skia 845, MapModel 423, PurplePen 1 298, PDF 134 ja WPF 76
  testiä), ja paikallinen ajo sen kanssa meni läpi (825 testiä, 6 min 12 s).
- `dev`in oma Tests-ajo 47531549561 meni läpi samoin luvuin. Sen Build-ajo 47531549617 epäonnistui macOS-paketissa
  kuten `dev`in aiemmatkin buildit: ajokoneen .NET SDK 11.0.100 vaatii workloadin `wasm-tools-net10` (NETSDK1147).

(_valinnainen_) **Erotetut alatehtävät**  
* [039](039-template-names-without-folders.md) SVG-viennin pohjakartan kartan nimi on Linuxilla ja macOS:llä koko
  Windows-polku kansioineen (`Map.LoadVisibleTemplates`): haara `fix/template-names-without-folders`, joka juurtuu
  `dev`iin, koska koodi on haarukan oma, eikä sitä yhdistetä tämän tiketin haaraan.
* [040](040-svg-loop-differences-of-templates-found-on-linux.md) SVG-silmukan erot, jotka Linuxilla löytyvät
  pohjakartat tuovat esiin: ei haaraa.
