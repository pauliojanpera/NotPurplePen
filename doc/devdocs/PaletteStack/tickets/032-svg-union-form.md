# SVG:n unionimuoto, palettileikkurin unioni ja kynänjälki
**Kuvaus**
Tämä tiketti tekee SVG-viennille unionimuodon läpinäkyvyyden litistystä varten (@Pauli, 25.11., "The two forms of the
SVG"). Unionimuodossa kukin palettileikkuri (`PaletteCutter`) on yksi palettivärin värin C täyttö, jonka leikkauspolku
on palettileikkurin unioni. `Map` laskee unionin kerran ja pitää sen johdoksena (`PaletteCutter.Union`, ehdotettu
nimi), joten litistys saa sen valmiina eikä laske sitä uudelleen. Unioni on eksplisiittinen ja säilyttää
leikkausobjektiensa käyrät. Skian polkuoperaatiot tekevät sen Graphics2D:n rajapinnan kautta (`IPathGeometry`,
ehdotettu nimi), ja sama rajapinta antaa viivamuotojen ja katkojen kynänjäljet, jotka unioni ottaa (@Pauli, 3.12.).
Perusmuoto (tiketti 030) pysyy viennin oletuksena.

**Hyväksymiskriteerit**

- [x] Polkugeometria (`IPathGeometry`, ehdotettu nimi): Graphics2D:n rajapinta antaa polun kynänjäljen kynälle
  (`Stroke`) ja geometriselle toleranssille, polkujen unionin käyrineen ja tekstijuosteen (`TextShape`) glyyfien
  ääriviivat. `Map` saa sen konstruktorissaan kuten `ITextMetrics`in, joten MapModel ei viittaa muuhun
  piirtokirjastoon kuin Graphics2D:hen. Skia toteuttaa sen: kynänjäljen `SKPaint.GetFillPath`illa, unionin
  polkuoperaatioillaan (`SKPath.Op`, `SKPath.Simplify`, `SKPath.OpBuilder`) ja glyyfien ääriviivat
  `SKFont.GetGlyphPath`illa. Muut piirtokohteet eivät toteuta sitä tässä tiketissä.
- [x] Kynänjälki on `Map`in kanavamuunnos (päätökset "The coverage of a palette color in SVG" 25.11. ja "The stroke
  shape through Graphics2D" 3.12.): viivamuodon (`StrokedShape`) kynänjälki on täytetty ääriviiva, ja katkojuosteen
  kynänjälki on sen katkojen kynänjäljet. Tarkkuus on muunnoksen geometrinen toleranssi. Skian toteutus valitsee
  resoluutioskaalan toleranssista, ja testi mittaa, että ääriviiva pysyy toleranssin sisällä. Toleranssin arvo ja sen
  peruste kirjataan.
- [x] Palettileikkurin unioni (`PaletteCutter.Union`, ehdotettu nimi) on palettileikkurin johdos: ensimmäinen luku
  laskee sen, kartan muutos mitätöi sen (`Map.CheckDerivedValue`), ja se on sama kaikille kanaville. Se on
  palettileikkurin leikkausobjektien todellinen unioni (speksin luku 03, "The clipping objects and the union"):
  täytetyt muodot täyttösääntöjensä mukaan, viivamuodot kynänjälkinään, katkojuosteet katkojensa kynänjälkinä ja
  tekstijuosteet glyyfiensä ääriviivoina. Se ei riipu piirron resoluutiosta, vaan ottaa palettiväripeittojen
  leikkausobjektit (`SymbolCoverage.ClippingObjects`), koska käyrät eivät tarvitse resoluutiokäsittelyä (@Pauli,
  3.12.). Testit tarkistavat, että toinen luku antaa saman unionin ja että kartan muutos mitätöi sen.
- [x] Unioni on eksplisiittinen: sen ääriviivat eivät risteä eivätkä ole päällekkäin, ja reikä kiertää vastakkaiseen
  suuntaan kuin ääriviiva, jonka sisällä se on. Jokainen täyttösääntö antaa siis saman alueen, eikä lukija laske
  unionia uudelleen.
- [x] Unioni säilyttää käyrät: sen reunat ovat leikkausobjektien käyrien paloja, jotka on jaettu leikkauspisteissä.
  Murtoviivoja ei tehdä, koska ne antavat vääriä muotoja (@Pauli, 3.12.). Vaihe 0 mittasi, että Skian
  polkuoperaatiot säilyttävät kuutiolliset ja neliölliset Bezier-käyrät ja kartioleikkaukset
  (`../../Flattening/Measurements.md`, kysymys 7).
- [x] Unioni on oikea. Tiketti selvittää ensin, miksi vaiheen 0 unioni `LordHill.ocd`:n ruskeista korkeuskäyristä oli
  väärä ilman virheilmoitusta, ja kokoaa unionin syötteet, osat ja järjestyksen niin, ettei virhe toistu. Testi
  vertaa unionia leikkausobjekteihinsa näytteillä ilman reunanpehmennystä, kuten vaiheen 0 tarkistus, testikartoilla
  ja vaiheen 0 kartoilla: paksuja eroavia näytteitä ei ole. Se, mitä `Map` tekee, kun Skia ei anna tulosta,
  ratkaistaan syyn selvityksen jälkeen.
- [x] Unionimuoto on SVG-viennin asetus. Palettivärin läpinäkyvyysryhmässä kukin täyden peiton palettileikkuri on yksi
  värin C täyttö, jonka leikkauspolku (`clipPath`) on palettileikkurin unioni yhtenä polkuna. Kuviotäytöt ovat omia
  täyttöjään, ja kunkin alueryppään (`AreaCluster`) kuviotäyttöä leikkaa ryppään alueiden eksplisiittinen unioni,
  jonka `Map` laskee samoin. Käyrät kirjoitetaan muotoa muuttamatta: Bezier-käyrät `Q`- ja `C`-komentoina ja
  kartioleikkaukset elliptisinä kaarina (`A`).
- [x] Osumakerros ja viittaukset: unionimuodossa symbolien palettiväripeittojen muodot ovat piilotettu kerros, jonka
  elementit ottavat osoittimen osumatestin (`pointer-events="fill"`) ja kantavat viittaukset kuten perusmuodossa
  (päätös "The back-references of the drawn objects" 25.11.). Unionin täyttö viittaa palettileikkuriinsa ja sen kautta
  palettiväriinsä, peittoprototyyppiinsä ja karttaansa.
- [x] Kuvat: unionimuodon SVG tarkistetaan Chromiumissa Skian koodauksen vaiheen 2 piirtoa vastaan kuten tiketissä
  030. Ero perusmuotoon kirjataan: reunapikseleissä, joissa yhden symbolin osat kohtaavat, unionimuoto antaa unionin
  peiton.
- [x] Toimitettava sovellus: asetus on Avalonian dialogissa (`CreateSvgCoursesDialog`) käännöksineen, ja @Pauli on
  kokeillut vientiä trial-paketista.
- [x] Ajot: täysi ajo (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukka menevät läpi.

**Lisätiedot**

- **Yhdistetty deviin** (@Pauli, 4.12.). Tiketti [033](033-union-duration.md) lyhensi unionin, ja @Pauli kokeili viennin
  trial-paketista 4.0.438.220: "näytti visuaalisesti toimivan hyvin ja unionimuotoinen svg-vienti valmistui
  kohtuullisessa ajassa". Haara yhdistettiin deviin haaran `feature/union-duration` kautta (383374cb). @Pauli hyväksyi
  istunnon ratkaisut kolmessa kriteerissä: käyrät säilyvät, kun niistä ei tehdä murtoviivoja, vaikka kartioleikkaukset
  tulevat neliöllisinä Bezier-käyrinä ("Eikö tämän voi ymmärtää niin, että käyrät on 'säilytetty' kun niitä ei ole
  kategorisesti muutettu murtoviivoiksi?"); yksi kuviotäyttö palettileikkurin unionin alla antaa samat viivat kuin
  ryppäittäiset täytöt; ja osumakerros käyttää arvoa `pointer-events:painted`. "Unioni on oikea" täyttyy tiketin 033
  ajoilla. Unionimuodon vertailu Chromiumissa ("Kuvat") ja asetuksen käännökset ("Toimitettava sovellus") tehtiin
  tiketissä [034](034-svg-union-form-finish.md), joka yhdistettiin deviin 5.12. (a592cc3a).

- **Epäonnistui** (@Pauli, 3.12.: "tuo 58 minuuttia on liikaa, kun onnistumista ei ole nähty"). Kriteeri "Unioni on
  oikea" jää täyttymättä: `TeanawayValley.ocd`:n ruskean unioni ei valmistunut 58 minuutissa, ja `teanaway.omap` jäi
  tarkistamatta. Unionin kesto ja sen lyhentäminen ovat luonnoksessa [033](033-union-duration.md). Haara
  `feature/svg-union-form` (0b60d560) jää yhdistämättä.

- **Toteutus** (haara `feature/svg-union-form`, 0b60d560, juurtuu haaraan `feature/svg-encoding`, ei yhdistetty):
  - 876c8937 tekee polkugeometrian (`IPathGeometry`, `Skia_PathGeometry`), palettileikkurin unionin
    (`PaletteCutter.Union`), viivamuodon kynänjäljet (`StrokedShape.GetStrokeShapes`), SVG:n unionimuodon ja asetuksen
    Avalonian dialogissa (`CreateSvgCoursesDialog`, englanniksi ja suomeksi).
  - 7c03eef4, bfc7a73b, 71acc7cf, 9203ed14 ja 43b1c348 poistavat Skian väärien unionien syyt (Record.md, "The causes of
    the wrong unions of Skia"). 1ff6903b jättää lyhimmät viivamuodot pois myös siitä, mihin testit unionia vertaavat.
    ea31cb05, e20c0992 ja 0b60d560 tarkistavat jokaisen polkuoperaation ja tekevät väärän tuloksen uudelleen neliön
    symmetrioilla, ja 6e40e467 testaa McHugh Creek.omap:n mustan unionin. Testit ovat `PaletteCutterUnionTests` (10)
    ja `UnionFormTests` (3).
  - Ajot: 1ff6903b:n täysi ajo meni läpi (`wip/linux/svg-union-form` 41a44ab5, `--base dev`: Tests 47200517041, Build
    47200517222, trial 4.0.432.220; Skia 828, MapModel 423, PurplePen 1 290, PDF 134 ja WPF 76 testiä), ja sen
    SVG-silmukka 47200577668 (`svg/svg-union-form` b2b5ef6b) antoi 885 läpi, 0 epäonnistunutta, 2 odottavaa ja 16
    selaimelle erotettua. Kärjen 43b1c348 täysi ajo meni läpi (a1a9bae5: Tests 47203846045, Build 47203846166, trial
    4.0.433.220; samat testimäärät), samoin sen SVG-silmukka 47203896104 (89697042: 885 läpi, 0 epäonnistunutta).
    Kärjen 0b60d560 täysi ajo meni läpi (8d9e879f: Tests 47217220085, jonka Windows-käännös kaatui ensin
    web.archive.orgin 503-virheeseen ja meni uudelleenajossa läpi; Build 47217220091, trial 4.0.434.220; Skia 830
    testiä, muut kuten edellä), samoin sen SVG-silmukka 47217260665 (12978f63: 885 läpi, 0 epäonnistunutta).

- **Istunnon ratkaisut toteutuksessa** (@Pauli, 3.12.: "työn jälkeen kerrot ratkaisut ja korjataan sitten jos on
  tarpeen"):
  - Kartioleikkaukset (pyöreät päät ja liitokset, ellipsit ja kaaret) tulevat unioniin neliöllisinä Bezier-käyrinä
    0,0001 mm:n sisällä (`PaletteCutter.UnionTolerance`, kymmenesosa SVG-viennin koordinaattien askeleesta), koska
    Skia yhdisti väärin kahden lähes saman ympyrän kaaret. Kuutiolliset ja neliölliset käyrät säilyvät sellaisinaan.
    Kriteeri "Unioni säilyttää käyrät" ei siis täyty sanatarkasti. SVG kirjoittaa kartioleikkauksen elliptisenä
    kaarena (`Svg_GraphicsTarget.AddConic`), mutta unionissa ei nyt ole kartioleikkauksia.
  - Kynänjäljen toleranssi on 0,001 mm (`PaletteCutter.StrokeShapeTolerance`), yksi SVG-viennin koordinaattien askel,
    jolla tiedosto kirjoittaa ääriviivan. Skian resoluutioskaala on 1 / (4 · toleranssi), ja testi
    `StrokeShapeIsWithinTheTolerance` mittaa ääriviivan poikkeaman.
  - Kynänjäljestä jäävät pois sisäkulmien piikit, joiden päät ovat alle puolen säteen päässä toisistaan: niiden
    kolmiot ovat kynänjäljen sisällä.
  - Alle 0,5 mm:n viivamuodot jäivät unionista pois (`PaletteCutter.ShortestStrokedPath`). @Pauli salli 3.12., että
    järkevää vähimmäispituutta lyhyemmän polun voi jättää pois, kuten OCAD tekee, ja että raja mitataan OCADista.
    Arvon 0,5 mm valitsi istunto mittaamatta, ja se sovelsi rajaa kaikkiin viivamuotoihin, myös glyyfien osiin ja
    katkoihin, ja testien vertailuun (1ff6903b). Tiketti [034](034-svg-union-form-finish.md) ottaa unioniin jokaisen
    viivamuodon (@Pauli, 4.12.).
  - Skia antaa joskus väärän tuloksen ilman virhettä: se sulkee ääriviivan suoralla viivalla, joka ei ole
    operandien reunalla. `Skia_PathGeometry.Operate` tarkistaa siksi jokaisen polkuoperaation: tuloksen jokainen viiva
    on operandien reunalla sadan toleranssin (0,01 mm) sisällä. Skia tekee lyhyistä käyränpaloista viivoja enintään
    0,00225 mm irti käyrästä, ja väärät viivat ovat olleet 0,1–2,6 mm irti. Puuttuva tai hylätty tulos tehdään
    uudelleen operandit neliön symmetrioilla (käännöt ja peilaukset, tarkat liukuluvuilla) käännettyinä. Jos mikään ei
    kelpaa, tulosta ei ole, ja `PaletteCutter.Union` yhdistää ryhmän puolikkaittain (`UniteOrKeep`). Kaksi
    puolikasta, joita mikään unioni ei ota, jäävät rinnakkain: unioni kattaa niiden pisteet, mutta ei ole siinä
    eksplisiittinen. Ääriviiva, jota mikään yksinkertaistus ei ota, jää sellaisenaan.
  - Kukin kuvion palettileikkuri on yksi kuviotäyttö palettileikkurin unionin alla, ei alueryppäittäin. Palettileikkurin
    peitoilla on sama kokoonpano, joten yksi kuvio tai yksi laajennus unionin rajojen yli antaa samat viivat kuin
    ryppäät. Kriteeri "Unionimuoto on SVG-viennin asetus" ei siis täyty sanatarkasti.
  - Osumakerros käyttää arvoa `pointer-events:painted`, ei `fill`. Kerroksessa ovat peitot kuten perusmuodossa, ja
    viivamuoto on siinä polku kynällä: arvolla `fill` sen osuma-alue olisi suljetun polun sisus. Arvo `painted` ottaa
    täytön ja kynän siellä, missä ne eivät ole `none`, eikä `visibility:hidden` vaikuta siihen.
  - Glyyfien ääriviivat antaa `EnhancedTypeface.GetTextPath` kuten PDF-kohteessa, ei `SKFont.GetGlyphPath`: samat
    HarfBuzzin muotoilemat glyyfit samoista fonteista ja korvaavista fonteista kuin Skian piirrossa.
  - `Map` saa polkugeometrian kolmannessa konstruktorissa (`Map(ITextMetrics, IFileLoader, IPathGeometry)`). Unioni
    ilman polkugeometriaa heittää `MapUsageException`in. PurplePenCore saa sen palveluista (`Services.PathGeometry`),
    ja AvPurplePen rekisteröi `Skia_PathGeometry`n.

- **Auki:**
  - Unioni on oikea `LordHill.ocd`:n kaikissa 32 palettileikkurissa, `McHugh Creek.omap`:n kaikissa 20:ssä ja
    `TeanawayValley.ocd`:n keltaisessa (`UnionProbe.dll all <kartta> 20`). `TeanawayValley.ocd`:n tarkistus katkesi
    58 minuutin aikarajaan ruskeassa (3 927 peittoa), jonka 11 068 ääriviivasta 10 828 on yksi ryhmä (1,18 miljoonaa
    pistettä); sen unioni ilman tarkistusta oli kestänyt yli 10 minuuttia, kun säiliön uudelleenkäynnistys katkaisi
    mittauksen (`... timing`). `teanaway.omap`:n tarkistus katkesi uudelleenkäynnistykseen. Kesto: tiketti 033.
  - Ääriviiva, joka jää sellaisenaan, kattaa pisteensä vain, jos se on nonzero-säännöllä eikä kierrä negatiivisesti:
    even-odd-alue tai kynänjäljen vastakkaiseen suuntaan kiertävä silmukka voi jättää viereisen puolikkaan pisteitä
    pois. Tarkistetuissa kartoissa niin ei käynyt.
  - Kuvat: unionimuodon SVG:tä ei ole verrattu Chromiumissa.
  - Asetuksen teksti on englanniksi ja suomeksi; muut käännökset puuttuvat.
  - @Pauli ei ole kokeillut vientiä trial-paketista.

- **Hyväksyntä.** @Pauli hyväksyi tämän tiketin, sen istunnon valinnat ja sen ehdottamat nimet 3.12. Istunto kirjoitti
  sen luonnoksena samana päivänä. Haara on `feature/svg-union-form`. Se rakentuu tiketin 030 SVG:n koodaukselle, joten
  se juurtuu haaraan `feature/svg-encoding`, ellei tiketti 030 ole jo `dev`issä.

- **Lähtökohta.** SVG:llä on kaksi muotoa (@Pauli, 25.11., kysymys 8): "voiko tästä rakentaa kaksitoimisen niin, että
  leikkurien unionit olisivat suoraviivaisesti saatavilla litistämistä varten (ja nämä ääriviivaistamiset mietittynä
  ja toteutettuina), mutta perustapauksessa kartta koodattaisiin erillisin leikkurein?" Peitto on unioni, ja
  unionimuodossa viivamuodot ja katkot ovat kynänjälkinä (päätökset "The two forms of the SVG" ja "The coverage of a
  palette color in SVG", 25.11.). Unionimuoto ja kynänjälki ovat oma tikettinsä tiketin 030 jälkeen.

- **Miksi unioni on eksplisiittinen.** Kirjattu unionimuoto noudatti ryppään unionin mallia: leikkauspolussa olisivat
  palettiväripeitot täytettyinä muotoina, ja ryppään unioni (`AreaCluster.Union`) on yksi nonzero-polku kaikista
  ääriviivoista. Unioni syntyisi silloin vasta täyttösäännöstä, ja litistys laskisi sen joka kerta uudelleen
  (Record.md, "Findings on the union form", 3.12.). Vaiheen 0 epäonnistuneet polkuoperaatiot ovat syy tehdä tämä työ
  (@Pauli, 3.12.), ja speksin luvun 05 ensisijainen tavoite on geometrisen laskennan kustannus.

- **Skia ja käyrät** (@Pauli, 3.12.): murtoviivat antavat vääriä muotoja, ja Skiassa on tähän jo työkalut. Speksi
  tekee unionista palettileikkurin johdoksen, päätös "The stroke shape through Graphics2D" antaa mallin, jossa `Map`
  saa geometrian Graphics2D:n rajapinnasta ja Skia toteuttaa sen, ja toive 25.11. tekee unionista eksplisiittisen
  (Record.md, "The union of a palette cutter through Skia"). Bezier-käyrän osa on samanasteinen Bezier-käyrä (de
  Casteljau), joten unioni ei tarvitse likiarvoa: vain leikkauspisteiden paikat lasketaan numeerisesti. Kynänjälki on
  likiarvo jo ennen unionia, koska Bezier-käyrän rinnakkaiskäyrä ei ole Bezier-käyrä.

- **Vaiheen 0 mittaukset** (`../../Flattening/Measurements.md`). Skian polkuoperaatiot säilyttivät käyrät:
  kuutiolliset 0,000008 mm:n sisällä, ja `LordHill.ocd`:n ajon 2 kartioleikkaukset ja ajon 8 neliölliset käyrät
  käyrinä. Pareittain laskettu unioni `LordHill.ocd`:n ruskeista korkeuskäyristä (2 411 piirtokutsua, 172 376
  segmenttiä) kesti 144 s ja oli väärä ilman virheilmoitusta: se täytti maaston korkeuskäyrien välistä suoraan viivaan
  asti, jota yhdessäkään piirtokutsussa ei ole. `Op(Union)` jätti 9 kertaa tuloksen antamatta. Kynänjäljen ääriviiva
  on neliöllisiä käyriä ja kartioleikkauksia. 0,35 mm:n viivalla se poikkesi 0,158 mm resoluutioskaalalla 1 ja
  0,0044 mm skaalalla 40 millimetriä kohden, jolla mittari teki karttojen piirtokutsut. Väärän unionin syytä ei
  jäljitetty. Vaihe 0 yhdisti piirron piirtokutsuja kokonaisina ajoina, kun tämä tiketti yhdistää palettileikkurin
  leikkausobjekteja.

- **Käyrät eivät tarvitse resoluutiokäsittelyä** (@Pauli, 3.12.): ne ovat vektorigeometriaa kuten alueiden reunat.
  Hiusviivaa ei piirretä (D-5), ja pikseliä lyhyemmät katkot ovat kanavamuunnos piirron resoluutiolla ("The dashes
  shorter than a pixel", 23.11.), jota resoluutiosta riippumaton tuloste ei valitse.

- **Tekstijuosteet.** Unioni tarvitsee tekstijuosteen glyyfien ääriviivat. Niiden on oltava samat glyyfit samoissa
  paikoissa kuin koodaukset piirtävät: sama fontti, sama korvaava fontti ja Purple Penin mittaamat merkkien paikat.
  Rajapinta antaa ne istunnon valintana samalla mallilla kuin kynänjäljen.

- **Mitä tämä tiketti ei tee.** Läpinäkyvyyden litistys on epicin ulkopuolella (speksin luku 05). PDF:n muoto on
  PDF:n tiketissä, ja vektoritiedostojen yhteinen rakenne `Map`in sisältöineen on oma tikettinsä tämän jälkeen.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
