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

- [x] Pino palettivärien järjestyksenä: `MapModel`issa on palettipino (`PaletteStack`), jonka kohdat ovat palettivärejä
  (`SymColor`), kukin oman karttansa kanssa, ja pinon rinnalla piirtyvää omilla paikoillaan: kuvina olevat
  pohjakartat, kuvataso ja asettelutaso. Vaihe 2 kirjoittaa kunkin palettivärin läpinäkyvyysryhmän pinon
  järjestyksessä (speksin luvut 01, 02 ja 04).
- [x] Järjestyksen rakentaminen: taustakartan palettijärjestykseen (`Map.AllColors`) lisätään radan alemmat palettivärit
  välittömästi taustakartan palettivärin X yläpuolelle ja radan muut palettivärit ylimmiksi. X on taustakartan
  `SymColor`, joka ratkaistaan pinoa rakennettaessa kentästä `CourseAppearance.mapLayerForLowerPurple` tavalla
  `UpperLowerPurple`. Tavoilla `None` ja `Blend` X:ää ei ole, ja kaikki radan palettivärit ovat ylimpinä. Pino ja
  koodaukset eivät lue OCAD-tunnusta.
- [x] Radan värien roolit: `CourseLayout` antaa radan alemmat palettivärit (`SetLowerLayerColor`), kun se tekee
  ratakartan. Pino lukee roolit eikä päättele jakoa valkopeiton OCAD-tunnuksesta (`CourseLayout.WHITEOUT_COLOR_OCADID`).
- [x] Taustakartan pohjakartat: karttatiedostona olevan pohjakartan (OCAD tai Mapper) palettivärit ovat pinossa
  lohkona taustakartan palettivärien alla tai päällä (`TemplateInfo.drawAboveMap`), ja sen omat pohjakartat samoin.
  Kuvina olevat pohjakartat, kuvataso ja asettelutaso piirtyvät kohdissaan kuten nyt.
- [x] Kohtien asetukset: kukin palettiväri piirtyy oman karttansa asetuksin kuten nyt: taustakartan ja sen
  pohjakarttojen himmennys (`mapIntensity`), reunanpehmennys ja sekoitustila B (`OverprintMode`, ratakartalla Darken).
- [x] Viipaleet: `MapDisplay`n neljä kerrosta (`MapDisplayLayer`), joita käyttöliittymä ja SVG-vienti piirtävät
  erikseen, ovat pinon viipaleita: X:ään asti, radan alemmat värit, X:n yläpuolelta ja radan muut värit.
  `MapDisplay` ei rajaa värivälejä OCAD-tunnuksilla (`colorBeginDrawExclusive`, `colorEndDrawInclusive`).
- [x] Koodaukset: Skian koodaus ja SVG:n koodaus kirjoittavat pinon järjestyksessä. SVG:n taustakartan kaksi osaa
  (L-2 ja L-3 tiedostossa `../SvgTargetRequirements.md`) ovat viipaleet X:ään asti ja X:n yläpuolelta.
- [x] Rakennetestit tarkistavat ilman piirtoa pinon kohdat ja niiden järjestyksen tavoilla `None`, `Blend` ja
  `UpperLowerPurple`, radan värien roolit, pohjakarttojen paikat ja viipaleet.
- [x] Piirto ei muutu: renderöintien baselinet, SVG-vertailun viitekuvat ja SVG-viennin tekstibaselinet eivät siirry.
- [x] Ajot: täysi ajo menee läpi (`wip/linux/one-palette-stack` valitsimella `--base dev`) ilman keräävää ajoa, koska
  piirto ei muutu ("A full run without a collecting run"). SVG-silmukka menee läpi.
