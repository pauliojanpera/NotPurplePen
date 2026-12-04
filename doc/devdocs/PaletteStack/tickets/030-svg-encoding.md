# SVG-vienti uuteen deviin ja SVG:n koodaus
**Kuvaus**
NotPurplePenin SVG-vienti on haarassa `feature/svg-target`, jota uusi dev (`dev`, koottu haarassa `dev-next`) ei
sisällä. Tämä tiketti tuo sen uuteen deviin ilman haaran `feature/svg-target` historiaa ja tekee SVG:n koodauksen:
`Svg_GraphicsTarget` antaa koodauksen (`IPaletteStackEncodingProvider`), joka kirjoittaa vaiheen 2 palettivärien
läpinäkyvyysryhmät (`TransparencyGroup`) samaan `SvgDocument`iin. SVG:n rakenne heijastaa `Map`in rakenteita
mahdollisimman suoraan. Tämä tiketti tekee SVG:n perusmuodon, jossa palettivärin läpinäkyvyysryhmä kantaa värinsä ja sen
elementit ovat symbolien palettiväripeitot. Unionimuoto, jossa palettileikkuri on yksi värin täyttö leikkauspolkunsa
alla, on oma tikettinsä tämän jälkeen. `Map_Svg`:n osat, jotka jäävät, tulevat sellaisinaan: dokumentti, fontit,
tekstit, kuvat, georeferointi, sivut, nykyiset metatiedot, selainten kiertotiet, `CourseSvg`, Avalonian dialogi ja
niiden testit. Palettipinoa edeltävät rakenteet väistyvät palettipinon käsitteiden tieltä: värin ryhmä (`BeginColorRun`,
`data-c`) ja sen ympärille avattu sekoitustilan ryhmä palettivärin läpinäkyvyysryhmän tieltä, objektinumerot (`data-o`)
symbolin avainten (`Symbol.Key`), päällekkäisten alueiden unioni (`DrawOutline`, `DescribeUnion`) palettileikkurin
alueryppäiden (`AreaCluster`) ja toistuvien katkelmien uudelleenkäyttö (S-5) glyyfin jaettujen muotojen tieltä. Vanhaa
palettivärien polkua karttakoodissa ei tuoda. Testit tarkistavat SVG:n Chromiumissa Skian koodauksen vaiheen 2 piirtoa
vastaan. Vektoritiedostojen yhteinen rakenne `Map`in sisältöineen on oma tikettinsä tämän jälkeen.

**Hyväksymiskriteerit**
- [x] Tuonti: haara tuo uuteen deviin SVG-työn tilasta 1088d1295 (`feature/svg-target` ennen haaran
  `feature/multiply-blending` yhdistämistä) ne osat, jotka jäävät:
  - `Map_Svg`: dokumentti ja sen solmut, numerot, tyylit, värit ICC-profiileineen, fontit osajoukkoineen, tekstit,
    kuvat, JPEG-data ja pakkaus.
  - Graphics2D:n rakenteinen rajapinta (`IStructuredGraphicsTarget`) ratatietueineen (`CourseRecords`), georeferointi
    (`MapGeoreference`), fonttien osajoukot (`IFontSubsetProvider`) ja `IdentityComparer`.
  - `Map_SkiaStd`in fonttityö (`HarfBuzzSubsetter`, `CharacterMaps`, `OpenTypeFont`, `VariableFont`, `SymbolFont`,
    `SkiaFontSubsetProvider`, `MissingCharacterBox`, `EnhancedTypeface`, `FontFallback`) ja JPEG-data (`BitmapIO`,
    `SkiaFileLoader`, `Skia_GraphicsTarget`).
  - OCADin ruudukoiden EPSG-koodit (`MapProjection`, `Map.CoordinateSystemEpsg`) ja kartan georeferointi
    koordinaattimuuntimesta.
  - `PurplePenCore`n vienti: `CourseSvg`, PDF-viennin kanssa jaetut tiedostot ja sivut (`CourseOutputPages`),
    `MapDisplay`n kerroksittainen piirto (`MapDisplayLayer`) ja viennin asetukset (`CourseSvgSettings`).
  - Avalonian dialogi ja komento (`CreateSvgCoursesDialog`, `CreateSvgCoursesDialogViewModel`) käännöksineen.
  - Testit: `Map_Svg.Tests`, Skian renderöintitestien jaettu kirjasto (`RenderingTestCases`) ja muiden projektien
    testit, jotka koskevat näitä osia.

  Haaran `feature/svg-target` historiaa ei yhdistetä: osat tulevat uusina committeina (ks. "Ratkaisut").
- [x] Mikä ei tule: `Map.DrawColor`in värin ryhmä (`BeginColorRun`), karttakoodin vektorisiveltimet aluekuvioille ja
  viivoituksille (`AreaSymDef`: `HatchingIsFilledWithBrush`, `CreateHatchBrush`, `FillInPatternFrame`), päällekkäisten
  alueiden ääriviivat ja unioni (`DrawOutline`, `DescribeUnion` ja `OverlappingAreas`in muutokset), kuviosiveltimen
  kiertokeskus vanhassa piirrossa (b217b9ddd), tietue siitä, mikä rataobjekti lisäsi kunkin ratakartan symbolin
  (711e089f9), ja haara `feature/multiply-blending`. `IStructuredGraphicsTarget`ista poistuvat kutsut, jotka
  palettipino korvaa: `BeginColorRun`, `EndColorRun`, `DrawOutline` ja `DescribeUnion`.
- [x] SVG:n koodaus (`SvgEncoding`, ehdotettu nimi): `Svg_GraphicsTarget` on `IPaletteStackEncodingProvider` ja antaa
  koodauksen, joka kirjoittaa palettivärin läpinäkyvyysryhmän (`WriteTransparencyGroup(TransparencyGroup)`) samaan
  `SvgDocument`iin. Koodaus ja piirtokohde jakavat dokumentin, sen avoimen osan ja kartan sekä muunnokset ja
  leikkaukset, kuten Skian koodaus ja piirtokohde jakavat `SKCanvas`in (tiketti 010). Ryhmä on `<g>`, jolla on
  palettivärin asema kartan väritaulukossa (`data-c`) kuten värin ryhmällä nyt, peittävyys α (`opacity`), kun α on alle
  1, ja sekoitustila B (`mix-blend-mode`), kun B ei ole Normal (speksin luku 04, "The SVG channel"). Ryhmää ei
  yhdistetä naapureihinsa. Pohjakartat, kuvataso ja asettelutaso piirtyvät `Svg_GraphicsTarget`ille kuten nyt.
