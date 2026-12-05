# Vektoritiedostojen yhteinen rakenne `Map`in sisältöineen
**Kuvaus**
SVG- ja PDF-viennillä on sama muoto, ja kumpikin kantaa `Map`in sisällön kuten speksin luvun 04 itsensä kannatteleva
vektoritiedosto: Purple Pen voi joskus lukea `Map`in sisällön tiedostosta eikä tunnista sitä piirroksen geometriasta.
Tämä tiketti suunnittelee vektoritiedostojen yhteisen rakenteen ja tekee sen ensin SVG:lle. SVG-tiedosto kantaa kunkin
piirtämänsä `Map`in sisällön tietueina, jotka heijastavat `Map`in rakenteita, ja piirrosobjektien nykyiset viittaukset
(`data-m`, `data-c`, `data-s`, `data-k`, `data-g`) osoittavat näihin tietueisiin. Viennin lippu jättää sisällön pois.
PDF:n tiketti käyttää samaa rakennetta. Tiedoston avaaminen ei kuulu tähän (speksin luku 04).

**Hyväksymiskriteerit**

- [] Sisältö: tiedosto kantaa kunkin piirtämänsä `Map`in koko sisällön sivuista riippumatta: musteet (`Ink`),
  palettivärit (`SymColor`) palettijärjestyksessä mustekomponentteineen, peittävyyksineen, sekoitustiloineen ja
  päällepainatuksineen, symbolimäärittelyt (`SymDef`) osineen, symbolit (`Symbol`) symbolin avaimineen (`Symbol.Key`)
  ja ideaalimuotoineen, pohjakartat (`TemplateInfo`), mittakaavat, tulostusalue, georeferointi ja metriikka
  (`Map.UseEuclideanMetric`) (speksin luku 02, "The map and the ideal form"). Sisältöön kuuluu jokainen `Map`in kenttä,
  joka vaikuttaa piirtoon tai tunnistaa `Map`in osan. Muokkauksen ja piirron tila (`UndoMgr`, välimuistit, korostusten
  kynät) ei kuulu siihen. Ratakartta ja OCAD-pohjakartta ovat omia `Map`-olioitaan, joten sama koskee niitä.
  Sisältöön kuuluvat myös symbolin avainten laskurin viimeinen arvo, jotta luettu kartta ei anna poistetun symbolin
  avainta uudelleen (päätös "The symbol key"), symbolimäärittelyjen näkyvyys (`Map.IsSymdefVisible`), koska vaihe 1
  ottaa vain näkyvät symbolimäärittelyt, ja asettelutason kuvan data (`ImageBitmapSymbol.EmbeddedData`), vaikka
  piirros kantaa kuvan myös.
