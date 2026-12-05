# Yksi palettipino kaikille kartoille, radat mukaan lukien

**Kuvaus**

Palettipino on yksi palettivärien järjestys: taustakartan, ratakartan (`CourseLayout.RenderToMap`) ja taustakartan
karttatiedostoina olevien pohjakarttojen palettivärit. Koostamisen yksikkö on palettiväri eikä kartta: kukin
palettiväri tuo peittonsa omasta kartastaan ja piirtyy oman karttansa asetuksin. Järjestys rakennetaan kerran ratojen
ulkoasun nykyisistä asetuksista, ja vaihe 2 lukee sen. Se korvaa piirron, joka nyt lomittaa taustakartan ja ratakartan
rajaamalla niiden värivälit OCAD-tunnuksilla neljässä piirtokutsussa. Käyttöliittymän kerrokset ja SVG:n osat ovat
järjestyksen viipaleita. Tapahtumalla on yksi taustakartta, ja useiden taustakarttojen tuki (monikarttatuki) on
myöhemmän tiketin asia: tämä tiketti ei toteuta sitä, mutta huolehtii, ettei myöhempi toteutus esty.

**Hyväksymiskriteerit**

- [] Pino palettivärien järjestyksenä: `MapModel`issa on palettipino (`PaletteStack`), jonka kohdat ovat palettivärejä
  (`SymColor`), kukin oman karttansa kanssa, ja pinon rinnalla piirtyvää omilla paikoillaan: kuvina olevat
  pohjakartat, kuvataso ja asettelutaso. Vaihe 2 kirjoittaa kunkin palettivärin läpinäkyvyysryhmän pinon
  järjestyksessä (speksin luvut 01, 02 ja 04).
- [] Järjestyksen rakentaminen: taustakartan palettijärjestykseen (`Map.AllColors`) lisätään radan alemmat palettivärit
  välittömästi taustakartan palettivärin X yläpuolelle ja radan muut palettivärit ylimmiksi. X on taustakartan
  `SymColor`, joka ratkaistaan pinoa rakennettaessa kentästä `CourseAppearance.mapLayerForLowerPurple` tavalla
  `UpperLowerPurple`. Tavoilla `None` ja `Blend` X:ää ei ole, ja kaikki radan palettivärit ovat ylimpinä. Pino ja
  koodaukset eivät lue OCAD-tunnusta.
- [] Radan värien roolit: `CourseLayout` antaa radan alemmat palettivärit (`SetLowerLayerColor`), kun se tekee
  ratakartan. Pino lukee roolit eikä päättele jakoa valkopeiton OCAD-tunnuksesta (`CourseLayout.WHITEOUT_COLOR_OCADID`).
- [] Taustakartan pohjakartat: karttatiedostona olevan pohjakartan (OCAD tai Mapper) palettivärit ovat pinossa
  lohkona taustakartan palettivärien alla tai päällä (`TemplateInfo.drawAboveMap`), ja sen omat pohjakartat samoin.
  Kuvina olevat pohjakartat, kuvataso ja asettelutaso piirtyvät kohdissaan kuten nyt.
- [] Kohtien asetukset: kukin palettiväri piirtyy oman karttansa asetuksin kuten nyt: taustakartan ja sen
  pohjakarttojen himmennys (`mapIntensity`), reunanpehmennys ja sekoitustila B (`OverprintMode`, ratakartalla Darken).
- [] Viipaleet: `MapDisplay`n neljä kerrosta (`MapDisplayLayer`), joita käyttöliittymä ja SVG-vienti piirtävät
  erikseen, ovat pinon viipaleita: X:ään asti, radan alemmat värit, X:n yläpuolelta ja radan muut värit.
  `MapDisplay` ei rajaa värivälejä OCAD-tunnuksilla (`colorBeginDrawExclusive`, `colorEndDrawInclusive`).
