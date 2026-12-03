# Palettileikkurin unionin kesto ja sen lyhentäminen
**Kuvaus**
Tiketin 032 palettileikkurin unioni (`PaletteCutter.Union`) ei valmistunut 58 minuutissa `TeanawayValley.ocd`:n
ruskeasta, eikä sen onnistumista nähty, joten @Pauli päätti tiketin 032 epäonnistuneeksi (3.12.). Tämä tiketti tutkii
unionin keston: ensin sen trendin pienemmillä ja yksinkertaisemmilla kartoilla, ja sitten menetelmät, jotka voivat
lyhentää sitä. Kymmenien minuuttien kesto todellisessa kartassa kelpaa, kunhan unioni valmistuu (@Pauli, 3.12.).

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. -->

- [] Trendi: unionin kesto mitataan kartoilla, joiden koko ja monimutkaisuus kasvavat pienistä ja yksinkertaisista
  vaiheen 0 karttoihin (@Pauli, 3.12.). Kartat valitaan testitiedostoista (`src/MapModel/TestFiles`, `src/TestFiles`),
  ja valinta kirjataan. Kustakin palettileikkurista kirjataan ääriviivojen ja pisteiden määrä, suurimman ryhmän koko
  ja unionin kesto polkuoperaatioiden tarkistuksen (`Skia_PathGeometry.Operate`) kanssa ja ilman. Mittaus on
  toistettava työkalulla, ja tulos kertoo, miten kesto riippuu koosta. Sen perusteella arvioidaan
  `TeanawayValley.ocd`:n ruskean kesto.
- [] Menetelmät: kunkin menetelmän vaikutus kestoon mitataan samoilla kartoilla trendiä vastaan:
  - ryhmittely todellisista reunojen leikkauksista rajojen päällekkäisyyden sijaan (reunahakemisto `Boundaries`);
  - pariyhdistys paikallisessa järjestyksessä (Z-järjestys rajojen keskipisteistä);
  - pitkien viivojen katkaisu vapailta kohdilta, joiden lähelle mikään muu ääriviiva ei tule, ja palojen
    ääriviivojen liittäminen yhteen ilman polkuoperaatioita.
- [] Oikeellisuus: unioni on oikea jokaisen mitatun kartan jokaisessa palettileikkurissa (`UnionProbe.dll all
  <kartta> 20`: paksuja eroavia näytteitä ei ole). Kunkin pidetyn menetelmän kanssa unioni pysyy eksplisiittisenä,
  ja sen reunat ovat leikkausobjektien käyrien paloja.
- [] Päätös: tiketti päättyy arvioon, valmistuuko vaiheen 0 neljän kartan unioni ja kuinka kauan se kestää. @Pauli
  päättää sen perusteella, jatketaanko unionimuotoa.
- [] Ajot: haaraan pidetyt muutokset menevät täyden ajon (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukan läpi.

**Lisätiedot**

- **Lähtökohta** (tiketti 032, 3.12.): `LordHill.ocd`:n kaikki 32 palettileikkuria yhdistyvät oikein 82 sekunnissa ja
  `McHugh Creek.omap`:n kaikki 20 174 sekunnissa (ruskea 128 s), ja `TeanawayValley.ocd`:n keltainen on oikein.
  `TeanawayValley.ocd`:n ruskeassa (3 927 peittoa) 11 068 ääriviivasta 10 828 on yksi rajojen päällekkäisyyden ryhmä
  (1,18 miljoonaa pistettä). Sen unioni pareittain karttaobjektien järjestyksessä ilman tarkistusta oli kestänyt yli
  10 minuuttia, kun säiliön uudelleenkäynnistys katkaisi mittauksen, ja koko kartan tarkistus katkesi 58 minuutin
  aikarajaan ruskeassa. `teanaway.omap`:n tarkistus katkesi uudelleenkäynnistykseen.
- **Päätelmä, ei mitattu:** suurin osa työstä menee pareihin, jotka eivät kosketa toisiaan. Korkeuskäyrät leikkaavat
  harvoin, mutta pitkien käyrien rajat ketjuttavat koko kartan yhdeksi ryhmäksi, ja pariyhdistys karttaobjektien
  järjestyksessä tekee jo alemmilla tasoilla välituloksia, jotka kattavat koko kartan.
- **Erilliset ryhmät rinnakkain:** kunkin ryhmän unioni kiertää nonzero-säännöllä 0 tai 1 kertaa, joten erilliset
  ryhmät voi liittää rinnakkain myös sisäkkäin ilman koko kartan suuntausta.
- **Katkaisu ilman saumaa:** vapaalta kohdalta katkaistun viivan palojen unioneissa on sama katkaisureuna samoin
  koordinaatein vastakkaisiin suuntiin, joten sen voi poistaa ja ääriviivat liittää yhteen. Tiilten leikkaus jättäisi
  unioniin saumoja, jotka eivät ole leikkausobjektien paloja (3.12.).
- **Työkalu:** `tools/union-probe` (`all`, `timing`, `timingz`, `verdicts`).
- **Haara:** `feature/union-duration`, joka juurtuu haaraan `feature/svg-union-form` (0b60d560): siinä ovat
  polkuoperaatioiden tarkistus, testit ja luotain.
- **Mitä tämä tiketti ei tee:** tiketin 032 muut avoimet kohdat (Chromium-vertailu, käännökset, trial-kokeilu ja
  istunnon ratkaisujen läpikäynti) jäävät tikettiin 032, ja ne otetaan esiin, jos unionimuotoa jatketaan.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
