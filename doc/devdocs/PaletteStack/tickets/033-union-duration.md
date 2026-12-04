# Palettileikkurin unionin kesto ja sen lyhentäminen
**Kuvaus**
Tiketin 032 palettileikkurin unioni (`PaletteCutter.Union`) ei valmistunut 58 minuutissa `TeanawayValley.ocd`:n
ruskeasta, eikä sen onnistumista nähty, joten @Pauli päätti tiketin 032 epäonnistuneeksi (3.12.). Tämä tiketti mittaa
ensin unionin keston trendin pienemmillä ja yksinkertaisemmilla kartoilla (@Pauli, 3.12.), sitten menetelmät, jotka
voivat lyhentää sitä, ja päättyy arvioon vaiheen 0 neljän kartan unionista. Kymmenien minuuttien kesto todellisessa
kartassa kelpaa, kunhan unioni valmistuu (@Pauli, 3.12.).

**Hyväksymiskriteerit**

- [] Trendi: unionin kesto mitataan haaran `feature/svg-union-form` unionilla (0b60d560) kartoilla, joiden koko ja
  monimutkaisuus kasvavat pienistä ja yksinkertaisista vaiheen 0 karttoihin (@Pauli, 3.12.). Kartat valitaan
  testitiedostoista (`src/MapModel/TestFiles`, `src/TestFiles`), ja valinta kirjataan perusteineen. Niiden joukossa
  ovat saman maaston kartat koon mukaan: `teanwest.ocd`, `TeanawayClipped.ocd` ja `TeanawayValley.ocd`. Kustakin
  palettileikkurista kirjataan:
  - ääriviivojen (`ClippingObject.GetOutlines`) määrä ja niiden silmukoiden, viivojen ja käyrien määrät, ja samat
    suurimmasta ääriviivarypäästä;
  - päällekkäisten rajojen tulosumma Q = Σ nᵢnⱼ niiden silmukkaparien (i, j) yli, joiden rajat ovat päällekkäin
    samassa rypäässä, parit i = j mukaan lukien, kun nᵢ on silmukan i viivojen ja käyrien määrä;
  - unionin kesto polkuoperaatioiden tarkistuksen (`Skia_PathGeometry.Operate`) kanssa ja ilman.

  Mittaus on toistettava luotaimella (`tools/union-probe`). Se kirjaa kunkin palettileikkurin tuloksen heti, joten
  säiliön uudelleenkäynnistys ei hävitä valmiita, ja kesto, joka ylittää mittauksen aikarajan, kirjataan alarajana.
  Tulos kertoo, miten kesto riippuu Q:sta ja silmukoiden määrästä. Sen perusteella arvioidaan `TeanawayValley.ocd`:n
  ruskean kesto.
- [] Menetelmät: kunkin menetelmän vaikutus kestoon mitataan samoilla kartoilla trendiä vastaan:
  - **Ääriviivarypäät kohtaamisten mukaan.** Ääriviivat ovat samassa ääriviivarypäässä, kun ne kohtaavat suoraan tai
    rypään muiden ääriviivojen kautta, eivätkä enää rajojen päällekkäisyyden mukaan (`PaletteCutter.Connect`). Kaksi
    ääriviivaa kohtaavat, kun ne tulevat kohtaamisen etäisyydelle toisistaan, ja ääriviivahakemisto (`Boundaries`)
    löytää sen. Etäisyys on yli kaksi kertaa polkuoperaatioiden tarkistuksen raja (sata unionin toleranssia,
    0,01 mm), joten kahden rypään unionien silmukat eivät risteä. Kunkin rypään unionin tekevät polkuoperaatiot, ja
    unionin kokoaminen tekee rypäiden unioneista palettileikkurin unionin ilman polkuoperaatioita.
  - **Unioni pareittain Z-järjestyksessä** ääriviivojen rajojen keskipisteistä (`timingz`), rajojen mukaisissa
    rypäissä ja kohtaamisrypäissä.
  - **Kynänjäljen katkaisu** kohtaamisrypäiden kanssa: pitkän viivamuodon kynänjälki jaetaan vapailla kohdilla
    paloiksi katkaisujanoin, palat ovat eri rypäissä, ja unionin kokoaminen liittää ne katkaisujanoista. Pitkän
    viivamuodon raja ja vapaan kohdan etäisyys kirjataan.

  Haaraan pidetään menetelmät, jotka lyhentävät kestoa, ja valinta kirjataan mittauksineen.