- [] Koodaukset: Skian koodaus ja SVG:n koodaus kirjoittavat pinon järjestyksessä. SVG:n taustakartan kaksi osaa
  (L-2 ja L-3 tiedostossa `../SvgTargetRequirements.md`) ovat viipaleet X:ään asti ja X:n yläpuolelta.
- [] Rakennetestit tarkistavat ilman piirtoa pinon kohdat ja niiden järjestyksen tavoilla `None`, `Blend` ja
  `UpperLowerPurple`, radan värien roolit, pohjakarttojen paikat ja viipaleet.
- [] Piirto ei muutu: renderöintien baselinet, SVG-vertailun viitekuvat ja SVG-viennin tekstibaselinet eivät siirry.
- [] Ajot: täysi ajo menee läpi (`wip/linux/one-palette-stack` valitsimella `--base dev`) ilman keräävää ajoa, koska
  piirto ei muutu ("A full run without a collecting run"). SVG-silmukka menee läpi.
- [] Toimitettava sovellus: sovellus piirtää, tulostaa ja vie kuten ennen. Järjestyksen asetukset ovat ratojen
  ulkoasun nykyisessä dialogissa (`CourseAppearanceDialogViewModel`), eikä uutta asetusta tule.

**Lisätiedot**

- **Hyväksytty** (@Pauli, 5.12.): luonnos hyväksyttiin tiketiksi istunnon valintoineen ja ehdotettuine nimineen, ja
  speksi ja sanasto korjattiin sanomaan pohjakartoista samaa. Tiketti tulee ennen PDF:n koodauksen tikettiä
  ([Record.md](../Record.md), "The one palette stack before the PDF"). Haara on `feature/one-palette-stack`, ja se
  juurtuu `dev`iin.
- **Radan paikka** (@Pauli, 5.12., kysymys 1): pino ottaa radan paikan taustakartan palettivärinä, ja paikka tulee
  kentästä `CourseAppearance.mapLayerForLowerPurple` kuten nyt.
- **Palettipino palettivärien järjestyksenä** (@Pauli, 5.12.): koostamisen yksikkö on palettiväri, järjestys
  rakennetaan kerran asetuksista, ja kerrokset ovat sen viipaleita. Pino voi pitää minkä tahansa järjestyksen, ja
  käyttäjän määräämät järjestykset tulevat asetuksista.
- **Nykytila.**
  - Speksin luvut 01 ja 02: "One palette stack is for all the maps, the courses included." Tiketti
    [010](010-palette-composition.md): "Siihen asti ratakartta piirtyy omana karttanaan ja sekoittaa
    päällepainatusvärinsä Darkenilla kuten nyt."
  - Jokaisella `Map`illa on oma palettipinonsa: `Map.WritePaletteStack` kirjoittaa kartan palettierottelujen
    (`Map.PaletteSeparations`) läpinäkyvyysryhmät. Ratakartta on oma `Map`insa, ja taustakartan karttatiedostona oleva
    pohjakartta on oma `Map`insa (`OcadFileTemplate`), jonka taustakartan `Map.Draw` piirtää (`DrawTemplates`).
  - Tapahtumalla on yksi taustakartta (`Event.mapFileName`, `Event.mapType`). Radan värien sekoitus on
    `CourseAppearance.purpleColorBlend` (`None`, `Blend` tai `UpperLowerPurple`). Alemman purppuran paikka on
    taustakartan värin OCAD-tunnus (`mapLayerForLowerPurple`). Käyttäjä valitsee sen ratojen ulkoasun dialogissa, ja
    uuden tapahtuman ohjattu toiminto tunnistaa sen (`CoreMapUtil.ValidateMapFile`,
    `CoreFindPurple.FindLowerPurpleIfPresent`).
  - Ylävirran `MapDisplay` lomittaa pinot neljällä piirtokutsulla, joiden värivälit rajataan OCAD-tunnuksilla
    (`RenderOptions.colorBeginDrawExclusive`, `colorEndDrawInclusive`): taustakartta paikkaan asti, ratakartta
    valkopeiton alapuolelta, taustakartta paikan yläpuolelta ja ratakartan loput. Ratakartan jaon se päättelee
    valkopeiton tunnuksesta (`ColorIdBelow(courseMap, WHITEOUT_COLOR_OCADID)`), vaikka `CourseLayout` luo alemmat värit
    alempina. NotPurplePen jakoi piirron neljäksi erikseen kutsuttavaksi kerrokseksi (`MapDisplayLayer`), joita
    SVG-vienti käyttää (`CourseSvg.DrawPart`, L-2 ja L-3), ja sen vaihe 2 noudattaa väliä (`Map.SelectColorsToDraw`).
  - Kerrokset piirtyvät samalle pinnalle peräkkäin, ja Skian koodaus koostaa kunkin ryhmän kankaalle
    (`SKCanvas.SaveLayer`). Tulos on siksi jo yhden pinon tulos, mutta järjestystä ei pidä mikään rakenne.
  - Ratojen OCAD-vienti kirjoittaa radan omaksi tiedostokseen ja asettaa taustakartan sen pohjakartaksi
    (`OcadCreation`, `AddTemplateToMap`), joten alemman purppuran paikka ei säily siinä.