- [x] Ryhmän sisältö (perusmuoto, @Pauli, 25.11., kysymys 8): läpinäkyvyysryhmä kantaa palettivärin värin C
  tyylinään, ja koodaus kirjoittaa kunkin symbolin palettiväripeiton omina elementteinään palettierottelun
  järjestyksessä kuten Skian koodaus. Elementit perivät värin ryhmältä. Täyden peiton leikkausobjektit koodaus
  kirjoittaa piirron resoluutiolla (`SymbolCoverage.GetClippingObjects(float)`) sijoitustensa sisäkkäisillä
  affiinisilla muunnoksilla (`Placement.Steps`): täytetyn muodon täyttösäännöllään, viivamuodon kynällään (`Stroke`)
  ja tekstijuosteen (`TextShape`) tekstinä upotetuin fontein ja muotoilluin merkkien paikoin. Muodot se kirjoittaa
  samoina SVG:n elementteinä ja tyyleinä kuin `Svg_GraphicsTarget` kirjoittaa vanhan piirron vastaavat muodot.
  Selaimen osumatesti osuu symbolin omaan elementtiin, joten perusmuoto ei tarvitse osumakerrosta.
- [x] Viittaukset karttaan: jokainen piirrosobjekti viittaa palettiväripeittoonsa ja sen kautta symboliinsa,
  palettiväriinsä, peittoprototyyppiinsä ja karttaansa tiedoston hierarkialla ja tunnisteilla (speksin luku 04, "The
  drawn objects and the files"; päätökset "Self-supporting vector files" 20.11. ja "The symbol key" 21.11.; @Pauli
  25.11.). Viittaukset ovat:
  - kartta: kartan ryhmä (`data-m`) ja sen tietue (`npp:map`), kuten nyt;
  - palettiväri: läpinäkyvyysryhmä (`data-c`) ja sen tietue (`npp:color`);
  - symbolimäärittely: peräkkäisten saman symbolimäärittelyn palettiväripeittojen ryhmä (`data-s`) ja sen tietue
    (`npp:symbol`), kuten nyt;
  - symboli: palettiväripeitto kantaa symbolinsa avaimen tekstimuodon (`data-k`, ehdotettu nimi) objektinumeron
    (`data-o`) sijaan. Peitto, jolla on useampi elementti, on ryhmä, ja yhden elementin peitossa elementti kantaa
    avaimen itse;
  - peittoprototyyppi: viivoituksen tai aluekuvion palettiväripeitto kantaa prototyyppinsä paikan symbolimäärittelyssä
    (`data-g`, ehdotettu nimi): viivoituksen tai aluekuvion indeksin, yhdistelmän osamäärittelyssä myös osamäärittelyn
    indeksin. Täyden peiton palettiväripeitto ei kanna sitä.

  Alueryppään kerran kirjoitettu kuviotäyttö kantaa ryppään kaikkien symbolien avaimet välilyönnein erotettuna
  listana (`data-k`), jonka CSS:n valitsin `[data-k~="…"]` löytää. Kuvatason ja asettelutason objektit kantavat
  samoin symboliensa avaimet (`BeginObject`). Viittausten kohteet ovat `Map`in tunnisteita: symbolin avain, palettivärin
  asema väritaulukossa, symbolimäärittely ja prototyypin paikka siinä. `Map`in sisältö niiden takana on toinen
  SVG-tiketti.
- [x] Toistuvat rakenteet: SVG:n rakenne heijastaa `Map`in rakenteita mahdollisimman suoraan (@Pauli, 25.11., myös
  kysymys 7).
  - Glyyfin jaetut muodot palettivärissä koodaus määrittelee kerran (`<defs>`), ja kukin sijoitus viittaa niihin
    (`<use>`). Sijoituksen sisäkkäiset affiiniset muunnokset (`Placement.Steps`) se kirjoittaa SVG:n muunnoslistana
    (`transform`) niiden järjestyksessä.
  - Katkojuoste on yksi polku, jolla on kynän katkokuvio ja sen alkukohta (`stroke-dasharray`, `stroke-dashoffset`).
    Polku on katkojuosteen muoto (`PathShape`) Bezier-käyrineen.
  - Toistosijoitus on ryhmä, jossa kussakin asemassa (`RepeatedPlacement.Poses`) on `<use>` glyyfin jaettuihin
    muotoihin. Ryhmä kantaa polun sijoituksen askeleet (`RepeatedPlacement.Outer`), ja kunkin `<use>`:n muunnos on
    aseman siirto ja kierto.
  - Siirretyn polun (`OffsetPathShape`) koodaus kirjoittaa siirrettynä käyränä, koska SVG:llä ei ole siirtymää. Sen
    katkot se kirjoittaa yksittäisinä katkoina (`StrokedShape.ExpandDashes`), koska siirretyn polun katkokuvio mitataan
    peruspolkua pitkin ja SVG mittaa katkokuvion elementin omaa polkua pitkin.
- [x] Kuviotäytöt:
  - Viivoituksen ja säännöllisen leikatun aluekuvion koodaus kirjoittaa kuviotäyttönä (`<pattern>`), kun ryhmä käyttää
    kuviosiveltimiä (`TransparencyGroup.UsePatternBrushes`). Peittoprototyyppi (`HatchingPrototype`,
    `AreaPatternPrototype`) on määrittely, joka on origoon sidottu ja yksivärinen ja jonka aukot jäävät maalaamatta, ja
    kunkin kokoonpanon kuviotäyttö viittaa siihen M:n kanssa (`patternTransform`). Aluekuvion määrittely on sen
    kuvioruutu (`AreaPatternPrototype.Tile`) vektoreina, ja viivoituksen määrittely on sen yksi viiva.
  - Usean alueen alueryppään kuviotäyttö kirjoitetaan kerran ryppään unionin (`AreaCluster.Union`) leikkaukseen
    kuten tiketissä 028. Leikkauspolussa (`clipPath`) on kunkin ryppään alueen polku alueen oman täyttösäännön
    mukaan (@Pauli, 25.11., "The union of an area cluster in SVG").
  - Epäsäännöllisen aluekuvion koodaus kirjoittaa laajennuksena (`SymbolCoverage.ExpandPrototype`) leikkauksen
    sisään kuten Skian koodaus. Samoin se kirjoittaa kaikki kuviotäytöt asetuksella erillisille muodoille (ks.
    seuraava kriteeri), ja silloin kukin alue kirjoittaa oman laajennuksensa oman alueensa leikkaukseen eikä ryppään
    unioniin (ks. "Ratkaisut").
- [x] Asetus erillisille muodoille: viennin asetus, jonka teksti on nyt "Draw area patterns as separate shapes"
  (`CourseSvgSettings.DrawAreaPatternsAsSeparateShapes`), kirjoittaa kuviotäytöt laajennuksina ja katkojuosteet katko
  kerrallaan (`StrokedShape.ExpandDashes`) lukijalle, joka ei osaa täyttää aluetta kuviolla eikä piirtää katkokuviota
  (@Pauli, 25.11., kysymys 7). Toistosijoitukset ovat `<use>`-ryhmiä myös asetuksella. Asetuksen teksti dialogissa on
  "Draw area patterns and dashed lines as separate shapes", ja teksti muuttuu `UIText.resx`:ssä ja sen 27
  käännöksessä (`CreateSvgCourses_checkBoxDrawAreaPatternsAsSeparateShapes_Text`). Asetuksen tunnisteet saavat
  vastaavat nimet (`DrawAreaPatternsAndDashesAsSeparateShapes`, ehdotettu nimi).
