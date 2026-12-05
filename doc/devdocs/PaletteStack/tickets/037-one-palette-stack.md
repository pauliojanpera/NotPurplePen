# Yksi palettipino kaikille kartoille, radat mukaan lukien

**Kuvaus**

Vaihe 2 koostaa kaikkien karttojen palettivärit yhdessä palettipinossa: tapahtuman kartat, ratakartta
(`CourseLayout.RenderToMap`) ja OCAD-pohjakarttojen kartat. Ratakartan palettivärien paikka määritellään kunkin
kartan palettijärjestyksessä (`Map.AllColors`) erikseen, joten pino ei oleta yhtä karttaa eikä yhtä jakokohtaa.
Saman tapahtuman kankaalla voi siksi myöhemmin olla useista lähteistä ladattuja karttoja erillisillä
piirtoalueilla. Pino korvaa ratakartan erillisen piirron ja kartan jakamisen kahteen osaan.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit kirjoitetaan, kun sen kysymykset on ratkaistu ("Questions early"). -->

**Lisätiedot**

- **Luonnos** (5.12.): @Pauli valitsi, että tämä luonnos tulee ennen PDF:n koodauksen tikettiä
  ([Record.md](../Record.md), "The one palette stack before the PDF").
- **Nykytila.**
  - Speksin luvut 01 ja 02: "One palette stack is for all the maps, the courses included." Tiketti
    [010](010-palette-composition.md) erotti sen omaksi tiketikseen: "Siihen asti ratakartta piirtyy omana
    karttanaan ja sekoittaa päällepainatusvärinsä Darkenilla kuten nyt."
  - Tapahtumalla on yksi kartta (`Event.mapFileName`). Radan värien sekoitus on `CourseAppearance.purpleColorBlend`
    (`None`, `Blend` tai `UpperLowerPurple`). Alemman purppuran paikka on yksi OCAD-tunnus koko tapahtumalle
    (`CourseAppearance.mapLayerForLowerPurple`: "lower purple is drawing immediately above this layer").
  - `FindPurple.FindLowerPurpleHelper` valitsee paikan yhden kartan väreistä. Se etsii kartan oman alemman
    purppuran, jonka yllä on musta ja sen yllä purppura. Muuten se valitsee ylimmän mustan alla olevan ylimmän täyden
    vihreän alapuolen, ja muuten ylimmän värin. Käyttäjä vahvistaa paikan.
  - SVG kirjoittaa kunkin kartan kahtena osana tämän paikan mukaan (`../SvgTargetRequirements.md`, L-2 ja L-3), ja
    OCAD-vienti lisää radan värit kartan väritaulukkoon (`OcadCreation`).
- **Mittaus** (paikallinen testi 5.12., `FindLowerPurpleHelper` neljällä testikartalla):

  | Kartta | Värejä | Paikka: OCAD-tunnus ja väri | Asema | Kartan oma alempi purppura |
  | --- | ---: | --- | ---: | --- |
  | `LordHill.ocd` | 43 | 18 "Purple transparent" | 38 | kyllä |
  | `Hakola malli.omap` | 75 | 24 "Alempi violetti ratapainatukselle" | 49 | kyllä |
  | `Madrona.11.ocd` | 161 | 327 "Purple transparent" | 82 | kyllä |
  | `Lake Sammamish.ocd` | 32 | 13 "White for green" | 17 | ei, sääntö |

  Sama tunnus on toisessa kartassa toinen väri tai ei mikään: `LordHill.ocd`:n 18 on `Hakola malli.omap`:ssa
  "Musta 50% - Aluekohde" (asema 55) ja `Lake Sammamish.ocd`:ssa "Purple 20%" (29), eikä sitä ole
  `Madrona.11.ocd`:ssa. `Hakola malli.omap`:n 24 on `LordHill.ocd`:ssa "Gray 20%" (asema 2).
- **Valinnat, jotka istunto lukee päätöksistä.** Ne pätevät, ellei @Pauli ehdota muuta:
  - Luonnos ei oleta yhtä karttaa eikä yhtä jakokohtaa (päätös "The one palette stack before the PDF").
  - Kartat, joiden piirtoalueet eivät ole päällekkäin, jäävät pinossa keskenään järjestämättä. Kun palettivärin
    läpinäkyvyysryhmän peitto on pisteessä nolla, ryhmä jättää taustan ennalleen millä tahansa sekoitustilalla.
  - OCAD-pohjakartan palettivärit ovat sen kartan palettivärien alla tai päällä kuten nyt
    (`TemplateInfo.drawAboveMap`), koska pohjakartta ja kartta peittävät saman alueen.
  - Kuvat ja bittikarttakartat ovat palettipinon rinnalla (speksin luku 02, "Beside the palette stack").
  - Kunkin `Map`in sisältö pysyy omana tietueenaan (tiketti [035](035-vector-file-structure.md)).
- **Kysymykset** ("Questions early"):
  1. Mistä radan paikka kunkin kartan palettijärjestyksessä tulee? Kysytty 5.12.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