- **Valinnat, jotka istunto lukee päätöksistä.** Ne pätevät, ellei @Pauli ehdota muuta:
  - Radan paikka on taustakartan palettiväri eikä OCAD-tunnus, joten myöhempi monikarttatuki voi antaa paikan
    kullekin taustakartalle (päätös "The one palette stack before the PDF").
  - Karttatiedostona olevan pohjakartan palettivärit ovat pinossa lohkona sen kartan palettivärien alla tai päällä
    (speksin luku 02, "Beside the palette stack"). Piirto ei muutu, koska lohko on taustakartan värien alla tai
    päällä kuten nyt.
  - Kuvina olevat pohjakartat, kuvat sekä bittikartta- ja PDF-taustakartat ovat palettipinon rinnalla (speksin luku
    02, "Beside the palette stack").
  - Kunkin `Map`in sisältö pysyy vektoritiedostossa omana tietueenaan (tiketti [035](035-vector-file-structure.md)).
- **Istunnon valinnat** (sääntö "The session resolves matters"):
  - Pino on `MapModel`in rakenne, ja `MapDisplay` rakentaa sen taustakartasta, ratakartasta, radan alemmista väreistä
    ja paikasta, koska tapahtuma tietää paikan ja `Map` on lähde. Nimi koodissa on `PaletteStack` (ehdotettu nimi),
    tiedostossa `PaletteStack.cs`, jossa vaiheen 2 tyypit jo ovat.
  - `RenderOptions`in väliparametrit säilyvät, koska ylävirran renderöintitestit käyttävät niitä (`RenderingTests`
    projekteissa `Map_Skia.Tests` ja `Test_MapModel`). `MapDisplay` lakkaa käyttämästä niitä.
  - Vektoritiedosto ei saa pinosta omaa tietuetta: läpinäkyvyysryhmien järjestys tiedostossa on pinon järjestys, ja
    kukin ryhmä viittaa karttaansa ja palettiväriinsä (`data-m`, `data-c`).
  - Musteet pysyvät karttakohtaisina. Milloin eri karttojen spottimusteet ovat sama muste, on piirtotilojen tiketin
    asia, koska vain värierottelut ja musteiden simuloima päällepainatus tarvitsevat sitä.
  - Haara on `feature/one-palette-stack`, ja se juurtuu `dev`iin (ehdotettu nimi).
- **Rajaus:** monikarttatuki (useat taustakartat), uudet järjestyksen asetukset, ratojen OCAD-vienti, PDF:n koodaus,
  piirtotilat ja läpinäkyvyyden litistys eivät kuulu tähän.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