- [x] Toimitettava sovellus: sovellus piirtää, tulostaa ja vie kuten ennen. Järjestyksen asetukset ovat ratojen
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
- **Toteutus** (haara `feature/one-palette-stack`, 18b3603a, juurtuu `dev`iin a84a846d):
  - 07c089c8 tekee palettipinon `MapModel`iin (`PaletteStack.cs`): kohdat (`PaletteStackEntry`), pinon kartat
    asetuksineen (`PaletteStackMap`, `PaletteStackMapSettings`), viipaleet (`PaletteStackSlice`) ja tekijän
    (`PaletteStack.Builder.AddPart`), joka lisää kartan osan: annetut palettivärit ja kartan alaosan tai yläosan
    pohjakarttoineen. `PaletteStack.Draw` piirtää viipaleen: vaihe 2 kirjoittaa kartan peräkkäisten palettivärien
    läpinäkyvyysryhmät pinon järjestyksessä, karttatiedostona oleva pohjakartta piirtyy muunnoksessaan kuten
    `OcadFileTemplate.Draw` piirsi sen, ja kukin kartta saa asetustensa himmennyksen, reunanpehmennyksen ja
    päällepainatustilan. `Map.Draw` piirtää kartan pinon pohjakarttoineen asetusten värivälissä, joten kartan ja sen
    pohjakarttojen piirto tekee samat kutsut. `PaletteStackOrderTests` (5 testiä).
  - 6550dddb antaa ratakartan alemmat palettivärit (`CourseLayout.RenderToMap`).
  - 18b3603a tekee `MapDisplay`n piirron yhdestä pinosta: radan paikka (`MapDisplay.PlaceOfCourse`), viipaleet
    (`MapDisplay.GetSlice`), ja pino tehdään kerran kartoista ja asetuksista ja uudelleen niiden muuttuessa.
    `MapDisplayPaletteStackTests` (8 testiä, `PurplePen_Tests`), jonka `src/Testing/LinuxTestRun` ajaa Linuxilla.
  - Paikalliset ajot Linuxilla Windows-koneen fonteilla: `Map_Skia.Tests` ilman muutosta ja muutoksen kanssa ei
    siirrä yhtään kuvaa (`compare-renderings.py`), ja molemmissa kaatuvat samat 4 sisällön kierroksen testiä, joiden
    syyn tiketti [038](038-backslashes-in-referenced-file-paths.md) korjaa. `CourseSvgBaselineTests` menee läpi (12
    testiä). `MapDisplay`n piirto Skian bittikarttaan on pikselilleen sama ilman muutosta ja sen kanssa viidellä
    tapahtumalla (Mapper-, OCAD- ja bittikarttataustakartta, pohjakarttoineen), kolmella sekoitustavalla sekä
    näytön, himmennyksen ja tulostuksen asetuksilla (42 kuvaa, testi, jota ei tallennettu).
  - Ajot: täysi ajo `wip/linux/one-palette-stack` (595587f5, `--base dev`) ilman keräävää ajoa: Tests 47523884837,
    Build 47523885130, koepaketti 4.0.457.220 (Linux); Skia 843, MapModel 423, PurplePen 1 298, PDF 134 ja WPF 76
    testiä, ja `Map_Svg.Tests`in 12 baselinetestiä Windowsilla. SVG-silmukka 47523918520 (df3443d3): 1 067 läpi, 0
    epäonnistunutta, 4 odottavaa, 16 selaimelle erotettua ja 10 tunnettua eroa.
  - Toimitettava sovellus: järjestyksen asetukset ovat ratojen ulkoasun dialogissa kuten ennen, eikä uutta asetusta
    tullut. @Pauli kokeili koepakettia 4.0.457.220: "Kokeilu tehty, toimii."
  - Yhdistetty `dev`iin @Paulin sanalla 5.12. ilman ristiriitaa (b3ba3c92). Yhdistämisen puu on täyden ajon
    47523884837 puu.