- [x] Päällepainatustila: SVG-vienti käyttää ratojen ulkoasun päällepainatustilaa (`OverprintMode`) kuten muut kanavat,
  ja ratakartta sekoittaa päällepainatusvärinsä Darkenilla kuten nyt. Chromium sekoittaa sRGB:ssä kuten Skia: Darken
  on värikomponenttien minimi ja Multiply niiden tulo.
- [x] Ratatiedot (CD-1–CD-3): ratakartan piirrosobjektit kantavat symboliensa avaimet `<rataobjektin avain>/<indeksi>`
  (tiketti 026). Ratatiedot kuvaavat kunkin rataobjektin sen avaimella (`CourseObj.Key`): `npp:object` on
  rataobjektia kohden objektinumeron sijaan, ja sen laji ja rastit ovat kuten nyt.
- [x] Metatiedot: `npp:document`, `npp:map`, `npp:color`, `npp:symbol`, georeferointi ja sivujen näkymät pysyvät
  kuten nyt. `npp:color` kirjoitetaan kullekin palettivärille, jonka ryhmä kirjoitettiin, ja `npp:symbol` kullekin
  symbolimäärittelylle, jonka palettiväripeittoja kirjoitettiin.
- [x] Vertailu: Chromiumin piirtämää SVG:tä verrataan Skian viitekuvaan pikselitoleranssilla (`PixelTolerance`) kuten
  nyt. Tapauksen tallennettu piirto (`StructuredRecordingGraphicsTarget`) toistetaan sekä `Svg_GraphicsTarget`ille että
  `Skia_GraphicsTarget`ille, ja kumpikin kirjoittaa palettivärit koodauksellaan (`IDeferredDrawingTarget`, tiketti
  010). Geometriatarkistus (V-10) ottaa palettivärien odotetun geometrian välikerroksesta, leikkausobjekteista piirron
  resoluutiolla ja niiden laajennuksista, ja piirtokutsuista sen, mikä piirtyy palettipinon rinnalla. Selainten
  tarkistus (V-6) ja sivujen vertailu sovelluksen omaan piirtoon pysyvät.
- [x] Rakennetestit tarkistavat ilman selainta: palettivärin läpinäkyvyysryhmän α:n ja B:n kussakin
  päällepainatustilassa, palettiväripeitot palettierottelun järjestyksessä, niiden viittaukset karttaan (symbolin avain,
  prototyypin paikka ja ryppään avainten lista), kuviotäytön prototyypin
  määrittelynä ja kokoonpanon viittauksena, alueryppään kuviotäytön kerran unionissa, jaettujen muotojen `<use>`it,
  katkojuosteen katkokuviona, toistosijoituksen `<use>`-ryhmänä, siirretyn polun katkot, asetuksen erillisille
  muodoille (kuviotäytöt alue kerrallaan ja katkojuosteet katko kerrallaan), kuvatason ja asettelutason objektit
  symbolien avaimin sekä ratatiedot rataobjektien avaimin. `Map_Svg.Tests`in testit, jotka koskevat väistyviä
  rakenteita, kirjoitetaan palettipinon käsitteillä, ja muut menevät läpi kuten nyt.
- [x] Kuvat ja baselinet:
  - SVG-vertailun viitekuvat (`src/MapModel/TestFiles/svg_reference`) siirtyvät. Jokainen siirtynyt pikseli selittyy
    jollakin näistä syistä, ja tiketti kertoo kuvat ja niiden pikselien määrät syittäin (päätökset 24.11. ja 3.12.):
    1. uuden devin vanha piirto, joka on muuttunut tilan 1088d1295 jälkeen. Tiketti kertoo kustakin kuvasta uuden
       devin commitit, jotka siirsivät saman kartan alueen Skian baselinea.
    2. Skian koodaus piirtää toisin kuin vanha piirto rakenteen säilyttävälle piirtokohteelle tiketin 010 kriteerin
       "Kuvat" syistä.
    3. tiketin 028 alueryppäät
    4. vanhan polun vektorisiveltimet, joita Skian koodaus ei käytä.
    5. reunapikselit, joiden syytä ei selvitetä: `isomlines`, `isomlines9`, `isomlines_light` ja `isomlines9_light`
       (81 kukin) sekä `marymoor11_lowerlayers` (1) (päätös 3.12., "The edge pixels of five references of ticket 030").
  - SVG-viennin baselinet (`src/TestFiles/svg_export`) ja selainten tarkistuksen luvut siirtyvät rakenteen mukana, ja
    tiketti kertoo muutokset.
  - Kuvavienti siirtää baselinet, jotka Skian JPEG-kooderi siirtää, kuten haarassa `feature/svg-target` (1088d1295).
  - Muut kuva- ja tekstibaselinet eivät siirry. Siirtyneet baselinet tallennetaan @Paulin luvalla, jonka hän antaa
    hyväksyessään tiketin.
- [x] Ajot: täysi ajo menee läpi (`wip/linux/svg-encoding` valitsimella `--base dev`), Windowsin koonti ja
  `CourseSvgBaselineTests` ryhmässä Skia mukaan lukien. SVG-silmukka menee läpi Linuxilla ilman epäonnistuneita
  tapauksia, ja tiketti kertoo, jos odottavat tai selaimelle erotetut tapaukset eroavat tilan 1088d1295 silmukasta.
- [x] Toimitettava sovellus: SVG-vienti on Avalonian valikossa ja dialogissa, ja haaran koepaketista voi viedä SVG:n.

**Lisätiedot**
- **Yhdistetty deviin** (4.12.). @Pauli kokeili viennin trial-paketista 4.0.438.220, jossa tämän haaran työ on tiketin
  033 haaran kautta: "4.0.438.220 näytti visuaalisesti toimivan hyvin". Haara yhdistettiin deviin (b6c8001f), jonka puu
  on täyden ajon 47126087786 puu (0fb3bf26).

