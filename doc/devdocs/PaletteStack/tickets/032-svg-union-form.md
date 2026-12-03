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
- [ ] Unioni säilyttää käyrät: sen reunat ovat leikkausobjektien käyrien paloja, jotka on jaettu leikkauspisteissä.
  Murtoviivoja ei tehdä, koska ne antavat vääriä muotoja (@Pauli, 3.12.). Vaihe 0 mittasi, että Skian
  polkuoperaatiot säilyttävät kuutiolliset ja neliölliset Bezier-käyrät ja kartioleikkaukset
  (`../../Flattening/Measurements.md`, kysymys 7).
- [ ] Unioni on oikea. Tiketti selvittää ensin, miksi vaiheen 0 unioni `LordHill.ocd`:n ruskeista korkeuskäyristä oli
  väärä ilman virheilmoitusta, ja kokoaa unionin syötteet, osat ja järjestyksen niin, ettei virhe toistu. Testi
  vertaa unionia leikkausobjekteihinsa näytteillä ilman reunanpehmennystä, kuten vaiheen 0 tarkistus, testikartoilla
  ja vaiheen 0 kartoilla: paksuja eroavia näytteitä ei ole. Se, mitä `Map` tekee, kun Skia ei anna tulosta,
  ratkaistaan syyn selvityksen jälkeen.
- [ ] Unionimuoto on SVG-viennin asetus. Palettivärin läpinäkyvyysryhmässä kukin täyden peiton palettileikkuri on yksi
  värin C täyttö, jonka leikkauspolku (`clipPath`) on palettileikkurin unioni yhtenä polkuna. Kuviotäytöt ovat omia
  täyttöjään, ja kunkin alueryppään (`AreaCluster`) kuviotäyttöä leikkaa ryppään alueiden eksplisiittinen unioni,
  jonka `Map` laskee samoin. Käyrät kirjoitetaan muotoa muuttamatta: Bezier-käyrät `Q`- ja `C`-komentoina ja
  kartioleikkaukset elliptisinä kaarina (`A`).
- [ ] Osumakerros ja viittaukset: unionimuodossa symbolien palettiväripeittojen muodot ovat piilotettu kerros, jonka
  elementit ottavat osoittimen osumatestin (`pointer-events="fill"`) ja kantavat viittaukset kuten perusmuodossa
  (päätös "The back-references of the drawn objects" 25.11.). Unionin täyttö viittaa palettileikkuriinsa ja sen kautta
  palettiväriinsä, peittoprototyyppiinsä ja karttaansa.
- [ ] Kuvat: unionimuodon SVG tarkistetaan Chromiumissa Skian koodauksen vaiheen 2 piirtoa vastaan kuten tiketissä
  030. Ero perusmuotoon kirjataan: reunapikseleissä, joissa yhden symbolin osat kohtaavat, unionimuoto antaa unionin
  peiton.
- [ ] Toimitettava sovellus: asetus on Avalonian dialogissa (`CreateSvgCoursesDialog`) käännöksineen, ja @Pauli on
  kokeillut vientiä trial-paketista.