- [] Tietueet heijastavat `Map`in rakenteita: kukin `Map`in osa on yksi tietue, jonka nimi ja kentät seuraavat `Map`in
  luokkaa ja kenttiä. Osa, jota useampi osa käyttää, on yksi tietue, johon ne viittaavat kopioimatta sitä: esimerkiksi
  mustekomponentti viittaa musteeseen ja yhdistelmän osamäärittely symbolimäärittelyyn (speksin luku 04, "The drawn
  objects and the files"). Tietueet ovat XML-elementtejä metatietojen nimiavaruudessa (`npp:`) kuten nykyiset taulukot
  (F-3). Kunkin kartan sisältö on sen tietueen `npp:map` alla. Palettiväri on tietueessaan asemallaan
  palettijärjestyksessä kuten nyt, symbolimäärittely paikallaan `Map`in symbolimäärittelyjen luettelossa ja muste
  paikallaan `Map`in musteiden luettelossa, ja `data-s` saa symbolimäärittelyn paikan nykyisen ensimmäisen kirjoituksen
  järjestyksen tilalla. Piirretyn OCAD-pohjakartan tietue viittaa pohjakartan omaan `npp:map`-tietueeseen.
- [] Viittaukset: piirrosobjektien viittaukset osoittavat sisällön tietueisiin: `data-m` kartan tietueeseen, `data-c`
  palettivärin tietueeseen sen asemalla palettijärjestyksessä, `data-s` symbolimäärittelyn tietueeseen, `data-k`
  symbolin tietueeseen ja `data-g` peittoprototyypin paikkaan symbolimäärittelyn tietueessa. Kuvatason ja
  asettelutason objektit viittaavat samoin. Unionimuodon `data-u` ja osumakerros (`data-h`) pysyvät. Viittaus ei
  kopioi tietueen tietoa.
- [] Yhteinen rakenne: kunkin kartan sisältö on XML-puu, jonka `MapModel` kirjoittaa kanavasta riippumatta, ja
  vektoritiedosto kantaa sen kartan tietueen `npp:map` alla dokumentin juuressa `npp:document`. SVG kantaa juuren
  `<metadata>`-elementissä (SVG 1.1, luku 21). PDF:n tiketti kantaa samat puut upotettuna tiedostona (ISO 32000-1,
  7.11.4; `PdfDocument.AddEmbeddedFile` haarukan PDFsharpissa), ja viittaukset ovat siinä merkittyä sisältöä, kuten
  speksin luku 04 antaa (ISO 32000-1, 14.6). Kartan tietueen SVG:lle omat osat, kuten sivujen näkymät (`views`), eivät
  kuulu yhteiseen osaan. Kirjoittaja on `MapModel`in oma luokka kuten `OcadExport` ja `OpenMapperExport`, eikä `Map`in
  luokkiin tule metodeja. Rakenteen kuvaus kertoo tietueet, niiden kentät, viittaukset ja niiden vastineet SVG:ssä ja
  PDF:ssä.
- [] Luvut: sisällön liukuluvut, myös paperikoordinaatit, ovat lyhimpiä desimaalilukuja, jotka luetaan takaisin samaksi
  floatiksi (`SvgNumbers.FormatShortest`), jotta tietue kantaa `Map`in arvon sellaisenaan. Piirroksen luvut pysyvät
  0,001 mm:n askelina (S-1).
- [] Lippu: viennin asetus jättää `Map`in sisällön pois (@Pauli, 25.11., "The form of the vector files"). Oletuksena
  sisältö kirjoitetaan. Ilman sisältöä tiedostossa ovat viittaukset ja tietueiden tunnistavat kentät kuten nyt (M-8).
  Asetuksen teksti on `UIText.resx`:ssä ja sen 27 käännöksessä, ja asetus säilyy kuten viennin muut asetukset (A-6).
  Lippu tarvitaan: Mapper kirjoittaa testikartan `ShorelineCC_Dec2018.omap` koko sisällön (3 794 objektia, 194
  symbolia) XML:nä 1,39 MB:iin, kun siitä viety ratasivu (`printarea2`, Course 1) on baselinena 0,83 MB, ja tiedosto
  rataa kohden toistaa sisällön.
- [] Testit (@Pauli, 5.12., kysymys 1, vaihtoehto 1): testien lukija lukee sisällön takaisin uuteen `Map`iin. Kunkin
  renderöintitapauksen (`MapRenderingTestCases`) kartta kirjoitetaan, luetaan ja piirretään Skian koodauksella
  (`SkiaEncoding`), ja piirron on oltava pikselilleen sama kuin alkuperäisen kartan piirto samassa ajossa. Osat, jotka
  eivät piirry (symbolien avaimet, nimet, pohjakartat, mittakaavat, tulostusalue ja georeferointi), verrataan suoraan
  alkuperäisiin. Luetusta kartasta kirjoitettu sisältö on tavulleen sama kuin alkuperäinen, mikä tarkistaa lukijan.
  Sovellus ei saa lukijaa, joten tiedoston avaaminen jää epicin ulkopuolelle, ja lukija on sen pohja. Kierros on
  `Map_Skia.Tests`in `RenderingUtil.VerifyTestFile`ssa OCAD-kierroksen rinnalla, ja lukija on samassa projektissa,
  jolle `InternalsVisibleTo` jo avaa `MapModel`in `XmlInput`in. SVG:n testi tarkistaa, että SVG:n metatiedot kantavat
  saman puun, jonka kirjoittaja antaa. Lisäksi rakennetestit tarkistavat ilman selainta kunkin tietuelajin kentät ja
  kunkin viittauksen kohteen (V-1, V-7), ja kaksi vientiä antavat samat tavut (V-4).
- [] Kuvat ja baselinet: piirto ei muutu, joten renderöintien baselinet ja SVG-vertailun viitekuvat eivät siirry.
  SVG-viennin tekstibaselinet (`src/TestFiles/svg_export`) siirtyvät sisällön mukana, ja tiketti kertoo niiden koon
  muutoksen (V-5). Sisällön kuvadata korvautuu baselineissa SHA-256-tiivisteellä kuten fonttien ja kuvien data nyt
  (`src/TestFiles/svg_export/README.md`). Siirtyneet baselinet tallennetaan @Paulin luvalla, jonka hän antaa
  hyväksyessään tiketin.
- [] Ajot: täysi ajo menee läpi (`wip/linux/vector-file-structure` valitsimella `--base dev`) ilman keräävää ajoa,
  koska piirto ei muutu ("A full run without a collecting run"). SVG-silmukka menee läpi.
- [] Toimitettava sovellus: asetus on Avalonian SVG-dialogissa (`CreateSvgCoursesDialog`), ja haaran koepaketista
  viety SVG kantaa sisällön.

**Lisätiedot**
- **Hyväksytty** (@Pauli, 5.12.): luonnos hyväksyttiin tiketiksi istunnon valintoineen, ehdotettuine nimineen ja
  luvalla tallentaa baselinet, jotka se siirtää. Haara on `feature/vector-file-structure`, ja se juurtuu `dev`iin.
  @Pauli: "toteuta se parhaasi mukaan ja ratkaise kysymykset itse, jos ratkaisuilla ei ole kohtuuttomia ja
  korjaamattomia kerrannaisvaikutuksia".
- **Nykytila.** SVG:n metatiedot (`SvgDocument.WriteMetadata`, tiketin 030 kriteeri "Metatiedot") ovat
  `npp:document version="1"`, ja siinä kunkin kartan tietue `npp:map` (numero, nimi, näkymät) georeferointeineen,
  palettivärien taulukko `npp:color` (asema, nimi, CMYK-arvot, päällepainatus), symbolimäärittelyjen taulukko
  `npp:symbol` (numero, tunnus, nimi, palettivärit) sekä radan tiedot `npp:course`, `npp:control` ja `npp:object`.
  Taulukot syntyvät piirron kulkiessa: `SvgDocument` kirjaa palettivärin ja symbolimäärittelyn, kun se kirjoittaa
  niiden ensimmäisen piirrosobjektin (M-7). Tiedostossa ei ole palettivärien mustekomponentteja, peittävyyttä eikä
  sekoitustilaa, symbolimäärittelyjen parametreja, symbolien ideaalimuotoja eikä pohjakarttoja, mittakaavoja,
  tulostusaluetta tai metriikkaa. SVG:n lukijaa ei ole (`../../SvgTargetRequirements.md`, "Purpose and scope").
- **Lukijan pohja.** Sovelluksessa ei ole SVG:n jäsennintä eikä SVG-kirjastoa. XML:n jäsentäminen on valmiina:
  `MapModel`in sisäinen `XmlInput` käärii .NETin `XmlReader`in, ja `OpenMapperImport` lukee sillä Mapperin XML-kartan
  `Map`iin. `InternalsVisibleTo` avaa `XmlInput`in nyt projekteille `Test_MapModel` ja `Map_Skia.Tests`. Lukija käyttää
  sitä, joten apuluokasta ei tule kolmatta kopiota. Upstreamilla on jo kaksi kopiota
  (`src/MapModel/MapModel/XmlInput.cs` ja `src/PurplePenCore/XmlInput.cs`, 92 eroavaa riviä), mutta niiden yhdistäminen
  ei kuulu tähän. Kirjoittaja käyttää `XmlWriter`ia kuten `OpenMapperExport`. Tapahtumatiedosto (`.ppen`) on
  sovelluksen oma esimerkki samasta: kukin `StorableObject` kirjoittaa ja lukee oman elementtinsä metodiparilla
  (`WriteAttributesAndContent`, `ReadAttributesAndContent`), ja `EventDBTests` tarkistaa kierroksen vertaamalla luettuja
  olioita alkuperäisiin. Tässä metodipari jakautuu kirjoittajaan ja lukijaan, koska sovellus ei saa lukijaa (kriteeri
  "Testit"). `OpenMapperImport` muuntaa Mapperin mallin `Map`in malliksi, joten lukija jää todennäköisesti sitä
  pienemmäksi.
- **Päätökset, jotka sitovat tätä tikettiä** ([Record.md](../Record.md), "Decisions"):
  - "Self-supporting vector files" (20.11.): tiedosto kantaa mallin, piirrosobjektit ovat kytkettyjä mallin osiin
    eivätkä kahdenna sitä, mihin ne voivat viitata, ja Purple Pen lukee mallin tiedostosta. Avaaminen ei kuulu
    epiciin.
  - "The symbol key" (21.11.): itsensä kannatteleva vektoritiedosto kantaa symbolin avaimen.
  - "The future of `Map` and the SVG channel" (21.11.): `Map` ja SVG-kanava portataan TypeScriptille selaimeen, ja
    radat päivittyvät SVG-DOMin mutaatioina.
  - "The SVG reflects the structures of `Map`" (25.11.): SVG:n rakenne heijastaa `Map`in rakenteita mahdollisimman
    suoraan.
  - "The two tickets of the SVG export" (25.11.): tämä on toinen tiketeistä, uusi suunnittelu omine kysymyksineen, ja
    PDF:n tiketti käyttää samaa rakennetta.
  - "The form of the vector files" (25.11.): PDF- ja SVG-viennillä on sama muoto, kumpikin kantaa `Map`in sisällön, ja
    tarvittaessa lippu jättää sisällön pois.
  - "The SVG before the PDF" (25.11.), "The back-references of the drawn objects" (25.11.) ja "No users" (25.11.).
  - "The structure of the PDF of NotPurplePen" (24.11.): PDF:n ei tarvitse olla rakenteeltaan sama kuin OCADin PDF.
- **Valinnat, jotka istunto lukee päätöksistä.** Ne pätevät, ellei @Pauli ehdota muuta:
  - Koko sisältö sivuista riippumatta: `Map` on lähde, eikä vaihe 1 saa piirron suorakulmiota (speksin luku 01).
    Tiedosto kantaa `Map`in sisällön, joten lukija saisi siitä saman `Map`in eikä sivujen rajaamaa osaa. Lippu on keino
    pitää tiedosto pienenä.
  - Tietueet XML-elementteinä: piirrosobjektin viittaus `Map`in osaan ja DOM-mutaatiot tarvitsevat osat elementteinä,
    ja SVG 1.1 antaa metatiedot muiden nimiavaruuksien elementteinä (21.2).
  - Samat XML-puut PDF:ssä: vektoritiedostoilla on sama muoto.
  - Tietueet `Map`in luokkien mukaan: SVG heijastaa `Map`in rakenteita.
- **Istunnon valinnat** (sääntö "The session resolves matters"):
  - Tietueiden nimet seuraavat `Map`in luokkia: `npp:ink`, `npp:color`, `npp:symdef`, `npp:symbol` ja `npp:template`
    (ehdotetut nimet). Nykyinen symbolimäärittelyjen taulukko `npp:symbol` saa nimen `npp:symdef`, ja `npp:symbol` on
    symbolin (`Symbol`) tietue. Formaatin versio on 2, koska nimen merkitys muuttuu (F-3). Käyttäjiä ei ole, joten
    yksikään lukija ei rikkoudu.
  - Luvut lyhimpinä desimaalilukuina, jotka luetaan takaisin samaksi floatiksi, kuten tiketissä 029.
  - OCADin asetukset ja symbolien otsake (`OcadSetup`, `OcadSymbolHeader`) eivät ole sisältöä: speksin luvun 02
    luettelo ei sisällä niitä, ja `Map` säilyttää ne vain kirjoittaakseen OCAD-tiedoston takaisin.
  - Pohjakartan tietue kantaa tiedostonsa nimen ilman hakemistoa: absoluuttinen polku (`TemplateInfo`) kertoisi
    käyttäjän hakemistot eikä osoittaisi mihinkään toisella koneella. Piirretty pohjakartta on tiedostossa omana
    karttanaan tai kuvanaan.
  - Rakenteen kuvaus on tiedostossa `PaletteStack/VectorFiles.md` (ehdotettu nimi), Simplified Technical
    Englishillä.
  - Viittausten numerot: symbolimäärittely ja muste ovat paikallaan `Map`in luettelossa, ja palettiväri on asemallaan
    kuten nyt. Kun koko sisältö kirjoitetaan, ensimmäisen kirjoituksen järjestys ei enää heijasta `Map`ia.
  - Symbolin avainten laskuri on sisältöä: päätöksen "The symbol key" mukaan kartta ei käytä laskurin arvoja uudelleen,
    eikä suurin jäljellä oleva avain kerro poistettujen symbolien avaimia.
  - Asettelutason kuvan data on sisältöä, vaikka piirros kantaa kuvan: `Map` on lähde, ja piirroksen kuva voi olla
    koodattu uudelleen, koska häviöttömän kuvan tarvitsee vain antaa samat pikselit (F-2).
  - Kirjoittaja on oma luokkansa `MapModel`issa kuten upstreamin viejät (`OcadExport`, `OpenMapperExport`), ja lukija
    on testeissä kuten tuojat. `Map`in luokkiin ei tule metodeja, joten upstreamin koodi pysyy ennallaan.
  - Kierros on `RenderingUtil.VerifyTestFile`ssa OCAD-kierroksen rinnalla, joten se kattaa kaikki
    renderöintitapausten tarkistukset ilman uusia tapauksia.
  - Lippu tehdään, koska sisältö on mitatusti piirrosta suurempi ("Lippu" yllä).
  - Sisällön kuvadata on baselineissa tiivisteenä kuten muu upotettu data.
- **Rajaus:** PDF:n koodaus ja sisällön kantaminen PDF:ssä ovat PDF:n tiketissä. Tiedoston avaaminen ei kuulu epiciin.
  Läpinäkyvyyden litistys, piirtotilat ja yksi palettipino kaikille kartoille eivät kuulu tähän.
- **Kysymykset:** istunto kysyi ne yksi kerrallaan ennen kuin se suunnitteli loput ("Questions early").
  1. Miten testit tarkistavat, että tiedosto kantaa `Map`in sisällön: lukija testeissä ja kierros, vai odotettu teksti
     ilman lukijaa? Ratkesi 5.12.: @Pauli valitsi vaihtoehdon 1, lukijan testeissä ja kierroksen (kriteeri "Testit").

  Suunnitelmassa ei ollut muita kysymyksiä @Paulille: muut valinnat seuraavat päätöksistä tai ovat istunnon omia, ja ne
  on lueteltu yllä.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
