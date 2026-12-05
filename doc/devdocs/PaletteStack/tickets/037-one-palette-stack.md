# Yksi palettipino kaikille kartoille, radat mukaan lukien

**Kuvaus**

Vaihe 2 koostaa kaikkien karttojen palettivärit yhdessä palettipinossa: tapahtuman kartan, ratakartan
(`CourseLayout.RenderToMap`) ja OCAD-pohjakarttojen kartat. Pino järjestää piirron kohdat karttojen yli, ja radan
paikka määritellään kunkin kartan palettijärjestyksessä (`Map.AllColors`) erikseen, joten pino ei oleta yhtä karttaa
eikä yhtä jakokohtaa. Pino korvaa piirron, joka nyt rajaa kartan ja ratakartan värivälit tapahtuman OCAD-tunnuksilla.
Sovelluksessa on edelleen yksi kartta: useat kartat saman tapahtuman kankaalla ovat myöhemmän tiketin asia, ja tämä
tiketti ei sulje niitä.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. -->

- [] Pino: `MapModel`issa on palettipino, joka järjestää piirron kohdat karttojen yli. Kunkin kartan kohdat ovat
  alhaalta ylös sen alemmat pohjakartat, kuvataso ja palettivärit radan paikkaan asti; sitten radan alempi kerros;
  sitten kunkin kartan palettivärit paikan yläpuolelta, asettelutaso ja ylemmät pohjakartat; ja ylimpänä radan ylempi
  kerros. Vaihe 2 koostaa palettivärien läpinäkyvyysryhmät tässä järjestyksessä (speksin luvut 01, 02 ja 04), ja
  pinon rinnalla piirtyvä (kuvat, bittikarttakartat ja -pohjakartat) piirtyy kohdassaan kuten nyt.
- [] Paikka kartoittain: pino ottaa kullekin kartalle sen palettivärin (`SymColor`), jonka yläpuolelle radan alempi
  kerros tulee, tai ei mitään, jolloin koko rata on kartan päällä. Pino ja koodaukset eivät lue tapahtuman
  OCAD-tunnusta. Tapahtuman ainoan kartan paikka tulee tapalla `UpperLowerPurple` kentästä
  `CourseAppearance.mapLayerForLowerPurple` kuten nyt, eikä tavoilla `None` ja `Blend` paikkaa ole (kysymys 1).
- [] Ratakartan kerrokset: radan alempi kerros on ratakartan palettivärit valkopeiton värin alapuolelta
  (`CourseLayout.WHITEOUT_COLOR_OCADID`) ja ylempi kerros loput, kuten nyt.
- [] Kohtien asetukset: kukin kohta piirtyy oman karttansa asetuksin kuten nyt: kartan himmennys (`mapIntensity`),
  reunanpehmennys ja sekoitustila B (`OverprintMode`, ratakartalla Darken).
- [] Kerrokset viipaleina: `MapDisplay`n neljä kerrosta (`MapDisplayLayer`), joita käyttöliittymä ja SVG-vienti
  piirtävät erikseen, ovat pinon viipaleita. `MapDisplay` ei rajaa värivälejä OCAD-tunnuksilla
  (`RenderOptions.colorBeginDrawExclusive`, `colorEndDrawInclusive`).
- [] Koodaukset: Skian koodaus ja SVG:n koodaus kirjoittavat pinon järjestyksessä. SVG:n kartan kaksi osaa (L-2 ja
  L-3 tiedostossa `../SvgTargetRequirements.md`) ovat kunkin kartan palettivärit sen oman paikan ala- ja
  yläpuolelta.
- [] Useat kartat: testi rakentaa pinon kahdesta kartasta, joiden piirtoalueet eivät ole päällekkäin, kummallekin
  oma paikkansa, ja radan niiden päälle. Se tarkistaa kohtien järjestyksen ja piirron: kunkin kartan alue piirtyy kuten
  kartta yksin radan kanssa.
- [] Rakennetestit tarkistavat ilman piirtoa pinon kohdat ja niiden järjestyksen tavoilla `None`, `Blend` ja
  `UpperLowerPurple`, pohjakarttojen paikat ja kerrosten viipaleet.
- [] Piirto ei muutu: renderöintien baselinet, SVG-vertailun viitekuvat ja SVG-viennin tekstibaselinet eivät siirry.
- [] Ajot: täysi ajo menee läpi (`wip/linux/one-palette-stack` valitsimella `--base dev`) ilman keräävää ajoa, koska
  piirto ei muutu ("A full run without a collecting run"). SVG-silmukka menee läpi.