- **Päätökset:**
  - Viitekuvien siirtymien syihin kuuluu uuden devin vanha piirto, joka on muuttunut tilan 1088d1295 jälkeen (@Pauli,
    3.12., vaihtoehto A istunnon kysymykseen 25.11., "The causes of the moved references of ticket 030"). Sen
    muuttivat korjaukset 015–021, upstreamin d48f445 ja haaran `dev-next` yhdistämiset, ja kukin niistä siirsi saman
    kartan alueen Skian baselinea omassa haarassaan täyden ajon kanssa.
  - Viiden kuvan siirtymät ovat reunapikseleitä, joiden syytä ei selvitetä (@Pauli, 3.12., vaihtoehto A, "The edge
    pixels of five references of ticket 030"). Mikään commit ei selitä niitä, eivätkä näiden karttojen Skian
    baselinet siirtyneet. `isomlines`, `isomlines9`, `isomlines_light` ja `isomlines9_light` siirtyvät 81 pikseliä
    kukin yhdellä alueella (x 1003–1307, y 862–948), ja kaikki ovat reunoilla. Suurin kanavan ero on 60 (vaaleissa
    24) asteikolla 0–255. `marymoor11_lowerlayers` siirtyy yhden reunapikselin, jonka ero on 13.
  - Ryppään unionin leikkauspolussa on kunkin ryppään alueen polku alueen oman täyttösäännön mukaan eikä yksi
    nonzero-polku (@Pauli, 25.11., istunnon kysymys toteutuksessa, "The union of an area cluster in SVG"). Yhtenä
    nonzero-polkuna Chromium, Firefox ja WebKit yliarvioivat peiton pikselissä, jossa kahden alueen ääriviivat
    risteävät. Alue on sama kuin `AreaCluster.Union`in, ja Skian koodaus leikkaa edelleen sillä.
  - @Pauli hyväksyi tämän tiketin ja sen istunnon valinnat (ks. "Ratkaisut") 25.11., sen ehdottamat nimet ja luvan
    tallentaa sen siirtämät baselinet. Istunto kirjoitti sen luonnoksesta @Paulin vastattua kysymyksiin 6–8.
  - SVG:llä on kaksi muotoa (@Pauli, 25.11., kysymys 8, "The two forms of the SVG"). Perusmuoto on oletus:
    läpinäkyvyysryhmä kantaa värin C, ja kunkin symbolin palettiväripeitto on omat elementtinsä kynineen kysymyksen 7
    mukaan. Unionimuoto on viennin valinta litistystä varten: palettileikkuri on yksi värin C täyttö, jonka
    leikkauspolku on leikkurin unioni, ja viivamuodot ja katkot ovat siinä kynänjälkinä. Peitto on unioni.
    Unionimuoto ja kynänjälki ovat oma tikettinsä tämän jälkeen, jotta kummankin muodon muutokset tarkistetaan
    erikseen.
  - Reunapikselit, joissa yhden symbolin saman palettivärin osien reunat kohtaavat, saavat perusmuodossa peiton
    1 − (1 − a)(1 − b) eivätkä unionin peittoa. Niitä ei korjata, ja seikan oletetaan olevan täysin merkityksetön
    (@Pauli, 25.11., "The edge pixels where the parts of a symbol meet").
  - Piirrosobjekteista on taaksepäinviittaukset karttaan, kuten on sovittu (@Pauli, 25.11.; päätökset
    "Self-supporting vector files" 20.11. ja "The symbol key" 21.11.).
  - SVG:n rakenne heijastaa `Map`in rakenteita mahdollisimman suoraan, ja rakenteet on mietitty SVG-tiedostomuodon
    edellytysten pohjalta (@Pauli, 25.11., "The SVG reflects the structures of `Map`").
  - Katkojuoste on SVG:ssä yksi polku katkokuvioineen (`stroke-dasharray`, `stroke-dashoffset`), ja toistosijoitus on
    ryhmä, jossa kussakin asemassa on `<use>` glyyfin jaettuihin muotoihin. Asetus lukijalle, joka ei osaa täyttää
    aluetta kuviolla, kirjoittaa myös katkojuosteet katko kerrallaan, ja sen teksti dialogissa kertoo sen (@Pauli,
    25.11., kysymys 7, "The runs of dashes and the repeated placements in SVG").
  - SVG-vienti on kaksi tikettiä. Tämä on niistä ensimmäinen: `Map_Svg` uuteen deviin SVG:n koodauksella, ja sen
    testit tarkistavat SVG:n Chromiumissa Skian vaiheen 2 piirtoa vastaan. Toinen on vektoritiedostojen yhteinen
    rakenne `Map`in sisältöineen, ja se kirjoitetaan tämän jälkeen (@Pauli, 25.11., "The two tickets of the SVG
    export").
  - SVG:n koodaus on NotPurplePenin `Map_Svg`:ssä, joka tulee uuteen deviin: `Svg_GraphicsTarget` antaa koodauksen,
    joka kirjoittaa vaiheen 2 läpinäkyvyysryhmät `SvgDocument`iin. `Map_Svg`:n palettipinoa edeltävät rakenteet
    väistyvät palettipinon käsitteiden tieltä, ja muut osat ja niiden testit jäävät (@Pauli, 24.11., "The place of the
    SVG encoding").
  - Uusi dev rakentuu vahvasti palettipinolle (@Pauli, 24.11.). Uudessa basewithfixesissä ei ole korjausta
    `fix/overlapping-patterns`, `feature/multiply-blending` jää pois, ja `Map_Svg` tulee tässä tiketissä ilman haaran
    `feature/svg-target` historiaa (@Pauli, 25.11.).
  - PDF- ja SVG-viennillä on sama muoto, ja kumpikin kantaa `Map`in sisällön, jonka lippu voi jättää pois. SVG tehdään
    ennen PDF:ää (@Pauli, 25.11.). Ohjelmalla ei ole käyttäjiä (@Pauli, 25.11.).
  - Päällepainatustila valitsee sekoitustilan kaikissa kanavissa (@Pauli, 23.11.). Skian koodaus laajentaa
    katkojuosteet ja toistosijoitukset, ja niiden abstraktiot saavat oman tiketin, jotta piirron vaihtumisen ja
    abstraktioiden siirtämät kuvat tarkistetaan erikseen (@Pauli, 24.11.). Alueryppäät ja niiden unionit ovat
    välikerroksen johdoksia, samat kaikille kanaville (@Pauli, 24.11.).
  - SVG-työn päätökset ([SvgExportDesign.md](../../SvgExportDesign.md)): viivoitukset ja säännölliset aluekuviot ovat
    kuviotäyttöjä, ja asetus "Draw area patterns as separate shapes" piirtää ne elementti ja viiva kerrallaan
    lukijalle, joka ei osaa täyttää aluetta kuviolla (@Pauli, 6.11.). Kullakin symbolilla ja värillä on oma kuvion
    määrittely (@Pauli, 12.11.). Asetus "Draw area patterns as separate shapes" piirtää kunkin alueen oman kuvion,
    jotta Scribus ei menetä mitään (@Pauli, 13.11.).
- **Toteutus** (haara `feature/svg-encoding`, 595344c55, juurtuu haaraan `dev` (b0221bdff), ei yhdistetty):
  - 36c21261d tuo SVG-työn osat, jotka jäävät, sellaisinaan tilasta 1088d1295 (kriteeri "Tuonti"). Sen viesti
    luettelee ne 86 haaran `feature/svg-target` committia, joiden työn se tuo, ja kertoo, miten kukin ristiriita haaran
    `dev` kanssa ratkesi. Vanha palettivärien polku karttakoodissa, b217b9ddd, 711e089f9 ja `feature/multiply-blending`
    eivät tule (kriteeri "Mikä ei tule"). Devin Skian renderöintitestien tapaukset tulevat jaettuun kirjastoon
    (`RenderingTestCases`).
  - 943a951d7 kirjoittaa palettivärit SVG:n koodauksella (`SvgEncoding`). `Svg_GraphicsTarget` antaa koodauksen
    (`IPaletteStackEncodingProvider`), ja koodaus kirjoittaa kunkin läpinäkyvyysryhmän `SvgDocument`iin:
    - palettivärin ryhmän (`data-c`) värinsä C, peittävyytensä ja sekoitustilansa kanssa, symbolimäärittelyn ryhmän
      (`data-s`) ja kunkin palettiväripeiton symbolin avaimin (`data-k`) ja peittoprototyypin paikkoineen (`data-g`);
    - leikkausobjektit piirron resoluutiolla täyttösääntöineen tai kynineen: katkojuosteen yhtenä polkuna
      katkokuvioineen, siirretyn polun katkojuosteen yksittäisinä katkoina, glyyfin jaetut muodot kerran määriteltyinä
      ja `<use>`n kussakin sijoituksessa sekä toistosijoituksen ryhmänä, jossa kussakin asemassa on `<use>`;
    - viivoituksen ja säännöllisen leikatun aluekuvion kuviotäyttönä: peittoprototyypin määrittelynä ja kunkin
      palettileikkurin kokoonpanona, joka viittaa siihen leikkurin M:llä. Alueryppään kuviotäytön se kirjoittaa kerran
      leikkaukseen, jossa on kunkin alueen polku alueen oman täyttösäännön mukaan;
    - asetuksella erillisille muodoille (`TransparencyGroup.PatternsWithEachArea`) kunkin alueen oman peittoprototyypin
      laajennuksen alueen omaan leikkaukseen ja kunkin katkojuosteen katko kerrallaan.

    Palettipinoa edeltävät rakenteet väistyvät: värin ryhmät (`BeginColorRun`), objektinumerot (`data-o`),
    päällekkäisten alueiden haamut ja unionit (`DrawOutline`, `DescribeUnion`, `OverlappingAreas`) ja S-5:n toistuvat
    muodot. Ratatiedot kuvaavat kunkin rataobjektin sen avaimella (`npp:object key`). Geometriatarkistus (V-10) kuvaa
    palettivärit välikerroksesta (`CallGeometryRecorder` antaa koodauksen). Vertailutapauksen viitekuva on Skian
    koodauksen piirto tapauksen tallenteesta reunanpehmennetyin leikkauksin (`Skia_GraphicsTarget.AntiAliasesClips`).
    `SvgEncodingTests`, `AreaPatternTests` ja `CourseSvgStructureTests` tarkistavat rakenteet välikerros oraakkelinaan.
  - e9d66b9e9 nimeää asetuksen tunnisteet (`DrawAreaPatternsAndDashesAsSeparateShapes`) ja muuttaa sen tekstin
    muotoon "Draw area patterns and dashed lines as separate shapes" `UIText.resx`:ssä ja sen 27 käännöksessä.
    Resurssin avain (`CreateSvgCourses_checkBoxDrawAreaPatternsAsSeparateShapes_Text`) ja dialogin kontrollin nimi
    pysyvät.
  - 013cbb70d tallentaa SVG-vertailun viitekuvat: 68 siirtyy, ja `suo`, `suo2` ja `hakolaoverprinting_overprinted`
    saavat ensimmäisensä. bd0c94c3f tallentaa SVG-viennin baselinet, ja 6e5aaab61 selainten tarkistuksen luvut, jotka
    siirtyvät. c04f1fb49 tallentaa kuvaviennin baselinet, jotka Skian JPEG-kooderi siirtää (keräävä ajo 45627123574):
    `create1`:n `Course 1` 145 pikselissä ja `create4`:n ja `create5`:n `Course 2` kumpikin 125 pikselissä, kuten haara
    `feature/svg-target` mittasi.
  - 1ca7a4ab3: Skian piirtokohde päättää, piirtääkö sen koodaus kuviosiveltimin
    (`Skia_GraphicsTarget.SupportsPatternBrushes`), joten vaihe 2 ei kysy sitä piirtokohteelta. Testi
    `PaletteStackTests.Pass2DoesNotCallTheDrawingCodeOfTheSymbols` löysi kyselyt bd0c94c3f:n täydessä ajossa.
  - 969f20236: renderöintitestit rekisteröivät Roboto-fontit jokaisessa luokassa, joka piirtää niillä tekstiä
    (`RenderingTests.RegisterRobotoFonts`), ja `FixedFontSetTests` rekisteröi ne uudelleen tyhjennettyään yksityiset
    fontit. bd0c94c3f:n täydessä ajossa `RobotoTest` erosi baselinestaan 774 tekstien pikselissä.
  - 595344c55 lisää rakennetestin peittoprototyypin paikasta sisäkkäisen yhdistelmän osamäärittelyssä.
  - Istunnon valinnat ovat Record.md:n kohdassa "The choices of the session in the implementation of ticket 030", ja
    kuvaus [prs/030-svg-encoding.md](../prs/030-svg-encoding.md) antaa muutokset ja mittaukset kuvittain.
  - Paikallinen ajo (`../../SvgDevLoop/run-svg-tests.sh`, Linux, Playwrightin Chromium): vertailun 196 tapausta ovat
    toleranssissa viitekuviinsa nähden, eikä geometriatarkistus löydä pistettä tai pituutta sallitun ulkopuolelta.
    Selainten tarkistuksessa tämän koneen WebKit aikakatkaistiin dokumenteissa `LordHill`, `LordHill11` ja
    `punchboxbug`, jotka silmukan kone piirsi.
  - SVG-silmukka kohdassa c04f1fb49 (ajo 45630366944): 881 tapausta meni läpi, 0 epäonnistui, 2 odottaa kutsuja, joita
    piirtokohde ei koskaan noudata, ja 16 on erotettu selaimelle. Geometriatarkistus luki 196 tapauksen 137 911
    piirtoa, eikä yksikään ollut sallitun ulkopuolella (enintään 0,993 sallitusta, `LordHill`). Tilan 1088d1295
    aikainen silmukka 43563468407 antoi 868, 0, 2 ja 16. Odottavat tapaukset ovat samat, `clouds` ja `clouds11`, jotka
    odottavat nyt nollan levyistä viivamuotoa (`StrokedShape`) eivätkä kutsua `DrawPolyline`, ja samoin selaimelle
    erotetut 16 dokumenttia. Kukin selain vertaa 218 dokumenttia, kun se vertasi 215:tä: `suo`, `suo2` ja
    `hakolaoverprinting_overprinted` ovat uusia. Firefoxin luvut dokumenteissa `teanwest` ja `teanwest11` siirtyivät
    32 165:stä ja 32 167:stä 32 198:aan (6e5aaab61).
  - Täysi ajo kohdassa c04f1fb49 meni läpi (`wip/linux/svg-encoding` kohdassa 8a3c46688, valitsimella `--base dev`:
    Tests 45630399861, Build 45630399925). Ryhmien lokien mukaan kaikki testit ajettiin ja menivät läpi: Skia
    (`Map_Skia.Tests` 820, `Map_Svg.Tests`in `CourseSvgBaselineTests` 12, Graphics2D 23, ViewModelit 135, TestUtil 2),
    MapModel 423, PurplePen 1 290, PDF 134, WPF 76 ja PdfConverter 7 sekä projektiot 3 241 (189 ohitettu). Windowsin
    koonti meni läpi ilman virheitä, ja Linuxin koepaketit (AppImage, deb ja rpm) julkaistiin (`trial-svg-encoding`).
  - Täysi ajo kärjessä 595344c55 (`wip/linux/svg-encoding` kohdassa 7d7311595: Tests 45632793075, Build 45632792879)
    epäonnistui ryhmässä PurplePen testissä `ExportXmlTestMapExchangeV3`, 1 testi 1 290:stä. Testattu koodi on sama
    kuin kohdassa c04f1fb49, koska 595344c55 muuttaa vain tiedostoa `SvgEncodingTests.cs`, eikä testi ole kaatunut
    muissa ajoissa. Todennäköinen syy on vertailun aikaleimakaava (`ExportXmlVersion3.TestFileExceptionMap`), joka
    vaatii 4–7 desimaalia, vaikka `XmlConvert` jättää loppunollat pois. Korjaus (`fix/xml-timestamp-timezone`) on
    3.12. alkaen haarassa `base` ja sen kautta haarassa `dev` (68b3fa252). Windowsin koonti ja SVG-silmukka kärjessä
    (45632754426) menivät läpi, ja koepaketti on kärjestä.
  - Täysi ajo kärjessä uuden devin päällä meni läpi (`wip/linux/svg-encoding` kohdassa 0fb3bf262 = `dev` 68b3fa252 ja
    595344c55, valitsimella `--base dev`: Tests 47126087786, Build 47126087846). Ryhmien lokien mukaan kaikki testit
    ajettiin ja menivät läpi samoin määrin kuin kohdassa c04f1fb49: Skia (`Map_Skia.Tests` 820, `CourseSvgBaselineTests`
    12, Graphics2D 23, ViewModelit 135, TestUtil 2), MapModel 423, PurplePen 1 290, PDF 134, WPF 76 ja PdfConverter 7
    sekä projektiot 3 241 (189 ohitettu). Koepaketti 4.0.431.220 (AppImage, deb ja rpm) julkaistiin
    (`trial-svg-encoding`).
  - SVG-silmukka kärjessä (`svg/svg-encoding` kohdassa 4066431e0 = `base` 501e1ed92 ja 595344c55, ajo 47126161957):
    882 tapausta meni läpi, 0 epäonnistui, 2 odottaa kutsuja, joita piirtokohde ei koskaan noudata (`clouds` ja
    `clouds11`), ja 16 on erotettu selaimelle. Edelliseen kärjen silmukkaan (45632754426) nähden mikään testi ei
    muuttanut tulostaan, eikä mikään SVG tai mittaus muuttunut. Geometriatarkistus luki 137 911 piirtoa, eikä yksikään
    ollut sallitun ulkopuolella (enintään 0,993 sallitusta, `LordHill`). Tapauksia on yksi enemmän kuin kohdan
    c04f1fb49 silmukassa, koska 595344c55 lisää testin.
  - bd0c94c3f:n täysi ajo (Tests 45627101205, Build 45627100898) epäonnistui ryhmissä Skia
    (`Pass2DoesNotCallTheDrawingCodeOfTheSymbols`, `Roboto`) ja PurplePen (`BitmapCreation1`, 4 ja 5), ja 1ca7a4ab3,
    969f20236 ja c04f1fb49 vastaavat niihin. bd0c94c3f:n silmukassa (45626960318) Firefoxin `teanwest` ja `teanwest11`
    epäonnistuivat, ja 6e5aaab61 tallentaa niiden luvut.
  - Viitekuvien siirtymät (68 kuvaa, 407 377 pikseliä; pikseli voi siirtyä useammassa vaiheessa): uuden devin vanha
    piirto siirtää tilan 1088d1295 viitekuviin nähden 383 343 pikseliä. Koodaus siirtää 22 907: `LordHill` ja
    `LordHill11` 11 429 kumpikin, koska vanha piirto ei sovella palettivärin 201 'Purple' peittävyyttä 0,8 (tiketin
    010 syy 1), ja muut viivojen laajennusten reunoilla ja `frametext1`:n kehyksessä (syy 3). Alueryppäät siirtävät
    2 531 unioneissa ja niiden reunoilla (tiketti 028). Vanhan polun vektorisiveltimet eivät siirrä yhtään, koska
    tilan 1088d1295 viitekuvat piirsivät kartan kuviot elementti kerrallaan. Kuvaus antaa kunkin kuvan pikselit
    vaiheittain ja uuden devin commitit, jotka siirsivät saman kartan alueen Skian baselinea.
  - SVG-viennin baselinet muuttuvat rakenteen ja rataobjektien avainten mukana. Symbolimäärittelyn tietue luettelee
    palettivärit, joissa koodaus kirjoittaa sen: Madrona Permanent11:n symboli 23 ei enää luettele väriä 160, jossa
    vienti ei piirtänyt siitä mitään. printarea2:n värillä Red ei ole päällepainatusta, koska uusi dev merkitsee
    Mapper-värin päällepainetuksi vain, jos värillä on spottimäärittely (tiketti 001).
  - Toimitettava sovellus: SVG-vienti on Tiedosto-valikossa (`MainWindow.axaml`: `NativeMenu`, jonka `NativeMenuBar`
    näyttää myös Windowsissa ja Linuxissa; komento `CreateCourseSvgCommand`) ja dialogissa `CreateSvgCoursesDialog`.
    Koepaketin deb (c04f1fb49) kantaa ne, valikon tekstin avaimen, asetuksen uuden tekstin ja `Map_Svg.dll`:n
    koodauksineen; se on tarkistettu paketin kokoonpanojen merkkijonoista. Vientiä koepaketin käyttöliittymästä ei ole
    kokeiltu, ja se odottaa @Paulia. Kokeiltava paketti on 4.0.431.220 (0fb3bf262).
- **Speksi:** [Specification.md](../Specification.md), luku 04: "Pass 2 and the transparency groups", "The encodings
  and the channels", "The SVG channel" ja "The drawn objects and the files". Luku 03 antaa johdokset ja
  kanavamuunnokset. Nimet ovat [sanastossa](../Glossary.md).
- **Nykytila:**
  - `dev` (b0221bdff, sama puu kuin `dev-next`in a777b4aab): ei `Map_Svg`:tä eikä SVG-vientiä. Palettivärit piirtyvät
    vaiheella 2 piirtokohteelle, joka antaa koodauksen (`Skia_GraphicsTarget`), ja muille vanhalla piirrolla
    (`DrawColor`). Testien työnkulun ryhmä Skia ajaa `CourseSvgBaselineTests`in, kun projekti `Map_Svg.Tests` on
    koonnissa, ja SVG-silmukan työnkulku (`svg.yml`) on mukana.
  - SVG-työ tilassa 1088d1295: 100 committia vanhan basewithfixesin tilasta 7d2699b06, joista 10 on jo uudessa
    devissä basewithfixesin kautta: glyyfit muotoilluissa paikoissaan alikuvapisteen tarkkuudella ja niiden siirtämät
    baselinet, fonttidatan lukko ja puuttuva järjestelmäfontti. `Map_Svg`:ssä on 16 lähdetiedostoa (5 092 riviä) ja
    `Map_Svg.Tests`issä 39 lähdetiedostoa (10 303 riviä) sekä fontit ja skriptit. Viitekuvia on 193 (`svg_reference`)
    ja viennin baselineja 27 (`svg_export`). Tilan 3b5c7b7eb SVG-silmukka (43563468407): 868 tapausta meni läpi, 0
    epäonnistui, 2 odottaa kutsuja, joita piirtokohde ei koskaan noudata, ja 16 on erotettu selaimelle.
  - Vanha palettivärien polku: `Map.DrawColor` avaa rakenteen säilyttävälle piirtokohteelle värin ryhmän
    (`BeginColorRun`) ja objektin (`BeginObject`) ja kuvaa päällekkäisten alueiden unionin (`DrawOutline`,
    `DescribeUnion`). Päällepainatusväri sekoitetaan ryhmällä `mix-blend-mode:darken`, ja muut sekoitustilat ovat
    kutsuja, joita piirtokohde ei koskaan noudata. Karttakoodi piirtää vektorisiveltimen piirtokohteelle aluekuviot ja
    viivoitukset siveltimillä (`GraphicsUtil.PatternBrushesAreVectors`). Elementti kantaa objektinumeronsa (`data-o`),
    ja S-5 määrittelee kerran katkelmat, joiden teksti toistuu.
  - Koeyhdistäminen (`git merge-tree`) tilasta 1088d1295 haaraan `dev-next`: ristiriidat ovat kymmenessä
    kooditiedostossa (`Map.cs`, `SymDef.cs`, `GraphicsUtil.cs`, `OverlappingAreas.cs`, `CourseLayout.cs`,
    `MapDisplay.cs`, `RenderingTests.cs`, `RenderingUtil.cs`, `MainWindowViewModel.cs` ja `Directory.Packages.props`)
    ja 48 kuvassa.
  - Scribus 1.6.3 (tämän koneen paketti) leikkaa leikkauspolulla parillisuussäännöllä myös silloin, kun polulla on
    `clip-rule:nonzero` tai ei sääntöä: kahden päällekkäisen neliön yhden polun leikkaus jätti neliöiden yhteisen
    osan tyhjäksi. Inkscape 1.4 noudattaa sääntöä. Ryppään unioni tarvitsee nonzero-säännön (tiketti 028).
  - Toistuvien rakenteiden kokeet tämän koneen lukijoilla:
    - Chromium (Playwrightin headless shell 1243) ja Inkscape 1.4 piirtävät oikein markerit polun kaikkiin
      kärkipisteisiin (`orient="auto"`), nollan pituiset katkot pyöreillä päillä pisteinä ja katkokuviot
      (`stroke-dasharray`, `stroke-dashoffset`), myös ryhmän skaalauksen alla.
    - Scribus 1.6.3 piirtää markerin vain polun alkuun ja loppuun. Katkokuvion pituudet se lukee pisteinä (pt) eikä
      käyttäjäyksikköinä: millimetreinä kirjoitettu kuvio 3 2 tuli noin 1,7 mm:n jaksolla. Viennin rakenteessa, jossa
      sisältö on 0,001 mm:n askelina skaalauksen alla, katkoviivat ja pisteviiva tulivat yhtenäisinä.
    - `<use>` muunnoksineen piirtyy oikein kaikissa kolmessa.
  - Palettileikkurin kokeet (viiva, katkoviiva ja ympyrä kolmella tavalla):
    - Omina elementteinään kaikki kolme lukijaa piirtävät muodot. Scribusissa katkoviivan jakso on väärä kuten yllä.
    - Värillä täytetty suorakulmio maskin (`<mask>`) alla, jossa muodot ovat valkoisina: Chromium ja Inkscape 1.4
      piirtävät muodot, myös viivan ja katkoviivan. Scribus täyttää koko suorakulmion.
    - Sama suorakulmio leikkauspolun (`clipPath`) alla: Chromium ja Inkscape piirtävät ympyrän ja täytetyn
      suorakulmion, mutta eivät viivaa, koska leikkauspolku ottaa lapsistaan vain geometrian ilman kynää. Scribus
      täyttää koko suorakulmion.
    - Osumatesti Chromiumissa (`document.elementFromPoint`): omina elementteinään kohdan alla on symbolin oma
      elementti ja sen avain (`data-k`). Maskin alla kohdan alla on värin suorakulmio, myös siellä, missä mitään ei ole
      piirretty. Leikkauspolun alla on värin suorakulmio leikkauksen sisällä.
  - Aiemman litistystyön vaihe 0 (`../../Flattening/Measurements.md`, `../../Flattening/reviews/phase-0.md`, 16.11.):
    - Skian polkuoperaatiot eivät leikanneet koko karttaa 480–1 800 sekunnissa yhdessäkään kartassa. Yksin ajettuna
      `LordHill.ocd`:n leikkaus päättyi 860 sekunnissa: 9 operaatiota 40:stä ei antanut tulosta, ja 62 %:lla
      musteen näytteistä ei ollut palaa.
    - Operaation aika seuraa sen kahden polun kokoa eikä niiden yhteistä aluetta.
    - 5–10 mm:n ruuduissa leikkaus vie sekunteja tai minuutteja, mutta 0,4–13,7 % leikkausoperaatioista ei anna
      tulosta tai antaa väärän tuloksen.
    - `teanaway.omap`issa 34 värin 35:stä on päällepainatusvärejä, ja paloja tulee 10 mm:n ruuduissa 39 526. Kuvion
      elementtien leikkauksia on 607 353.
    - Katselmointi: koko sivun jako, jossa jokainen peittävä väri leikkaa kaiken alleen jäävän, koostuu juuri niistä
      operaatioista, jotka epäonnistuvat. Rakenne, jossa vain sekoittuva väri leikataan alempia värejä vasten ja
      peittävä väri pysyy kokonaisena piirtojärjestyksessään, tarvitsee vain leikkauksen (`Intersect`) ja vain
      sekoittuville väreille. Sitä ei ole mitattu.
- **Vanha työ:** `feature/svg-target` (1088d1295) ja [SvgExportDesign.md](../../SvgExportDesign.md). Sopii: kriteerin
  "Tuonti" osat sekä vertailu, toleranssi, geometriatarkistus ja silmukka, joiden vertailukohta on jo Skian piirto. Ei
  sovi: vanha palettivärien polku (ks. "Nykytila"), koska vaihe 2 ei kutsu symbolien piirtokoodia.
- **Ratkaisut** (istunnon valinnat, jotka @Pauli hyväksyy tiketin kanssa):
  - Osat tulevat uusina committeina haaraan, joka juurtuu haaraan `dev`: ensin osat, jotka jäävät, sellaisinaan
    tilasta 1088d1295 ilman vanhaa palettivärien polkua, ja sitten koodaus. Commitin viesti luettelee haaran
    `feature/svg-target` commitit, joiden työn se tuo, kuten yhdistämisen viesti luettelee commitit. Näin haara ei tuo
    korjausta `fix/overlapping-patterns` eikä haaraa `feature/multiply-blending`.
  - Jaetut muodot viitataan aina, myös glyyfi, joka sijoitetaan kerran, ja yhden ympyrän glyyfi: viittaus heijastaa
    sitä, että muodot kuuluvat symbolimäärittelyyn, ja speksin luvun 04 mukaan "The drawn objects do not copy what the
    structure of `Map` lets them refer to." Vanha S-5 jätti kerran löytyneen katkelman ja ympyrän paikalleen
    tiedoston koon vuoksi. Ero näkyy asetuksella erillisille muodoille, joka kirjoittaa aluekuvion jokaisen
    elementin omaksi elementikseen: Madrona Permanent11:n viennissä on 20 732 yhden ympyrän pistettä, jotka vanha S-5
    kirjoitti ympyröinä paikoillaan (`<circle>`, keskimäärin 53 merkkiä objektinumeroineen; tiedosto 1 439 157
    tavua). `<use>` muunnoksineen on noin 17 merkkiä pidempi kuin ympyrä ilman objektinumeroa, joten tiedosto kasvaa
    noin 0,35 Mt verrattuna siihen, että pisteet olisivat ympyröinä.
  - Asetuksella "Draw area patterns as separate shapes" kukin alue kirjoittaa oman kuvionsa, päätöksen 13.11.
    mukaisesti. Sen peruste pätee edelleen: Scribus leikkaa parillisuussäännöllä, joten ryppään unioni, joka tarvitsee
    nonzero-säännön, jättäisi Scribusissa alueiden yhteiset osat ilman kuviota. Kuvio kertautuu vain alueiden yhteisissä
    osissa. Vaihe 2 antaa asetuksen ryhmälle (`TransparencyGroup.PatternsWithEachArea`, ehdotettu nimi, asetuksesta
    `RenderOptions.patternsWithEachArea`). Oletustilassa kuviotäyttö on kerran unionissa kuten muissa kanavissa.
  - `IStructuredGraphicsTarget.PatternBrushesAreVectors` jää: `MapDisplay` kytkee sen perusteella kuviosiveltimet
    viennissä päälle myös tulostettaessa, ja koodaus saa ne ryhmän asetuksena (`TransparencyGroup.UsePatternBrushes`).
    Vektorikuvio ei ole koskaan liian karkea, joten SVG:n koodaus ei kysy sitä (`PatternTile.IsTooPixelatedAt`).
  - `data-k` on symbolin avaimen tekstimuoto, ja `data-s` ja `data-c` pysyvät. Ratatietojen muodon versio pysyy 1:nä,
    koska yksikään julkaisu ei ole kirjoittanut ratatietoja (SvgExportDesign.md, "Course data").
  - Symbolin palettiväripeitto, jolla on useampi elementti, on ryhmä, jolla on symbolin avain (`data-k`). Näin
    tiedoston hierarkia heijastaa palettiväripeittoa (`SymbolCoverage`). Yhden elementin peitossa elementti kantaa
    avaimen, kuten vanha siistiminen taittaa yhden lapsen ryhmän lapseensa.
  - Asetuksen erillisille muodoille teksti "Draw area patterns and dashed lines as separate shapes" ja tunniste
    `DrawAreaPatternsAndDashesAsSeparateShapes` kertovat, mitä asetus tekee, eivätkä nimeä lukijaa (päätös 6.11.).
  - Peittoprototyypin paikka (`data-g`) on viittaus, eikä kuviotäytön viittaus `<pattern>`-määrittelyyn
    (`fill="url(#…)"`) korvaa sitä: speksin luvun 04 mukaan uudelleenkäyttö ja linkki ovat eri viittauksia. Alueryppään
    kuviotäyttö kuuluu kaikille ryppään alueille, joten se kantaa niiden kaikkien avaimet. Välilyönnein erotetun listan
    löytää CSS:n valitsin `[data-k~="…"]`, myös selaimen DOMin haussa (`querySelectorAll`).
  - Nimet `SvgEncoding`, `data-k`, `data-g` ja `TransparencyGroup.PatternsWithEachArea` ovat sanastossa.
- **Luonnoksen kysymykset:** 6 ratkesi päätöksellä "The two tickets of the SVG export" ja 7 päätöksellä "The runs of
  dashes and the repeated placements in SVG" ja 8 päätöksellä "The two forms of the SVG" (25.11.). Valintaa ohjasi
  myös mahdollisimman suoraviivainen sekoitusvärien litistys (@Pauli, 25.11., "The flattening of the blend colors
  and the form of the SVG").
- **Rajaus:**
  - Unionimuoto ja kynänjälki `Map`in kanavamuunnoksena ovat oma tikettinsä tämän jälkeen (kysymys 8).
  - Vektoritiedostojen yhteinen rakenne `Map`in sisältöineen ja lippu, joka jättää sen pois, ovat oma tikettinsä
    unionimuodon tiketin jälkeen. PDF:n koodaus on oma tikettinsä sen jälkeen.
  - Piirtotilat (värierottelut, musteiden simuloima päällepainatus ja musteittainen B) ja yksi palettipino kaikille
    kartoille ovat omat tikettinsä. Läpinäkyvyyden litistys ei kuulu tähän.
  - `feature/multiply-blending` ei tule, koska päällepainatustila korvaa sen.
- **Testit:**
  - Paikallisesti `../../SvgDevLoop/run-svg-tests.sh <worktree> <tulokset>` Linuxilla Chromiumin kanssa, ja selainten
    tarkistus myös Firefoxilla ja WebKitillä. `Map_Skia.Tests` ajetaan kuten Handover.md:n kohta "Local tests" kertoo.
  - SVG-silmukka: `../../SvgDevLoop/push-svg-loop.sh <worktree>` rakentaa haaran `svg/svg-encoding` basen ja haaran
    yhdistämisenä ja ajaa silmukan, ja tulokset tulevat haaraan `svg-results/svg-encoding`. Puuttuvat viitekuvat
    tulevat tulosten kansiosta `references/`.
  - Piirto muuttuu, joten täysi ajo tehdään kansiosta `doc/devdocs/PaletteStack` keräävän ajon kanssa:
    `tools/push-wip.sh --collect --base dev <klooni> feature/svg-encoding`.
- **Haara:** `feature/svg-encoding` juurtuu haaraan `dev` (b0221bdff). Täydet ajot tehdään haarassa
  `wip/linux/svg-encoding` valitsimella `--base dev`, ja SVG-silmukka haarassa `svg/svg-encoding`.
- **Aloitus kylmässä sessiossa:** lue järjestyksessä [../../Introduction.md](../../Introduction.md),
  [../README.md](../README.md), [../Handover.md](../Handover.md), speksin esipuhe ja luvut 01–04,
  [../Glossary.md](../Glossary.md), tiketit [010](010-palette-composition.md) ja [028](028-palette-cutter-patterns.md),
  [SvgExportDesign.md](../../SvgExportDesign.md):n luvut "The SVG target's core design", "Where the export lives",
  "Drawing a map's parts and a course part's layers apart", "Course data", "Baseline tests", "Area patterns as pattern
  fills", "Symbol reuse (S-5)" ja "Overlapping patterns, and a colour's layer",
  [../../SvgDevLoop/README.md](../../SvgDevLoop/README.md) sekä tämä tiketti.

**Erotetut alatehtävät**
<!-- Tästä tiketistä erotetut korjaukset ja ominaisuudet: tiketti, haara ja se, onko haara yhdistetty tämän tiketin haaraan -->
* SVG:n unionimuoto ja kynänjälki: oma tiketti, joka tehdään seuraavana tämän jälkeen (@Pauli, 25.11.), ei vielä
  kirjoitettu.
