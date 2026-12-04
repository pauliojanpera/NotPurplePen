# Palettileikkurin unionin kesto ja sen lyhentäminen
**Kuvaus**
Tiketin 032 palettileikkurin unioni (`PaletteCutter.Union`) ei valmistunut 58 minuutissa `TeanawayValley.ocd`:n
ruskeasta, eikä sen onnistumista nähty, joten @Pauli päätti tiketin 032 epäonnistuneeksi (3.12.). Tämä tiketti
lyhentää unionia niin, että Skian polkuoperaatiot saavat vain pieniä ääriviivarypäitä: ryppäät muodostetaan
kohtaamisten mukaan, pitkien viivamuotojen kynänjäljet katkaistaan, ja unioni kootaan rypäiden unioneista ilman
polkuoperaatioita. Kymmenien minuuttien kesto todellisessa kartassa kelpaa, kunhan unioni valmistuu (@Pauli, 3.12.).

**Hyväksymiskriteerit**

- [x] Ääriviivarypäät kohtaamisten mukaan: ääriviivat (`ClippingObject.GetOutlines`) ovat samassa ääriviivarypäässä,
  kun ne kohtaavat suoraan tai rypään muiden ääriviivojen kautta, eivätkä enää rajojen päällekkäisyyden mukaan
  (`PaletteCutter.Connect`). Kaksi ääriviivaa kohtaavat, kun ne tulevat kohtaamisen etäisyydelle toisistaan, ja
  ääriviivahakemisto (`Boundaries`) löytää sen. Etäisyys on yli kaksi kertaa polkuoperaatioiden tarkistuksen raja
  (sata unionin toleranssia, 0,01 mm), joten kahden rypään unionien silmukat (suljetut reunakäyrät) eivät risteä.
  Etäisyys kirjataan.
- [x] Kynänjäljen katkaisu: pitkän viivamuodon kynänjälki jaetaan vapailla kohdilla paloiksi suorin katkaisujanoin
  nauhan poikki. Nauhan käyrät jaetaan katkaisujanan päissä de Casteljaun algoritmilla, joten molemmat palat saavat
  saman katkaisujanan samoin pistein vastakkaisiin suuntiin. Palat ovat eri rypäissä: niiden kohtaamista
  katkaisujanalla ei lasketa. Pitkän viivamuodon raja ja vapaan kohdan etäisyys kirjataan.
- [x] Unionin kokoaminen: palettileikkurin unioni kootaan rypäiden unioneista ilman polkuoperaatioita. Kokoaminen
  poistaa katkaisujanat ja yhdistää niiden silmukat. Sitten se jättää pois silmukan, jonka piste on toisen rypään
  unionin sisällä, ja pitää muiden suunnan, joten unioni on eksplisiittinen ilman koko kartan suuntausta. Testit
  (`PaletteCutterUnionTests`) tarkistavat sisäkkäiset ryppäät, esimerkiksi renkaan ja sen reiän peittävän kiekon, ja
  katkaistun viivan liittämisen.
- [x] Järjestys: korjaus kokeillaan ensin pienillä ja yksinkertaisilla testikartoilla (`src/MapModel/TestFiles`,
  `src/TestFiles`) ja vasta sitten vaiheen 0 kartoilla (@Pauli, 3.12.). Kunkin ajon kesto kirjataan.
- [x] Oikeellisuus: unioni on oikea jokaisen kokeillun kartan jokaisessa palettileikkurissa (`UnionProbe.dll all
  <kartta> 20`: paksuja eroavia näytteitä ei ole). Se on eksplisiittinen: luotain vertaa sen näytteitä nonzero- ja
  even-odd-säännöllä, eikä paksuja eroja ole. Sen viivat ovat ääriviivoilla polkuoperaatioiden tarkistuksen rajan
  sisällä, joten sen reunat ovat leikkausobjektien käyrien paloja kuten tiketissä 032.
- [x] Vaiheen 0 kartat: unioni valmistuu ja on oikea `LordHill.ocd`:ssä, `McHugh Creek.omap`:ssa,
  `TeanawayValley.ocd`:ssä ja `teanaway.omap`:ssa. Jos se ei valmistu, istunto kertoo sen @Paulille, ja hän päättää,
  jatketaanko unionimuotoa.
