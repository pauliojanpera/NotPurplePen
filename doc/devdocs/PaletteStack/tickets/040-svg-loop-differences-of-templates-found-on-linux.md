# SVG-silmukan erot, jotka Linuxilla löytyvät pohjakartat tuovat esiin

**Konteksti**  
SVG-silmukka ajetaan Linuxilla (`ubuntu-24.04`). Ennen tikettiä [038](038-backslashes-in-referenced-file-paths.md)
se ei löytänyt pohjakarttoja (`TemplateInfo`) eikä asettelutason kuvia (`ImageBitmapSymbol`), jotka kartta nimeää
Windows-polulla, joten sen viitekuvat (`src/MapModel/TestFiles/svg_reference`) piirrettiin ilman niitä. Tiketin 038
yhdistäminen `dev`iin (06a17865) tallensi silmukan ajosta 47528985526 uudet viitekuvat yhdeksälle tapaukselle, joiden
piirto muuttui: `template`, `template_light`, `template2`, `template2_light`, `template_fraction1`,
`template_fraction2`, `RobotoTest`, `layoutbitmap11` ja `layoutbitmap11_light`. Chromiumin kuva vastaa niitä
toleranssin sisällä perusmuodossa ja unionimuodossa, `template2`:n perusmuotoa lukuun ottamatta. Kolme eroa jää:

- **`recursivetempl`: viitekuva siirtyy.** `recursivetempl2.ocd` nimeää pohjakartakseen `recursivetempl.ocd`:n
  Windows-polulla. Linuxilla rekursio pysähtyi siihen, ja nyt se jatkuu syvyysrajaan (`templateRecursionCount`) kuten
  Windowsilla. Chromiumin kuva eroaa vanhasta viitekuvasta 2 pikselissä enintään 68 tasoa
  (`differences/recursivetempl.png`). `Map_Skia.Tests` ei näytä muutosta, koska se piirtää tämän tapauksen ilman
  reunanpehmennystä; silmukan viitekuvat piirretään reunanpehmennyksen kanssa.
- **`template2`: valokuvan uudelleennäytteistys.** Perusmuodossa Chromiumin kuva eroaa uudesta viitekuvasta 6
  pikselissä enintään 120 tasoa, kaikki valokuvassa `Water lilies.jpg`, jonka `template2.ocd` piirtää vinoutettuna ja
  eri mittakaavoin (kulma −153,26°, vinouskulma 1,68°, pikselin koko 0,0123 × 0,0313 mm). Esimerkiksi pikseli
  (604, 315) on Chromiumissa (215, 197, 207) ja viitekuvassa (138, 124, 127). Unionimuoto vastaa samaa viitekuvaa
  toleranssin sisällä. Tunnettujen erojen taulukko (`RenderingComparisonTests.KnownDifferences`) on unionimuodon
  tapauksille (@Pauli, 5.12.).
- **WebKitin `RobotoTest`: hienojakoinen kuvio.** Selaintarkistuksessa WebKitin kuva eroaa Chromiumin kuvasta 136
  pikselissä enintään 7 tasoa kolmessa lammessa, jotka pohjakartta `SampleMap.ocd` piirtää. Niiden
  vaaleansininen sävy on Chromiumissa (175, 229, 255) ja WebKitissä (165, 227, 255). Sävy on palettivärin Blue kuvio
  `B`: 0,1 mm:n viivoja 0,3 mm:n laatassa, kuvassa noin puolentoista pikselin levyinen laatta. Chromium sävyttää sen
  noin 33 %:iin ja WebKit noin 37 %:iin sinisestä.

Erot löytyivät silmukan ajosta 47528985526 (5.12.), joka ajoi tiketin 038 yhdistämisen ilman näiden yhdeksän
tapauksen viitekuvia.

**Toistamisohjeet**  
1. Aja SVG-silmukka `dev`in päällä (06a17865) tai haarassa, joka juurtuu siihen (`push-svg-loop.sh`).
2. Lue tulosten `failures.md`.

**Odotettu vs. Todellinen käytös**  
`odotettu:` silmukka menee läpi.  
`todellinen:` `MapArea(recursivetempl)`, `MapArea(template2)` ja `InWebKit(RobotoTest)` epäonnistuvat yllä
kerrotuin eroin.

**Versio / commit / järjestelmätiedot**  
`NotPurplePen dev 06a17865 / dev / SVG-silmukka, ubuntu-24.04`

(_valinnainen_) **Ehdotettu korjaus / hypoteesi**  
Korjaus on haarassa `fix/svg-loop-differences-of-templates-found-on-linux`, joka juurtuu `dev`iin (239437da):
- `template2`: @Pauli: "merkityksetön. tunnettu ero." (5.12.). 1c2c1ed8 lisää tapauksen tunnettuihin eroihin
  (`RenderingComparisonTests.KnownDifferences`) syyllä `ShearedPhotoResampling` ja 6 pikselillä. Taulukon kommentit
  sanovat nyt, että se pitää minkä tahansa tapauksen, ei vain unionimuodon.
- WebKitin `RobotoTest`: ero on syy `WebKitFineTiles` ("WebKit shades a pattern whose tile is a few pixels across
  darker than Chromium"), jolla `ocad11templatealign`, myös pohjakarttana piirretty kartta, on jo erotettu. 8725c3fd
  erottaa dokumentin WebKitille tällä syyllä ja 136 pikselillä (`BrowserComparisonTests.SetApart`).
- `recursivetempl`: d7c809b3 tallentaa viitekuvan silmukan ajosta 47536207646, jossa sitä ei ollut. Chromiumin kuvat
  `recursivetempl` ja `recursivetempl_union` vastaavat sitä toleranssin sisällä.
- Täysi ajo `wip/linux/svg-loop-differences-of-templates-found-on-linux` (71adaa1e, `--base dev`) meni läpi:
  Tests 47537832615, Build 47537832639; Skia 846, MapModel 423, PurplePen 1 298, PDF 134 ja WPF 76 testiä.
  SVG-silmukka 47537864687 meni läpi: 1 065 läpi, 0 epäonnistunutta, 4 odottavaa ja 17 selaimelle erotettua.

**Tila.** Korjattu haarassa (d7c809b3). Tiketin 038 yhdistäminen `dev`iin (@Pauli, 5.12.) toi erot esiin.
Yhdistetty `dev`iin 5.12. (cc08dc0a) @Paulin sanalla: "yhdistä". Yhdistämisen puu on täyden ajon 71adaa1e ja
silmukan 47537864687 puu, ja `dev`in Tests-ajo 47540045483 meni läpi.

(_valinnainen_) **Erotetut alatehtävät**  
<!-- Tästä tiketistä erotetut korjaukset ja ominaisuudet: tiketti, haara ja se, onko haara yhdistetty tämän tiketin haaraan -->