- [] Oikeellisuus: pidetyillä menetelmillä unioni on oikea jokaisen mitatun kartan jokaisessa palettileikkurissa
  (`UnionProbe.dll all <kartta> 20`: paksuja eroavia näytteitä ei ole). Se on eksplisiittinen: luotain vertaa sen
  näytteitä nonzero- ja even-odd-säännöllä, eikä paksuja eroja ole. Sen viivat ovat ääriviivoilla polkuoperaatioiden
  tarkistuksen rajan sisällä, joten sen reunat ovat leikkausobjektien käyrien paloja kuten tiketissä 032.
- [] Päätös: tiketti päättyy arvioon tai mittaukseen siitä, valmistuuko vaiheen 0 neljän kartan (`LordHill.ocd`,
  `McHugh Creek.omap`, `TeanawayValley.ocd` ja `teanaway.omap`) unioni pidetyillä menetelmillä ja kuinka kauan se
  kestää. @Pauli päättää sen perusteella, jatketaanko unionimuotoa.
- [] Ajot: haaraan pidetyt muutokset menevät täyden ajon (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukan läpi.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se
  toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle.

- **Lähtökohta** (tiketti 032, 3.12.): `LordHill.ocd`:n kaikki 32 palettileikkuria yhdistyvät oikein 82 sekunnissa ja
  `McHugh Creek.omap`:n kaikki 20 174 sekunnissa (ruskea 128 s), ja `TeanawayValley.ocd`:n keltainen on oikein.
  `TeanawayValley.ocd`:n ruskeassa (3 927 peittoa) 11 068 ääriviivasta 10 828 on yksi ääriviivaryväs rajojen mukaan
  (1,18 miljoonaa pistettä). Sen unioni pareittain karttaobjektien järjestyksessä ilman tarkistusta oli kestänyt yli
  10 minuuttia, kun säiliön uudelleenkäynnistys katkaisi mittauksen, ja koko kartan tarkistus katkesi 58 minuutin
  aikarajaan ruskeassa. `teanaway.omap`:n tarkistus katkesi uudelleenkäynnistykseen.

- **Skian polkuoperaatioiden kustannus** (luettu Skian lähteestä, ei mitattu: haara `chrome/m119`, jonka SkiaSharp
  3.119 rakentaa, `SkPathOpsOp.cpp`, `SkAddIntersections.cpp` ja `SkPathOpsWinding.cpp`). `SKPath.Op` ja
  `SKPath.Simplify` lajittelevat operandiensa kaikki silmukat rajojen yläreunan mukaan ja vertaavat kunkin silmukan
  rajoja jokaiseen seuraavaan, jonka yläreuna on sen alareunan yläpuolella. Kahdesta silmukasta, joiden rajat ovat
  päällekkäin, ne vertaavat jokaisen viiva- ja käyräparin rajoja (`AddIntersectTs`), joten leikkausten haku kasvaa
  kuten Q. Kiertoluvut ne laskevat säteillä: kustakin ketjusta, jonka kiertoluku ei ole vielä tiedossa, lähtee säde,
  joka käy läpi kaikkien sen edessä olevien silmukoiden viivat ja käyrät (`FindSortableTop`,
  `SkOpContour::rayCheck`). Unionin jälkeen `Skia_PathGeometry.OrientForNonzero` testaa kunkin silmukan pisteen
  jokaista muuta silmukkaa vastaan. Rypään unioni kasvaa siis kuten rypään koon neliö, kun sen silmukoiden rajat ovat
  päällekkäin, ja pitkien korkeuskäyrien rajat ketjuttavat `TeanawayValley.ocd`:n ruskean yhdeksi rypääksi.

- **Istunnon ratkaisut luonnoksen viimeistelyssä** (4.12.; Record.md, "The choices of the session in the draft 033"):
  - **Z-järjestys voi hidastaa.** Unioni pareittain antaa joka tasolla polkuoperaatioille operandiensa kaikki
    silmukat uudelleen. Silmukat, jotka eivät yhdisty, kuten toisiaan koskettamattomat korkeuskäyrät, ovat
    paikallisessa järjestyksessä samassa operaatiossa jo alemmilla tasoilla, ja niiden parit käsitellään joka
    ylemmällä tasolla, enintään noin log₂ n kertaa. Satunnaisessa järjestyksessä pari on samassa operaatiossa tasolla k
    todennäköisyydellä noin 2^k / n, eli keskimäärin noin kahdesti, ja karttaobjektien järjestys on näiden välissä.
    Z-järjestys nopeuttaa siis vain rypäitä, joiden silmukat yhdistyvät. Se mitataan silti, koska luotaimessa on sille
    komento.
  - **Katkaisu tarvitsee kohtaamisrypäät.** Rajojen mukaisissa rypäissä kynänjäljen palat koskettavat toisiaan
    katkaisujanalla, joten ne ovat samassa rypäässä, ja unioni pareittain kokoaa pitkän silmukan uudelleen ylemmillä
    tasoilla. Kohtaamisrypäissä palojen kohtaamista katkaisujanalla ei lasketa.
  - **Katkaisu kynänjäljelle eikä polulle.** Suora katkaisujana kynänjäljen nauhan poikki vapaassa kohdassa jakaa
    nauhan käyrät de Casteljaun algoritmilla, ja molemmat palat saavat saman katkaisujanan samoin pistein
    vastakkaisiin suuntiin. Polun palojen kynänjäljet eivät kohtaisi tarkasti: kummankin palan pään pisteet lasketaan
    sen omasta tangentista liukuluvuin, ja taitepisteessä katkaistusta polusta jäisi pois liitos. Tiilten leikkaus
    jättäisi unioniin saumoja, jotka eivät ole leikkausobjektien paloja (3.12.).
  - **Kokoaminen jättää sisällä olevat silmukat pois.** Luonnos liitti rypäiden unionit rinnakkain sellaisinaan. Se
    antaa oikean alueen nonzero-säännöllä, mutta kun rypään unioni on toisen rypään unionin sisällä, even-odd-sääntö
    tekee siihen reiän, eikä unioni ole eksplisiittinen (tiketin 032 kriteeri). Kahden rypään ääriviivat eivät
    kohtaa, joten kunkin rypään unionin silmukka on kokonaan toisen rypään unionin sisällä tai ulkona. Kokoaminen
    yhdistää ensin palat katkaisujanoista, jättää sitten pois silmukan, jonka piste on toisen rypään unionin sisällä,
    ja pitää muiden suunnan. Unioni on siis eksplisiittinen ilman koko kartan suuntausta.
  - **Menetelmät ovat unionin omaa algoritmia `Map`issa.** Ryppäät, järjestys, katkaisu ja kokoaminen ovat
    `PaletteCutter.Union`in osia, kuten rajojen mukaiset ryppäät nyt, ja niiden geometria (ääriviivahakemisto, pisteen
    sisäpuolisuus ja käyrien jako) on Graphics2D:ssä. Polkugeometria (`IPathGeometry`) antaa edelleen vain
    grafiikkakirjaston polkuoperaatiot rypään unioniin (päätökset "The stroke shape through Graphics2D" ja "The union
    of a palette cutter through Skia", 3.12.). Ääriviivahakemisto siirtyy siksi `Skia_PathGeometry`stä
    Graphics2D:hen, ja polkuoperaatioiden tarkistus käyttää sitä sieltä.
  - **Mittaukset** tehdään yhdellä säikeellä pilvisäiliössä, jonka ytimet ja muisti kirjataan tulosten kanssa.

- **Työkalu:** `tools/union-probe` haarassa `docs/process-coordination` (`all`, `timing`, `timingz`, `verdicts`), jota
  tiketti laajentaa mittauksiinsa.
- **Haara:** `feature/union-duration`, joka juurtuu haaraan `feature/svg-union-form` (0b60d560): siinä ovat
  polkuoperaatioiden tarkistus ja unionin testit.
- **Mitä tämä tiketti ei tee:** tiketin 032 muut avoimet kohdat (Chromium-vertailu, käännökset, trial-kokeilu ja
  istunnon ratkaisujen läpikäynti) jäävät tikettiin 032, ja ne otetaan esiin, jos unionimuotoa jatketaan.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
