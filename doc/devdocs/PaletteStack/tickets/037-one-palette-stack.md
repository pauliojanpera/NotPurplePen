# Yksi palettipino kaikille kartoille, radat mukaan lukien

**Kuvaus**

Vaihe 2 koostaa kaikkien karttojen palettivärit yhdessä palettipinossa: taustakartan, ratakartan
(`CourseLayout.RenderToMap`) ja OCAD-pohjakarttojen kartat. Pino järjestää piirron kohdat, ja radan paikka on
taustakartan palettiväri eikä OCAD-tunnus. Pino korvaa piirron, joka nyt rajaa taustakartan ja ratakartan värivälit
OCAD-tunnuksilla. Tapahtumalla on yksi taustakartta, ja useiden taustakarttojen tuki (monikarttatuki) on myöhemmän
tiketin asia. Tämä tiketti ei toteuta sitä, mutta huolehtii, ettei myöhempi toteutus esty: radan paikka on
taustakartan palettiväri, joten myöhempi toteutus voi antaa paikan kullekin taustakartalle.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. -->

- [] Pino: `MapModel`issa on palettipino, joka järjestää piirron kohdat alhaalta ylös: taustakartan alemmat
  pohjakartat, kuvataso ja palettivärit radan paikkaan asti; radan alempi kerros; taustakartan palettivärit paikan
  yläpuolelta, asettelutaso ja ylemmät pohjakartat; ja ylimpänä radan ylempi kerros. Vaihe 2 koostaa palettivärien
  läpinäkyvyysryhmät tässä järjestyksessä (speksin luvut 01, 02 ja 04), ja pinon rinnalla piirtyvä (kuvat,
  bittikarttakartat ja -pohjakartat) piirtyy kohdassaan kuten nyt.
- [] Radan paikka: pino ottaa radan paikan taustakartan palettivärinä (`SymColor`), jonka yläpuolelle radan alempi
  kerros tulee, tai ilman paikkaa, jolloin koko rata on taustakartan päällä. Pino ja koodaukset eivät lue OCAD-tunnusta.
  Paikka tulee tavalla `UpperLowerPurple` kentästä `CourseAppearance.mapLayerForLowerPurple` kuten nyt, eikä tavoilla
  `None` ja `Blend` paikkaa ole.
- [] Ratakartan kerrokset: radan alempi kerros on ratakartan palettivärit valkopeiton värin alapuolelta
  (`CourseLayout.WHITEOUT_COLOR_OCADID`) ja ylempi kerros loput, kuten nyt.
- [] Kohtien asetukset: kukin kohta piirtyy oman karttansa asetuksin kuten nyt: taustakartan himmennys (`mapIntensity`),
  reunanpehmennys ja sekoitustila B (`OverprintMode`, ratakartalla Darken).
- [] Kerrokset viipaleina: `MapDisplay`n neljä kerrosta (`MapDisplayLayer`), joita käyttöliittymä ja SVG-vienti
  piirtävät erikseen, ovat pinon viipaleita. `MapDisplay` ei rajaa värivälejä OCAD-tunnuksilla
  (`RenderOptions.colorBeginDrawExclusive`, `colorEndDrawInclusive`).
- [] Koodaukset: Skian koodaus ja SVG:n koodaus kirjoittavat pinon järjestyksessä. SVG:n taustakartan kaksi osaa (L-2 ja
  L-3 tiedostossa `../SvgTargetRequirements.md`) ovat taustakartan palettivärit paikan ala- ja yläpuolelta.
- [] Rakennetestit tarkistavat ilman piirtoa pinon kohdat ja niiden järjestyksen tavoilla `None`, `Blend` ja
  `UpperLowerPurple`, pohjakarttojen paikat ja kerrosten viipaleet.
- [] Piirto ei muutu: renderöintien baselinet, SVG-vertailun viitekuvat ja SVG-viennin tekstibaselinet eivät siirry.
- [] Ajot: täysi ajo menee läpi (`wip/linux/one-palette-stack` valitsimella `--base dev`) ilman keräävää ajoa, koska
  piirto ei muutu ("A full run without a collecting run"). SVG-silmukka menee läpi.
- [] Toimitettava sovellus: sovellus piirtää, tulostaa ja vie kuten ennen. Uutta asetusta ei tule.

**Lisätiedot**

- **Luonnos** (5.12.): @Pauli valitsi, että tämä luonnos tulee ennen PDF:n koodauksen tikettiä
  ([Record.md](../Record.md), "The one palette stack before the PDF").
- **Radan paikka** (@Pauli, 5.12., kysymys 1): pino ottaa radan paikan taustakartan palettivärinä, ja paikka tulee
  kentästä `CourseAppearance.mapLayerForLowerPurple` kuten nyt.