- **Nykytila.**
  - `MapModel`in palettipino (`PaletteStack`) on yksi palettivärien järjestys. Sen kohdat ovat palettivärejä pinon
    karttoineen ja pinon rinnalla piirtyviä: karttojen kuvatasot, asettelutasot ja kuvina olevat pohjakartat.
    Karttatiedostona olevan pohjakartan palettivärit ovat lohkona sen kartan palettivärien alla tai päällä
    (`TemplateInfo.drawAboveMap`), omine kuva- ja asettelutasoineen ja pohjakarttoineen. Tekijä lisää karttojen
    osia, ja vaihe 2 kirjoittaa läpinäkyvyysryhmät pinon järjestyksessä.
  - `Map.Draw` piirtää kartan oman pinon pohjakarttoineen asetusten värivälissä
    (`RenderOptions.colorBeginDrawExclusive`, `colorEndDrawInclusive`), joita ylävirran renderöintitestit käyttävät.
  - `MapDisplay` tekee pinon taustakartasta, ratakartasta, radan alemmista palettiväreistä ja radan paikasta, jonka se
    ratkaisee kentästä `CourseAppearance.mapLayerForLowerPurple` tavalla `UpperLowerPurple`: taustakartan
    ensimmäinen palettiväri, jonka OCAD-tunnus kenttä on. Sen neljä kerrosta ovat pinon viipaleita, ja
    `HasLayersAboveCourse` kertoo, onko radan paikka. Kuvana oleva taustakartta piirtyy pinon rinnalla ensimmäisen
    kerroksen pohjalla.
  - Tapahtumalla on yksi taustakartta, ja alemman purppuran paikka on yksi OCAD-tunnus tapahtumalle. Ratojen
    OCAD-vienti kirjoittaa radan omaksi tiedostokseen, joten paikka ei säily siinä.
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
- **Istunnon valinnat toteutuksessa** (sääntö "The session resolves matters"):
  - `Map.Draw` piirtää kartan oman pinon, joten vaiheella 2 on yksi tie: asetusten värivälit valitsevat kartan osan, ja
    karttatiedostoina olevat pohjakartat ovat pinossa lohkoina myös silloin.
  - Pinon kartan asetukset ovat himmennys, reunanpehmennys ja päällepainatustila. Arvo `null` jättää piirtokohteen
    tai piirron asetukset ennalleen, kuten `Map.Draw`in pinossa.
  - `MapDisplay` pitää viimeisen piirron pinon ja tekee uuden, kun piirron kartat, radan alemmat palettivärit, paikan
    OCAD-tunnus tai asetukset ovat toiset. Se lukitsee taustakartan pinoa tehdessään kirjoitusta varten kuten
    piirrossa, koska pino lataa pohjakartat.
  - Pohjakartta, jota ei voi ladata, ja karttatiedosto pohjakarttojen syvyyden takana ovat pinon rinnalla piirtyviä
    kohtia. Ne eivät piirrä mitään, mutta rakenteen säilyttävä piirtokohde saa ne karttoina kuten ennen.
  - Tallentava piirto (tulostuksen esikatselu) pitää pinon palettivärit toistoa varten, koska väriväli ei enää valitse
    niitä.
- **Erot entiseen piirtoon.** Piirto on sama kaikissa tapauksissa, joihin testit osuvat. Näissä pino tekee toisin kuin
  neljä piirtokutsua:
  - Kun taustakartassa ei ole väriä paikan OCAD-tunnuksella, radan paikkaa ei ole, ja koko rata on päällimmäisenä
    yhtenä kerroksena. Entinen piirto piirsi neljä kerrosta, joista kolmas oli tyhjä. Koostettu kuva on sama, mutta
    SVG-vienti kirjoittaa kartan yhtenä osana eikä kahtena. `FindBestLowerPurpleLayer` antaa aina kartan värin
    tunnuksen, joten testit eivät osu tähän.
  - Bittikartta- tai PDF-taustakartalla tavalla `UpperLowerPurple`, jonka `Controller.ChangeMapFile` estää, entinen
    piirto jätti radan muut palettivärit piirtämättä. Nyt koko rata on päällimmäisenä.
  - Kun paikka asetetaan ratakartalle, joka tehtiin ilman paikkaa, alempi violetti on ratakartassa valkopeiton
    yläpuolella, ja entinen piirto piirsi koko radan kahdesti. Nyt alempi violetti on paikan yläpuolella roolinsa
    mukaan.
  - Ilman rataa entinen piirto avasi ja sulki radan kerrosten reunanpehmennyksen tyhjänä. Tyhjä viipale ei tee
    kutsuja.
- **Rajaus:** monikarttatuki (useat taustakartat), uudet järjestyksen asetukset, ratojen OCAD-vienti, PDF:n koodaus,
  piirtotilat ja läpinäkyvyyden litistys eivät kuulu tähän.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
