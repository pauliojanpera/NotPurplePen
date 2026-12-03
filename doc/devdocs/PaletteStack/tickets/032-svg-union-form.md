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

- [] Polkugeometria (`IPathGeometry`, ehdotettu nimi): Graphics2D:n rajapinta antaa polun kynänjäljen kynälle
  (`Stroke`) ja geometriselle toleranssille, polkujen unionin käyrineen ja tekstijuosteen (`TextShape`) glyyfien
  ääriviivat. `Map` saa sen konstruktorissaan kuten `ITextMetrics`in, joten MapModel ei viittaa muuhun
  piirtokirjastoon kuin Graphics2D:hen. Skia toteuttaa sen: kynänjäljen `SKPaint.GetFillPath`illa, unionin
  polkuoperaatioillaan (`SKPath.Op`, `SKPath.Simplify`, `SKPath.OpBuilder`) ja glyyfien ääriviivat
  `SKFont.GetGlyphPath`illa. Muut piirtokohteet eivät toteuta sitä tässä tiketissä.
- [] Kynänjälki on `Map`in kanavamuunnos (päätökset "The coverage of a palette color in SVG" 25.11. ja "The stroke
  shape through Graphics2D" 3.12.): viivamuodon (`StrokedShape`) kynänjälki on täytetty ääriviiva, ja katkojuosteen
  kynänjälki on sen katkojen kynänjäljet. Tarkkuus on muunnoksen geometrinen toleranssi. Skian toteutus valitsee
  resoluutioskaalan toleranssista, ja testi mittaa, että ääriviiva pysyy toleranssin sisällä. Toleranssin arvo ja sen
  peruste kirjataan.
- [] Palettileikkurin unioni (`PaletteCutter.Union`, ehdotettu nimi) on palettileikkurin johdos: ensimmäinen luku
  laskee sen, kartan muutos mitätöi sen (`Map.CheckDerivedValue`), ja se on sama kaikille kanaville. Se on
  palettileikkurin leikkausobjektien todellinen unioni (speksin luku 03, "The clipping objects and the union"):
  täytetyt muodot täyttösääntöjensä mukaan, viivamuodot kynänjälkinään, katkojuosteet katkojensa kynänjälkinä ja
  tekstijuosteet glyyfiensä ääriviivoina. Se ei riipu piirron resoluutiosta, vaan ottaa palettiväripeittojen
  leikkausobjektit (`SymbolCoverage.ClippingObjects`), koska käyrät eivät tarvitse resoluutiokäsittelyä (@Pauli,
  3.12.). Testit tarkistavat, että toinen luku antaa saman unionin ja että kartan muutos mitätöi sen.
- [] Unioni on eksplisiittinen: sen ääriviivat eivät risteä eivätkä ole päällekkäin, ja reikä kiertää vastakkaiseen
  suuntaan kuin ääriviiva, jonka sisällä se on. Jokainen täyttösääntö antaa siis saman alueen, eikä lukija laske
  unionia uudelleen.
- [] Unioni säilyttää käyrät: sen reunat ovat leikkausobjektien käyrien paloja, jotka on jaettu leikkauspisteissä.
  Murtoviivoja ei tehdä, koska ne antavat vääriä muotoja (@Pauli, 3.12.). Vaihe 0 mittasi, että Skian
  polkuoperaatiot säilyttävät kuutiolliset ja neliölliset Bezier-käyrät ja kartioleikkaukset
  (`../../Flattening/Measurements.md`, kysymys 7).
- [] Unioni on oikea. Tiketti selvittää ensin, miksi vaiheen 0 unioni `LordHill.ocd`:n ruskeista korkeuskäyristä oli
  väärä ilman virheilmoitusta, ja kokoaa unionin syötteet, osat ja järjestyksen niin, ettei virhe toistu. Testi
  vertaa unionia leikkausobjekteihinsa näytteillä ilman reunanpehmennystä, kuten vaiheen 0 tarkistus, testikartoilla
  ja vaiheen 0 kartoilla: paksuja eroavia näytteitä ei ole. Se, mitä `Map` tekee, kun Skia ei anna tulosta,
  ratkaistaan syyn selvityksen jälkeen.
- [] Unionimuoto on SVG-viennin asetus. Palettivärin läpinäkyvyysryhmässä kukin täyden peiton palettileikkuri on yksi
  värin C täyttö, jonka leikkauspolku (`clipPath`) on palettileikkurin unioni yhtenä polkuna. Kuviotäytöt ovat omia
  täyttöjään, ja kunkin alueryppään (`AreaCluster`) kuviotäyttöä leikkaa ryppään alueiden eksplisiittinen unioni,
  jonka `Map` laskee samoin. Käyrät kirjoitetaan muotoa muuttamatta: Bezier-käyrät `Q`- ja `C`-komentoina ja
  kartioleikkaukset elliptisinä kaarina (`A`).
- [] Osumakerros ja viittaukset: unionimuodossa symbolien palettiväripeittojen muodot ovat piilotettu kerros, jonka
  elementit ottavat osoittimen osumatestin (`pointer-events="fill"`) ja kantavat viittaukset kuten perusmuodossa
  (päätös "The back-references of the drawn objects" 25.11.). Unionin täyttö viittaa palettileikkuriinsa ja sen kautta
  palettiväriinsä, peittoprototyyppiinsä ja karttaansa.
- [] Kuvat: unionimuodon SVG tarkistetaan Chromiumissa Skian koodauksen vaiheen 2 piirtoa vastaan kuten tiketissä
  030. Ero perusmuotoon kirjataan: reunapikseleissä, joissa yhden symbolin osat kohtaavat, unionimuoto antaa unionin
  peiton.
- [] Toimitettava sovellus: asetus on Avalonian dialogissa (`CreateSvgCoursesDialog`) käännöksineen, ja @Pauli on
  kokeillut vientiä trial-paketista.
- [] Ajot: täysi ajo (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukka menevät läpi.

**Lisätiedot**

- **Kesken** (3.12., kiintiö loppumassa). Haarassa `feature/svg-union-form` on tehty: `IPathGeometry` ja
  `Skia_PathGeometry`, `PaletteCutter.Union`, `StrokedShape.GetStrokeShapes`, SVG:n unionimuoto (`data-u`, osumakerros
  `data-h`), asetus dialogissa (en, fi) ja `PaletteCutterUnionTests`. Skian väärien unionien syyt ja korjaukset ovat
  Record.md:n kohdassa "The causes of the wrong unions of Skia". Tehty myös: ääriviivojen suuntaus sisäkkäisyyden
  mukaan (`OrientForNonzero`, 9203ed14), vähimmäispituus (`ShortestStrokedPath`, 0,5 mm, mittaamatta OCADista),
  uudelleenyritys neljänneskierroksin ja varakeino, ja `UnionFormTests`. LordHill.ocd:n kaikki 32 palettileikkuria
  yhdistyvät oikein (`tools/union-probe`, `UnionProbe.dll all <kartta> 20`), ja McHugh Creek.omap:n 20:stä 19: sen
  musta poikkeaa 7 805 paksussa näytteessä (Record.md, "The causes of the wrong unions of Skia"). Täysi ajo 1ff6903b:stä
  (`wip/linux/svg-union-form` 41a44ab5: Tests 47200517041, Build 47200517222) ja SVG-silmukka (`svg/svg-union-form`
  b2b5ef6b: 47200577668) ovat käynnissä; tulokset luetaan `../SvgDevLoop/wait-run.sh <ajo>`. McHugh Creek.omap:n
  tarkistus on kesken. Käännökset muihin kieliin puuttuvat.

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