- [] Toimitettava sovellus: sovellus piirtää, tulostaa ja vie kuten ennen. Uutta asetusta ei tule.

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
    vihreän alapuolen, ja muuten ylimmän värin. Käyttäjä vahvistaa paikan. Radan purppuran sävy tulee kartan
    purppurasta, kun `useDefaultPurple` on päällä (`FindPurple.GetPurpleColor`).
  - `MapDisplay` piirtää neljä kerrosta (`MapDisplayLayer`): kartan värit paikkaan asti, ratakartan värit
    valkopeiton alapuolelta, kartan värit paikan yläpuolelta ja ratakartan loput. Se rajaa värivälit OCAD-tunnuksilla
    (`colorBeginDrawExclusive`, `colorEndDrawInclusive`), ja `Map.Draw` piirtää välin alussa alemmat pohjakartat ja
    kuvatason ja lopussa asettelutason ja ylemmät pohjakartat. Kerrokset piirtyvät samalle pinnalle peräkkäin, joten
    yhden kartan ja radan koostamisjärjestys on jo yhden pinon järjestys, mutta se ei ole rakenteena missään.
  - SVG-vienti kirjoittaa kerrokset kartan ja radan osina (`CourseSvg.DrawPart`, L-2 ja L-3), ja OCAD-vienti lisää
    radan värit kartan väritaulukkoon (`OcadCreation`).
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
- **Istunnon valinnat** (sääntö "The session resolves matters"):
  - Pino on `MapModel`in rakenne, ja `MapDisplay` antaa sille kartat ja paikat, koska tapahtuma tietää radan paikan ja
    `Map` on lähde. Pinon nimi koodissa on `PaletteStack` (ehdotettu nimi), tiedostossa `PaletteStack.cs`, jossa
    vaiheen 2 tyypit jo ovat.
  - Piirto ei muutu: yhden kartan ja radan kohtien järjestys on sama kuin neljän kerroksen järjestys nyt. Siksi täysi
    ajo riittää ilman keräävää ajoa.
  - Vektoritiedosto ei saa pinosta omaa tietuetta: läpinäkyvyysryhmien järjestys tiedostossa on pinon järjestys, ja
    kukin ryhmä viittaa karttaansa ja palettiväriinsä (`data-m`, `data-c`).
  - Musteet pysyvät karttakohtaisina. Milloin kahden kartan spottimuste on sama muste, on piirtotilojen tiketin asia,
    koska vain värierottelut ja musteiden simuloima päällepainatus tarvitsevat sitä.
  - OCAD-vienti jää ennalleen: se kirjoittaa yhden kartan ja radan värit yhteen väritaulukkoon jo samassa
    järjestyksessä.
  - Haara on `feature/one-palette-stack`, ja se juurtuu `dev`iin (ehdotettu nimi).
- **Rajaus:** useat kartat tapahtumassa: karttojen luettelo ja piirtoalueet, paikan tallennus kartoittain, sen oletus
  ja vahvistus sekä radan purppuran lähde useasta kartasta (kysymys 1). PDF:n koodaus, piirtotilat, läpinäkyvyyden
  litistys ja OCAD-vienti eivät kuulu tähän.
- **Kysymykset** ("Questions early"):
  1. Mistä radan paikka kunkin kartan palettijärjestyksessä tulee? Ratkesi 5.12.: vaihtoehto 1, tapahtuma pitää
     paikan kullekin kartalle, jaettuna niin, että tämä tiketti tekee pinosta karttakohtaisen ja ottaa tapahtuman
     ainoan kartan paikan kentästä `mapLayerForLowerPurple` kuten nyt. Paikan tallennus kartoittain, sen oletus ja
     vahvistus sekä radan purppuran lähde kuuluvat myöhempään monikarttatukeen. @Pauli: "joo 1, mutta olisiko tämä
     paremminkin mahdollisen myöhemmän monikarttatuen lisäävän tiketin vastuualaa?" Toinen vaihtoehto oli paikka vain
     kartan omista rataväreistä.

  Suunnitelmassa ei ollut muita kysymyksiä @Paulille: muut valinnat seuraavat päätöksistä tai ovat istunnon omia, ja ne
  on lueteltu yllä.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