- [x] Ajot: muutokset menevät täyden ajon (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukan läpi.

**Lisätiedot**

- **Yhdistetty deviin** (4.12., 383374cb) yhdessä tiketin 032 kanssa (@Pauli: "ok yhdistetään nyt, niin saadaan pakettia
  kasaan"). Yhdistämisen puu on täyden ajon 47371852615 puu (61f7da4d).

- **Toteutus** (haara `feature/union-duration`, df43a940, juurtuu haaraan `feature/svg-union-form` 0b60d560, ei
  yhdistetty):
  - 27269719 tekee ääriviivahakemiston (`OutlineIndex`) Graphics2D:hen polun osista, ja sen viivojen ja käyrien
    geometria on `PathCurves`issa. Polkuoperaatioiden tarkistus käyttää sitä operandiensa ääriviivoista.
  - 108180f0 muodostaa ääriviivarypäät kohtaamisten mukaan (`OutlineIndex.ConnectMeetings`), katkaisee vähintään 10 mm:n
    pituisten viivamuotojen kynänjäljet vapailla kohdilla noin 5 mm:n välein (`StrokeShapeCut`) ja kokoaa rypäiden
    unionit ilman polkuoperaatioita (`UnionAssembly`).
  - dbd96d11 korjaa kolme vikaa, jotka `FireMountain.ocd` paljasti. Katkaisujanan pää 0,000005 mm:n päässä nauhan käyrän
    päästä jätti niin lyhyen käyrän, että Skia otti sen kaksi pistettä yhdeksi, eikä katkaisujana ollut enää sama
    kahdessa unionissa. Katkaisujana, jota kokoaminen ei voinut liittää, sai polkuoperaatiot yhdistämään kaikki
    katkaisujanojen yhdistämät ryppäät, 164 koko kartan halki, ja unioni oli väärä. Kahden toisiaan kohtaavan
    korkeuskäyrän palan unioni oli väärä jokaisella neliön symmetrialla. Ratkaisut ovat kohdassa "Istunnon ratkaisut
    toteutuksessa".
  - 45065524 tarkistaa myös kunkin polkuoperaation täytön. `teanwest.ocd`:n ruskean viiden ääriviivan unionissa Skian
    viivat olivat operandien reunoilla, mutta se täytti 0,6 mm² liikaa, ja unioni oli väärä 117 paksussa näytteessä.
    Tarkistus hylkää sen, ja tarkka muunnos antaa oikean.
  - 7e986fa1 hylkää täytön vain, kun sekä piste että kaksi kertaa kauempana oleva piste ovat väärin. Tarkistus oli
    hylännyt `TeanawayValley.ocd`:n keltaisen kolmen lähes päällekkäisen viivan oikean unionin, koska 0,01 mm:n piste
    oli reunalla, ja unioni piti 0,005 ja 0,02 mm:n pisteillä.
  - f5cf7bba nimeää polun viivan tai käyrän `GraphicsPathSegment`iksi: Testsin Windows-käännös kaatui `Map_WPF`:n
    `WpfGraphicsTarget`issa nimeen `PathSegment`, joka on myös WPF:n.
  - df43a940 lisää ääriviivoja polkuun puolikkaittain (`PaletteCutter.AddOrKeep`) ja antaa erotuksen
    (`IPathGeometry.Subtract`). `TeanawayValley.ocd`:n ja `teanaway.omap`:n keltaisen 50 %:n 13 ääriviivan rypäässä
    kummankin puolikkaan unioni onnistui, mutta puolikkaiden unioni tai erotus ei millään tarkalla muunnoksella. Yksi
    even-odd-alue reikineen ei yhdistynyt muiden 12:n unioniin, ja niiden unioni ilman sitä onnistui.
  - Testit: `PaletteCutterUnionTests` saa kuusi testiä, ja niitä on 17. `AreaInsideAnotherAreaIsLeftOut`,
    `ClusterInTheHoleOfAnotherStays` ja `ClusterThatCoversAHoleClosesIt` tarkistavat sisäkkäiset ryppäät, viimeinen
    alueen, jossa on reikä, ja sen reiän peittävän neliön. `CutLineJoinsAgain` (45 mm:n aaltoviiva 0,14 mm:n kynällä,
    yhdeksän palaa) ja `CutClosedLineJoinsAgain` (5 mm:n säteisen ympyrän kiertävä suljettu polku 0,2 mm:n kynällä)
    tarkistavat katkaistun viivan liittämisen. `UnionOfTheYellow50OfTeanawayValleyIsExplicit` tarkistaa df43a940:n
    rypään.
  - Ajot: kärjen df43a940 täysi ajo meni läpi (`wip/linux/union-duration` 61f7da4d, `--base dev`: Tests 47371852615,
    jonka Windows-käännös kaatui kahdesti web.archive.orgin 503-virheeseen ja meni kolmannella ajolla läpi; Build
    47371852591, trial 4.0.438.220). Kunkin ryhmän loki näyttää testien menneen läpi: Skia (`Map_Skia.Tests` 836,
    `Map_Svg.Tests`in `CourseSvgBaselineTests` 12, Graphics2D 23, näkymämallit 135, TestUtil 2), MapModel 423, PurplePen
    1 290, PDF 134, WPF 76, PdfConverter 7 ja projektiot 3 241 (189 ohitettu). Sen SVG-silmukka 47371906824
    (`svg/union-duration` 3ab19571) antoi 885 läpi, 0 epäonnistunutta, 2 odottavaa ja 16 selaimelle erotettua. Aiemmista
    täysistä ajoista dbd96d11:n (af1c894b: Tests 47364378240) kaatui nimeen `PathSegment`, ja f5cf7bba:n (13a1622b:
    Tests 47366509004) ja 7e986fa1:n (5dca90b9: Tests 47367535721) web.archive.orgin 503-virheisiin. Niiden Build-ajot
    menivät läpi, ja 7e986fa1:n SVG-silmukka 47367565617 (4fa545aa) antoi 885 läpi ja 0 epäonnistunutta.

- **Kartat ja kestot** (`UnionProbe.dll all <kartta> 20` kärjessä df43a940, 4.12., yksi ajo kartalta pilvisäiliössä).
  Jokaisen kartan jokaisen palettileikkurin unioni on oikea: paksuja eroavia näytteitä ei ole. Se on eksplisiittinen:
  even-odd-sääntö täyttää samat näytteet kuin nonzero-sääntö. Sarake "Unionit" on palettileikkurien unionien kesto
  yhteensä, ja koko ajoon kuuluu myös näytteiden vertailu.

| Kartta | Palettileikkureita | Unionit | Koko ajo | Hitain unioni |
| --- | ---: | ---: | ---: | --- |
| `FireMountain.ocd` | 26 | 7,9 s | 11,0 s | 1,6 s |
| `LordHill.ocd` | 32 | 10,8 s | 13,5 s | 3,2 s, ruskea (849 peittoa) |
| `McHugh Creek.omap` | 20 | 74,2 s | 77,8 s | 20,0 s, keltainen 50 % (988 peittoa) |
| `teanwest.ocd` | 23 | 11,4 s | 15,4 s | 3,2 s, ruskea (1 755 peittoa) |
| `TeanawayValley.ocd` | 57 | 38,9 s | 47,9 s | 12,2 s, ruskea (3 927 peittoa) |
| `teanaway.omap` | 64 | 39,2 s | 49,0 s | 13,4 s, ruskea (3 927 peittoa) |

- **Aiemmat ajot.** Kärjen dbd96d11 ajot kestivät `LordHill.ocd`:ssä 11 s, `FireMountain.ocd`:ssä 10 s ja `McHugh
  Creek.omap`:ssa 30 s. `McHugh Creek.omap`:n ajo kesti kärjessä df43a940 kauemmin, ja välissä tulivat täytön tarkistus
  (45065524) ja `AddOrKeep` (df43a940). Syytä ei mitattu. Kärkien dbd96d11 ja df43a940 välillä edellinen istunto ajoi
  luotainta Teanawayn kartoilla, ja ajot löysivät viat, jotka 45065524, 7e986fa1 ja df43a940 korjaavat. Niiden kestot
  jäivät kirjaamatta: istunnon käyttökiintiö loppui ennen kuin sen muistiinpanot olivat haarassa.

- **Istunnon ratkaisut toteutuksessa** (4.12.; Record.md, "The choices of the session in the implementation of ticket
  033"):
  - Kohtaamisen etäisyys on 0,05 mm (`PaletteCutter.MeetingDistance`). Polkuoperaatioiden tarkistus pitää rypään unionin
    jokaisen viivan enintään 0,01 mm:n (sata unionin toleranssia) päässä rypään ääriviivoista, joten kahden rypään
    unionien silmukat ovat yli 0,03 mm:n päässä toisistaan eivätkä risteä.
  - Katkaistava viivamuoto on katkoton viivamuoto (`StrokedShape`), jonka muoto on `PathShape` tai `OffsetPathShape`,
    jonka sijoitus (`SinglePlacement`) kiertää, peilaa, skaalaa tasaisesti ja siirtää ja jonka polku on yhtenäinen ja
    vähintään 10 mm pitkä. Katkaisukohta on polun sen viivan tai käyrän keskellä, jolla polun kaarenpituuden kukin 5
    mm:n monikerta on (`StrokeShapeCut.Spacing`), tai myöhemmän keskellä puolen välin sisällä, missä kohta on vapaa.
  - Kohta on vapaa, kun mikään muu ääriviiva tai kynänjäljen muu osa ei tule 0,15 mm:ä lähemmäs sen katkaisujanaa (kolme
    kohtaamisen etäisyyttä) ja nauha ylittää katkaisujanan suoran siinä vain kahdesti. Saman etäisyyden sisällä
    katkaisujanasta palojen kohtaamista ei lasketa.
  - Katkaisujanan päät pysyvät 0,001 mm:n päässä jaettavan viivan tai käyrän päistä: Skian polkuoperaatiot ottavat
    pisteet, jotka ovat muutaman viimeisen numeron päässä toisistaan, yhdeksi pisteeksi, 100 mm:n kartassa noin 0,0001
    mm:n päässä.
  - Katkaisujana, jota kokoaminen ei voi liittää, tekee kahdesta rypäästään yhden, jonka unioni lasketaan sen
    ääriviivoista, ja kokoaminen alkaa alusta.
  - Polkuoperaatio, jota mikään neliön symmetria ei tee oikein, tehdään uudelleen skaalattuna kertoimilla 2, 1/2, 4,
    1/4, 8 ja 1/8, jotka vievät liukuluvut tarkasti liukuluvuiksi. `FireMountain.ocd`:n kaksi toisiaan kohtaavaa
    korkeuskäyrän palaa antoivat oikean unionin jokaisella kahden potenssilla 1/16:sta 64:ään.
  - Polkuoperaatioiden tarkistus pitää tuloksen myös vain, jos piste kummallakin puolella sen kunkin viivan ja käyrän
    keskikohtaa 0,01 mm:n päässä on tuloksessa täsmälleen silloin, kun se on jossakin operandissa, tai erotuksessa
    silloin, kun erotus täyttää sen. Puoli hylätään vain, kun myös piste 0,02 mm:n päässä on väärin. Tuloksesta, jossa
    on yli 4 096 viivaa ja käyrää, tarkistetaan 4 096 tasaisesti.
  - Ääriviiva, jota mikään unioni ei ota, jää muiden unionin viereen siitä vähennettynä, tai muiden unioni sen viereen
    siitä vähennettynä, joten ne eivät ole päällekkäin. Jos kumpaakaan erotusta ei saada, ne jäävät rinnakkain, ja
    niiden silmukat voivat olla päällekkäin. Luotain ei löytänyt kokeilluista kartoista palettileikkuria, jossa
    täyttösäännöt eroavat.
  - Ehdotetut nimet: `OutlineIndex`, `PathCurves` ja `GraphicsPathSegment` Graphics2D:ssä, `StrokeShapeCut` ja
    `UnionAssembly` MapModelissa, sekä `PaletteCutter.MeetingDistance`, `PaletteCutter.AddOrKeep` ja
    `IPathGeometry.Subtract`.

- **Hyväksyntä.** @Pauli hyväksyi tämän tiketin, sen istunnon ratkaisut ja sen ehdottamat termit 4.12. Istunto
  viimeisteli sen luonnoksesta samana päivänä.

- **Lähtökohta** (tiketti 032, 3.12.): `LordHill.ocd`:n kaikki 32 palettileikkuria yhdistyvät oikein 82 sekunnissa ja
  `McHugh Creek.omap`:n kaikki 20 174 sekunnissa (ruskea 128 s), ja `TeanawayValley.ocd`:n keltainen on oikein.
  `TeanawayValley.ocd`:n ruskeassa (3 927 peittoa) 11 068 ääriviivasta 10 828 on yksi ääriviivaryväs rajojen mukaan
  (1,18 miljoonaa pistettä). Sen unioni pareittain karttaobjektien järjestyksessä ilman tarkistusta oli kestänyt yli
  10 minuuttia, kun säiliön uudelleenkäynnistys katkaisi mittauksen, ja koko kartan tarkistus katkesi 58 minuutin
  aikarajaan ruskeassa. `teanaway.omap`:n tarkistus katkesi uudelleenkäynnistykseen.

- **Miksi rypään koko ratkaisee** (luettu Skian lähteestä, ei mitattu: haara `chrome/m119`, jonka SkiaSharp 3.119
  rakentaa). `SKPath.Op` ja `SKPath.Simplify` vertaavat kahden silmukan, joiden rajat ovat päällekkäin, jokaisen
  viiva- ja käyräparin rajoja (`AddIntersectTs`, `SkAddIntersections.cpp`), ja kiertoluvun säde käy läpi kaikkien
  edessään olevien silmukoiden viivat ja käyrät (`SkOpContour::rayCheck`, `SkPathOpsWinding.cpp`). Unionin jälkeen
  `Skia_PathGeometry.OrientForNonzero` testaa kunkin silmukan pisteen jokaista muuta silmukkaa vastaan. Rypään unioni
  kasvaa siis kuten rypään koon neliö, kun sen silmukoiden rajat ovat päällekkäin, ja pitkien korkeuskäyrien rajat
  ketjuttavat `TeanawayValley.ocd`:n ruskean yhdeksi rypääksi. Useimmat korkeuskäyrät eivät kohtaa toisiaan, joten
  kohtaamisten mukaan niistä tulee pieniä ryppäitä. Uomat ja muut korkeuskäyrien poikki kulkevat viivat voivat
  ketjuttaa ne taas suuriksi, ja katkaisu katkaisee nämä ketjut.

- **Istunnon ratkaisut luonnoksen viimeistelyssä** (4.12.; Record.md, "The choices of the session in the draft 033"):
  - **Katkaisu tarvitsee kohtaamisrypäät.** Rajojen mukaisissa rypäissä palat koskettavat toisiaan katkaisujanalla,
    joten ne olisivat samassa rypäässä, ja unioni pareittain kokoaisi pitkän silmukan uudelleen.
  - **Katkaisu kynänjäljelle eikä polulle.** Polun palojen kynänjäljet eivät kohtaisi tarkasti: kummankin palan pään
    pisteet lasketaan sen omasta tangentista liukuluvuin, ja taitepisteessä katkaistusta polusta jäisi pois liitos.
    Tiilten leikkaus jättäisi unioniin saumoja, jotka eivät ole leikkausobjektien paloja (3.12.).
  - **Kokoaminen jättää sisällä olevat silmukat pois.** Luonnos liitti rypäiden unionit rinnakkain sellaisinaan. Se
    antaa oikean alueen nonzero-säännöllä, mutta kun rypään unioni on toisen rypään unionin sisällä, even-odd-sääntö
    tekee siihen reiän, eikä unioni ole eksplisiittinen (tiketin 032 kriteeri). Kahden rypään ääriviivat eivät
    kohtaa, joten kunkin rypään unionin silmukka on kokonaan toisen rypään unionin sisällä tai ulkona.
  - **Algoritmi on `Map`issa.** Ryppäät, katkaisu ja kokoaminen ovat `PaletteCutter.Union`in osia, kuten rajojen
    mukaiset ryppäät nyt, ja niiden geometria (ääriviivahakemisto, pisteen sisäpuolisuus ja käyrien jako) on
    Graphics2D:ssä. Polkugeometria (`IPathGeometry`) antaa edelleen vain grafiikkakirjaston polkuoperaatiot rypään
    unioniin (päätökset "The stroke shape through Graphics2D" ja "The union of a palette cutter through Skia",
    3.12.). Ääriviivahakemisto siirtyy siksi `Skia_PathGeometry`stä Graphics2D:hen, ja polkuoperaatioiden tarkistus
    käyttää sitä sieltä.

- **Työkalu:** `tools/union-probe` haarassa `docs/process-coordination` (`all`).
- **Haara:** `feature/union-duration`, joka juurtuu haaraan `feature/svg-union-form` (0b60d560): siinä ovat
  polkuoperaatioiden tarkistus ja unionin testit.
- **Mitä tämä tiketti ei tee:** se ei aja mittaussarjoja eikä vertaa menetelmiä erikseen (@Pauli, 4.12.). Se ei
  käytä Z-järjestystä, joka ei auta: ylin taso saa rypään kaikki silmukat missä järjestyksessä tahansa. Tiketin 032
  muut avoimet kohdat (Chromium-vertailu, käännökset, trial-kokeilu ja istunnon ratkaisujen läpikäynti) jäävät
  tikettiin 032, ja ne otetaan esiin, jos unionimuotoa jatketaan.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