- **Nykytila.**
  - Speksin luvut 01 ja 02: "One palette stack is for all the maps, the courses included." Tiketti
    [010](010-palette-composition.md) erotti sen omaksi tiketikseen: "Siihen asti ratakartta piirtyy omana
    karttanaan ja sekoittaa päällepainatusvärinsä Darkenilla kuten nyt."
  - Tapahtumalla on yksi taustakartta (`Event.mapFileName`, `Event.mapType`). Ratakartta on oma `Map`insa, jonka
    `MapDisplay` piirtää taustakartan kanssa.
  - Radan värien sekoitus on `CourseAppearance.purpleColorBlend` (`None`, `Blend` tai `UpperLowerPurple`). Alemman
    purppuran paikka on taustakartan värin OCAD-tunnus (`CourseAppearance.mapLayerForLowerPurple`: "lower purple is
    drawing immediately above this layer").
  - `FindPurple.FindLowerPurpleHelper` valitsee paikan taustakartan väreistä. Se etsii taustakartan oman alemman
    purppuran, jonka yllä on musta ja sen yllä purppura. Muuten se valitsee ylimmän mustan alla olevan ylimmän täyden
    vihreän alapuolen, ja muuten ylimmän värin. Käyttäjä vahvistaa paikan. Radan purppuran sävy tulee taustakartan
    purppurasta, kun `useDefaultPurple` on päällä (`FindPurple.GetPurpleColor`).
  - `MapDisplay` piirtää neljä kerrosta (`MapDisplayLayer`): taustakartan värit paikkaan asti, ratakartan värit
    valkopeiton alapuolelta, taustakartan värit paikan yläpuolelta ja ratakartan loput. Se rajaa värivälit
    OCAD-tunnuksilla (`colorBeginDrawExclusive`, `colorEndDrawInclusive`), ja `Map.Draw` piirtää välin alussa alemmat
    pohjakartat ja kuvatason ja lopussa asettelutason ja ylemmät pohjakartat. Kerrokset piirtyvät samalle pinnalle
    peräkkäin, joten taustakartan ja radan koostamisjärjestys on jo yhden pinon järjestys, mutta se ei ole rakenteena
    missään.
  - SVG-vienti kirjoittaa kerrokset taustakartan ja radan osina (`CourseSvg.DrawPart`, L-2 ja L-3), ja OCAD-vienti
    lisää radan värit taustakartan väritaulukkoon (`OcadCreation`).
- **Valinnat, jotka istunto lukee päätöksistä.** Ne pätevät, ellei @Pauli ehdota muuta:
  - Radan paikka on taustakartan palettiväri eikä OCAD-tunnus, joten myöhempi monikarttatuki voi antaa paikan
    kullekin taustakartalle (päätös "The one palette stack before the PDF").
  - OCAD-pohjakartan palettivärit ovat sen taustakartan palettivärien alla tai päällä kuten nyt
    (`TemplateInfo.drawAboveMap`), koska pohjakartta ja taustakartta peittävät saman alueen.
  - Kuvat ja bittikarttakartat ovat palettipinon rinnalla (speksin luku 02, "Beside the palette stack").
  - Kunkin `Map`in sisältö pysyy omana tietueenaan (tiketti [035](035-vector-file-structure.md)).
- **Istunnon valinnat** (sääntö "The session resolves matters"):
  - Pino on `MapModel`in rakenne, ja `MapDisplay` antaa sille taustakartan, ratakartan ja radan paikan, koska tapahtuma
    tietää radan paikan ja `Map` on lähde. Pinon nimi koodissa on `PaletteStack` (ehdotettu nimi), tiedostossa
    `PaletteStack.cs`, jossa vaiheen 2 tyypit jo ovat.
  - Piirto ei muutu: taustakartan ja radan kohtien järjestys on sama kuin neljän kerroksen järjestys nyt. Siksi täysi
    ajo riittää ilman keräävää ajoa.
  - Vektoritiedosto ei saa pinosta omaa tietuetta: läpinäkyvyysryhmien järjestys tiedostossa on pinon järjestys, ja
    kukin ryhmä viittaa karttaansa ja palettiväriinsä (`data-m`, `data-c`).
  - Musteet pysyvät karttakohtaisina. Milloin taustakartan, ratakartan ja pohjakartan spottimusteet ovat sama muste, on
    piirtotilojen tiketin asia, koska vain värierottelut ja musteiden simuloima päällepainatus tarvitsevat sitä.
  - OCAD-vienti jää ennalleen: se kirjoittaa taustakartan ja radan värit yhteen väritaulukkoon jo samassa
    järjestyksessä.
  - Haara on `feature/one-palette-stack`, ja se juurtuu `dev`iin (ehdotettu nimi).
- **Rajaus:** monikarttatuki (useat taustakartat), PDF:n koodaus, piirtotilat, läpinäkyvyyden litistys ja OCAD-vienti
  eivät kuulu tähän.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
