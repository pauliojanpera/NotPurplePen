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
- **WebKitin `RobotoTest`: tasainen väri.** Selaintarkistuksessa WebKitin kuva eroaa Chromiumin kuvasta 136
  pikselissä enintään 7 tasoa kolmessa lammessa, jotka pohjakartta `SampleMap.ocd` piirtää. Niiden tasainen
  vaaleansininen täyttö on Chromiumissa (175, 229, 255) ja WebKitissä (165, 227, 255). Ero ei ole hienojakoisen
  kuvion sävytystä (`WebKitFineTiles`) eikä mikään muu erotettujen dokumenttien taulukon
  (`BrowserComparisonTests.SetApart`) syy. Syytä ei ole selvitetty.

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
- `recursivetempl`: viitekuva tallennetaan silmukan ajosta, jossa sitä ei ole, kuten tiketin 038 yhdeksän.
- `template2`: valokuva piirretään vinoutettuna ja eri mittakaavoin, joten Chromiumin ja Skian
  uudelleennäytteistys eroaa sen tarkoissa yksityiskohdissa. Ero hyväksytään tunnettuna erona, mikä laajentaa
  taulukon perusmuotoon, tai valokuvan piirto muutetaan niin, että ero häviää. Valinta on @Paulin.
- WebKitin `RobotoTest`: selvitetään, miksi WebKit antaa lampien värin toisin (esimerkiksi värin peittävyys,
  sekoitustila tai CMYK-värin muunnos), ja sen mukaan korjaus tai erottaminen syineen.

**Tila.** Ei haaraa. Tiketin 038 yhdistäminen `dev`iin (@Pauli, 5.12.) toi erot esiin.

(_valinnainen_) **Erotetut alatehtävät**  
<!-- Tästä tiketistä erotetut korjaukset ja ominaisuudet: tiketti, haara ja se, onko haara yhdistetty tämän tiketin haaraan -->
