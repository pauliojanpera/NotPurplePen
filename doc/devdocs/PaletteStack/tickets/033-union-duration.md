# Palettileikkurin unionin kesto ja sen lyhentäminen
**Kuvaus**
Tiketin 032 palettileikkurin unioni (`PaletteCutter.Union`) ei valmistunut 58 minuutissa `TeanawayValley.ocd`:n
ruskeasta, eikä sen onnistumista nähty, joten @Pauli päätti tiketin 032 epäonnistuneeksi (3.12.). Tämä tiketti
lyhentää unionia niin, että Skian polkuoperaatiot saavat vain pieniä ääriviivarypäitä: ryppäät muodostetaan
kohtaamisten mukaan, pitkien viivamuotojen kynänjäljet katkaistaan, ja unioni kootaan rypäiden unioneista ilman
polkuoperaatioita. Kymmenien minuuttien kesto todellisessa kartassa kelpaa, kunhan unioni valmistuu (@Pauli, 3.12.).

**Hyväksymiskriteerit**

- [] Ääriviivarypäät kohtaamisten mukaan: ääriviivat (`ClippingObject.GetOutlines`) ovat samassa ääriviivarypäässä,
  kun ne kohtaavat suoraan tai rypään muiden ääriviivojen kautta, eivätkä enää rajojen päällekkäisyyden mukaan
  (`PaletteCutter.Connect`). Kaksi ääriviivaa kohtaavat, kun ne tulevat kohtaamisen etäisyydelle toisistaan, ja
  ääriviivahakemisto (`Boundaries`) löytää sen. Etäisyys on yli kaksi kertaa polkuoperaatioiden tarkistuksen raja
  (sata unionin toleranssia, 0,01 mm), joten kahden rypään unionien silmukat (suljetut reunakäyrät) eivät risteä.
  Etäisyys kirjataan.
- [] Kynänjäljen katkaisu: pitkän viivamuodon kynänjälki jaetaan vapailla kohdilla paloiksi suorin katkaisujanoin
  nauhan poikki. Nauhan käyrät jaetaan katkaisujanan päissä de Casteljaun algoritmilla, joten molemmat palat saavat
  saman katkaisujanan samoin pistein vastakkaisiin suuntiin. Palat ovat eri rypäissä: niiden kohtaamista
  katkaisujanalla ei lasketa. Pitkän viivamuodon raja ja vapaan kohdan etäisyys kirjataan.
- [] Unionin kokoaminen: palettileikkurin unioni kootaan rypäiden unioneista ilman polkuoperaatioita. Kokoaminen
  poistaa katkaisujanat ja yhdistää niiden silmukat. Sitten se jättää pois silmukan, jonka piste on toisen rypään
  unionin sisällä, ja pitää muiden suunnan, joten unioni on eksplisiittinen ilman koko kartan suuntausta. Testit
  (`PaletteCutterUnionTests`) tarkistavat sisäkkäiset ryppäät, esimerkiksi renkaan ja sen reiän peittävän kiekon, ja
  katkaistun viivan liittämisen.
- [] Järjestys: korjaus kokeillaan ensin pienillä ja yksinkertaisilla testikartoilla (`src/MapModel/TestFiles`,
  `src/TestFiles`) ja vasta sitten vaiheen 0 kartoilla (@Pauli, 3.12.). Kunkin ajon kesto kirjataan.
- [] Oikeellisuus: unioni on oikea jokaisen kokeillun kartan jokaisessa palettileikkurissa (`UnionProbe.dll all
  <kartta> 20`: paksuja eroavia näytteitä ei ole). Se on eksplisiittinen: luotain vertaa sen näytteitä nonzero- ja
  even-odd-säännöllä, eikä paksuja eroja ole. Sen viivat ovat ääriviivoilla polkuoperaatioiden tarkistuksen rajan
  sisällä, joten sen reunat ovat leikkausobjektien käyrien paloja kuten tiketissä 032.
- [] Vaiheen 0 kartat: unioni valmistuu ja on oikea `LordHill.ocd`:ssä, `McHugh Creek.omap`:ssa,
  `TeanawayValley.ocd`:ssä ja `teanaway.omap`:ssa. Jos se ei valmistu, istunto kertoo sen @Paulille, ja hän päättää,
  jatketaanko unionimuotoa.
- [] Ajot: muutokset menevät täyden ajon (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukan läpi.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se
  toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle.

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