- [x] Ajot: täysi ajo (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukka menevät läpi.

**Lisätiedot**

- **Toteutus** (haara `feature/svg-union-form`, 43b1c348, juurtuu haaraan `feature/svg-encoding`, ei yhdistetty):
  - 876c8937 tekee polkugeometrian (`IPathGeometry`, `Skia_PathGeometry`), palettileikkurin unionin
    (`PaletteCutter.Union`), viivamuodon kynänjäljet (`StrokedShape.GetStrokeShapes`), SVG:n unionimuodon ja asetuksen
    Avalonian dialogissa (`CreateSvgCoursesDialog`, englanniksi ja suomeksi).
  - 7c03eef4, bfc7a73b, 71acc7cf, 9203ed14 ja 43b1c348 poistavat Skian väärien unionien syyt (Record.md, "The causes of
    the wrong unions of Skia"). 1ff6903b jättää lyhimmät viivamuodot pois myös siitä, mihin testit unionia vertaavat.
    Testit ovat `PaletteCutterUnionTests` (8) ja `UnionFormTests` (3).
  - Ajot: 1ff6903b:n täysi ajo meni läpi (`wip/linux/svg-union-form` 41a44ab5, `--base dev`: Tests 47200517041, Build
    47200517222, trial 4.0.432.220; Skia 828, MapModel 423, PurplePen 1 290, PDF 134 ja WPF 76 testiä), ja sen
    SVG-silmukka 47200577668 (`svg/svg-union-form` b2b5ef6b) antoi 885 läpi, 0 epäonnistunutta, 2 odottavaa ja 16
    selaimelle erotettua. Kärjen 43b1c348 täysi ajo meni läpi (a1a9bae5: Tests 47203846045, Build 47203846166, trial
    4.0.433.220; samat testimäärät), samoin sen SVG-silmukka 47203896104 (89697042: 885 läpi, 0 epäonnistunutta).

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
  - Alle 0,5 mm:n viivamuodot jäävät unionista pois (`PaletteCutter.ShortestStrokedPath`, @Pauli 3.12.). Arvoa ei ole
    mitattu OCADista.
  - Kun Skia ei anna unionia, `Unite` yrittää polkuja neljänneskierroksin käännettyinä, ja `PaletteCutter.Union`
    yhdistää ryhmän puolikkaittain. Ääriviiva, jota mikään unioni ei ota, jää sellaisenaan (`UniteOrKeep`): se on
    nonzero-säännöllä, joten unioni kattaa sen pisteet.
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
  - Unioni on oikea `LordHill.ocd`:n kaikissa 32 palettileikkurissa ja `McHugh Creek.omap`:n 20:stä 19:ssä. Sen musta
    palettileikkuri (5 298 peittoa) poikkeaa 7 805 paksussa näytteessä, eikä Skia ilmoita virhettä. Todennäköinen syy
    ovat jyrkänteet, joilla on suorat päät ja terävät liitokset; sitä ei ole jäljitetty. `TeanawayValley.ocd` ja
    `teanaway.omap` ovat tarkistamatta (`tools/union-probe`, `UnionProbe.dll all <kartta> 20`).
  - **Kesken** (3.12.): mustan palettileikkurin jäljitys. Sen ääriviivat (12 049 ilman lyhimpiä viivamuotoja)
    muodostavat 1 499 ryhmää. Skia antaa suurimman ryhmän (2 829 ääriviivaa) unionin ilman virhettä, mutta se poikkeaa
    11 749 paksussa näytteessä: se täyttää alueen suoraan viivaan asti kuten vaiheen 0 unioni
    (`UnionProbe.dll unite <kartta> 34 0 <tulokset> halves 20`). Puolitusvarakeino ei siis ole syy. Virheen tekee
    yhden ääriviivan yksinkertaistus (`... steps 20`): kaikki 2 828 pariyhdistystä ja suuntaus ovat oikein. Ääriviiva
    on suljetun jyrkänteen (206.1, 180 kuutiollista käyrää, 71 × 39 mm) kynänjälki, kynä 0,2 mm, suorat päät ja
    terävät liitokset. Skia yksinkertaistaa sen väärin nonzero-säännöllä ja oikein even-odd-säännöllä (`single`).
    Pienin väärä tapaus on neljä käyrää, joista yksi on hiusneulamutka, jonka säde on pienempi kuin kynän puolileveys
    (`... outline 1178`): `(-164.002, -4.041)`, `(-163.716, -3.738) (-163.711, -2.654) (-163.1, -2.713)`,
    `(-163.089, -2.714) (-162.108, -3.076) (-162.105, -3.086)`, `(-161.992, -3.43) (-162.642, -3.24)
    (-162.648, -3.239)`, `(-163.385, -3.122) (-163.78, -4.755) (-164.057, -5.032)`. Sen yksinkertaistus on oikein, kun
    ääriviivan suunta käännetään tai se käännetään 180° tai 270° tai peilataan, mutta väärin 90°:n käännöllä, kaikilla
    liitoksilla ja resoluutioskaaloilla 100–4 000 (`strokevariants`). Mustan 12 049 ääriviivasta 3 menee väärin,
    kaikki suljettuja jyrkänteitä, ja käännettyinä oikein; ruskean yksi käännetty ääriviiva ei anna tulosta
    (`orientcheck`). Virheellisessä tuloksessa on suora viiva, joka ei ole operandien reunalla. ea31cb05 (pushattu,
    ajamatta): `Skia_PathGeometry.Operate` tarkistaa jokaisen polkuoperaation tuloksen (sen viivat ovat operandien
    reunoilla toleranssin sisällä) ja tekee väärän tai puuttuvan tuloksen uudelleen operandit neliön symmetrioilla
    (käännöt ja peilaukset, tarkat liukuluvuilla) käännettyinä; se korvaa koko unionin neljänneskierrokset
    (`UniteTurned`). Testi `StrokeShapeOfATightCurveUnitesRight`. Neljän kartan tarkistus (`all`) löysi
    sillä uuden virheen: tarkistus toleranssilla 0,0001 mm hylkäsi McHugh Creek.omap:n keltaisessa 8 oikeaa tulosta,
    koska Skia tekee lyhyistä käyränpaloista viivoja enintään 0,00045 mm irti käyrästä, ja puolitusvarakeino jätti
    9 paksua näytettä väärin (`verdicts`). e20c0992: viivan raja on kymmenen toleranssia, ja kun mikään symmetria
    ei läpäise tarkistusta, alkuperäinen tulos jää; 6e40e467 lisää testin
    `UnionOfTheBlackOfMcHughCreekIsRight`. Sillä LordHill.ocd ja McHugh Creek.omap ovat oikein (32/32 ja 20/20), ja
    paikalliset unionitestit (10) menevät läpi. TeanawayValley.ocd:n keltainen poikkeaa 2 816 paksussa näytteessä:
    176 ääriviivan ryhmän viimeinen pariyhdistys on väärä kaikilla symmetrioilla, molemmilla järjestyksillä ja
    käännetyillä suunnilla (`opvariants`), ja tarkistus hylkää ne kaikki. Korjaus kesken (commitoimatta): kun mikään
    symmetria ei läpäise, tulosta ei ole, jolloin `PaletteCutter.Union` yhdistää ryhmän puolikkaittain, ja viivan raja
    on sata toleranssia (0,01 mm), koska Skian lyhyiden käyränpalojen viivat ovat enintään 0,00225 mm irti ja väärät
    viivat 0,1–2,6 mm. Seuraavaksi neljän kartan tarkistus, unionitestit, täysi ajo ja SVG-silmukka.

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
