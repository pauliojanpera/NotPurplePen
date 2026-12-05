# SVG:n unionimuodon loppuosa: vertailu Chromiumissa ja asetuksen käännökset
**Kuvaus**
Tämä tiketti tekee sen, mikä tiketistä [032](032-svg-union-form.md) jäi tekemättä, kun sen haara yhdistettiin deviin
tiketin [033](033-union-duration.md) kanssa (4.12.): unionimuodon SVG:n vertailun Chromiumissa ja unionimuodon asetuksen
käännökset.

**Hyväksymiskriteerit**

- [x] Kuvat: unionimuodon SVG tarkistetaan Chromiumissa Skian koodauksen vaiheen 2 piirtoa vastaan kuten tiketissä 030
  (tiketin 032 kriteeri "Kuvat"). Ero perusmuotoon kirjataan: reunapikseleissä, joissa yhden symbolin osat kohtaavat,
  unionimuoto antaa unionin peiton.
- [x] Käännökset: unionimuodon asetuksen teksti (`CreateSvgCourses_checkBoxUnionForm_Text`, "Write the union form for
  transparency flattening") on käännöstyön 26 käännetyllä kielellä, käännöstyön termein (`../../Translations/Terms.md`).
  Ca, he, id, ku, vec ja zh-HK eivät ole käännettyjä kieliä (@Pauli, 16.11.). Tämä on tiketin 032 kriteerin
  "Toimitettava sovellus" loppuosa: @Pauli kokeili viennin trial-paketista 4.0.438.220.
- [x] Tiketti 032: sen kriteerit "Kuvat" ja "Toimitettava sovellus" merkitään, kun tämä tiketti on tehty.
- [x] Ajot: täysi ajo (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukka menevät läpi.

**Lisätiedot**

- **Yhdistetty deviin** (@Pauli, 5.12.): a592cc3a, jonka puu on kärjen täyden ajon 47452920188 puu.

- **Päätökset:**
  - Unioni ottaa jokaisen viivamuodon pituudesta riippumatta (@Pauli, 4.12., vaihtoehto A istunnon kysymykseen): "A.
    Pelkään vain että sieltä löytyy sitten muuta korjattavaa. Tuo pituusfiltteri on joka tapauksessa ihan väärässä
    kohdassa - sen pitäisi olla siellä missä symboleja tuodaan kartalle." Tiketin 032 raja 0,5 mm
    (`PaletteCutter.ShortestStrokedPath`) jätti unionista pois aitojen poikkiviivat, lyhyimmät katkot ja
    korkeuskäyrien viettoviivat, jotka Skian koodaus piirtää. Muut vaihtoehdot olivat raja mitattuna OCADista ja 0,5 mm.
  - Ohuimpien viivojen erot ovat tunnettuja eroja (@Pauli, 5.12.): "joka tapauksessa enintään 0,01mm leveiden viivojen
    erot ovat suunnistuskartalla täysin merkityksettömiä" ja "nämä tapaukset kirjataan tunnettuna erona". Tapaukset ovat
    kohdassa "Erot perusmuotoon".

- **Erot perusmuotoon:**
  - Reunapikseleissä, joissa yhden symbolin osat kohtaavat, unioni täyttää pikselin, ja Chromium pehmentää
    leikkauspolun reunan, missä Skia pehmentää viitekuvassa kunkin muodon erikseen. Unionimuodon tapauksia verrataan
    toleranssilla `PixelTolerance.UnionForm`, jonka reunatasot ovat tekstin toleranssin 80. Oletustoleranssin
    ulkopuolelle jäivät SVG-silmukassa 47445928929 reunoilla `dbldashlengths7_union` ja `dbldashlengths9_union`
    kaksoisviivojen katkojen liitoksissa 67 tasoa sekä `isomarea_union`, `isomarea9_union` ja `isomarea_nopatbm_union`
    alueiden reunoilla 8 tasoa, ja unionimuodon toleranssilla ne menevät läpi.
  - Tunnetut erot: kymmenessä tapauksessa Chromium peittää tapauksen ohuimmat viivat heikommin kuin viitekuva piirtää
    ne, tai ei lainkaan. Unionimuodossa viiva on palettileikkurin unionin leikkauspolun kaistale, kuvassa enintään
    viidesosa pikselin levyinen. Unioni ottaa viivat: jokaisen viivamuodon polun keskikohta on unionissa (luotaimen
    `dropped`). Perusmuodossa Chromium piirtää samat viivat kynällä kuten viitekuva, ja tapaukset menevät läpi.
    SVG-silmukassa 47448269890 jokainen toleranssin ulkopuolinen pikseli oli puolentoista pikselin sisällä tällaisesta
    viivasta (luotaimen `near`):

    | Tapaus | Viiva kartalla | Viiva kuvassa | Pikseleitä toleranssin ulkopuolella | Suurin ylitys (tasoa) |
    | --- | --- | --- | ---: | ---: |
    | `simpletext_union`, `simpletext9_union` | 0,01 mm | 0,11 px | 196 | 21 |
    | `simpletext_light_union`, `simpletext9_light_union` | 0,01 mm | 0,11 px | 149 | 7 |
    | `midaligntext10_union` | 0,01 mm | 0,076 px | 16 | 13 |
    | `topaligntext10_union` | 0,01 mm | 0,064 px | 122 | 9 |
    | `framing_ocad7_union` | 0,01 mm | 0,19 px | 48 | 19 |
    | `frametext2_union` | 0,03 mm | 0,11 px | 62 | 16 |
    | `decreasesymbols_union`, `decreasesymbols6_union` | 0,01 mm | 0,041 px | 1 862 | 31 |

    `RenderingComparisonTests.KnownDifferences` erottaa ne syineen (`ThinLinesInTheClip`). `frametext2`:n viiva on 0,03
    mm: istunto otti senkin tunnetuksi eroksi, koska päätös koski näitä kymmentä tapausta, vaikka sen peruste puhuu
    enintään 0,01 mm:n viivoista.

- **Toteutus** (haara `feature/svg-union-form-finish`, 34294411, juurtuu deviin e92943d7):
  - 23b5cdce kirjoittaa jokaisen kartta-alueen ja kuviotäytön tapauksen myös unionimuodossa (`<nimi>_union`,
    `ComparisonCase.UnionForm`) kartasta, joka tekee unioninsa Skian geometrisilla muunnoksilla, ja vertaa Chromiumin
    kuvaa tapauksen perusmuodon viitekuvaan (`ComparisonCase.ReferenceName`), koska Skian koodaus piirtää molemmat
    muodot samoin. Geometrian tarkistus lukee palettiväripeittojen elementit, jotka unionimuoto pitää vain piilotetussa
    osumakerroksessa, ja selaintarkistus vertaa perusmuotoa, joten unionimuodon tapausta verrataan vain sen kuvalla.
  - 68b51039 kääntää asetuksen tekstin muille 24 käännetylle kielelle ja en-GB:lle. Englanti ja suomi tulivat tiketissä
    032. Käännöstyön termeissä (`../../Translations/terms.csv`) ei ole tekstin sanoja, ja kukin käännös käyttää
    läpinäkyvyyden litistyksen termiä, jota kielen grafiikkaohjelmat käyttävät. `check.py` ei antanut virheitä eikä
    varoituksia.
  - 027b29a1 tarkistaa, että polkuoperaation tulos täyttää jokaisen operandin jokaisen ääriviivan vieressä
    (`Skia_PathGeometry.ContoursHold`): piste kummallakin puolella ääriviivan pisimmän viivan tai käyrän keskeltä, oli
    pala miten lyhyt tahansa. `LordHill.ocd`:n kasvillisuusrajan kolmen 0,25 mm:n pisteen ja lyhyen jyrkänteen unioni,
    jossa kaksi pistettä oli päällekkäin, jätti kolmannen pois, eikä tuloksessa ollut mitään sen vieressä.
  - c651a948 poistaa rajan 0,5 mm (päätös A) unionista ja testien vertailusta, ja `UnionOfTheBlackOfLordHillIsRight`
    tarkistaa `LordHill.ocd`:n mustan unionin, joka ottaa nyt lyhyet jyrkänteet.
  - 0db28647 vertaa unionimuodon tapauksia toleranssilla `PixelTolerance.UnionForm`.
  - 34294411 erottaa tunnetut erot (`RenderingComparisonTests.KnownDifferences`), ja
    `ImageComparison.DescribeDifference` antaa toleranssin ulkopuolisten pikselien määrän.
  - Ajot: SVG-silmukat 47437691105 (`svg/svg-union-form-finish` 68ee208e, kärki 68b51039), 47445928929 (fb534a47,
    kärki c651a948) ja 47448269890 (3237d427, kärki 0db28647) antoivat unionimuodosta 60, 15 ja 10 epäonnistunutta.
    Täydet ajot (`wip/linux/svg-union-form-finish`, `--base dev`): 68b51039:n (529360ca: Tests 47437699542, Build
    47437699362, trial 4.0.446.220) ja 0db28647:n (9f243464: Tests 47448274530, Build 47448274520, trial 4.0.448.220)
    päättyivät tuloksella success. c651a948:n Tests 47445932737 (a58b38e7) kaatui Visual C++ 2010 -ajonaikaisen
    kirjaston asennukseen ryhmässä PurplePen, ja sen Build 47445932735 (trial 4.0.447.220) meni läpi. Kärjen 34294411
    täysi ajo (523c9322: Tests 47452920188, Build 47452919998, trial 4.0.452.220) meni läpi, ja sen SVG-silmukka
    47452910232 (`svg/svg-union-form-finish` 39b955ce) antoi 1061 läpi, 0 epäonnistunutta ja 10 tunnettua eroa.

- **Istunnon ratkaisut toteutuksessa** (5.12.; Record.md, "The choices of the session in ticket 034"):
  - Tunnettu ero erotetaan kuten selaintarkistus erottaa dokumenttinsa (`SetApartDocument`): tapausta verrataan
    edelleen, se päättyy ohitettuna syineen, kun sen kuvassa on enintään yhtä monta pikseliä toleranssin ulkopuolella
    kuin erotettaessa ja muut tarkistukset menevät läpi, ja se epäonnistuu, kun se vastaa viitekuvaansa tai eroaa
    enemmän. Syy menee silmukan tuloksiin (`known-differences/<nimi>.txt`). SVG-silmukan raportti
    (`.github/scripts/report-svg-loop.ps1` basessa) ei tunne tunnettuja eroja: se laskee ne testeihin, jotka eivät
    ajaneet.
  - Unionimuodon tapaus verrataan perusmuodon viitekuvaan, eikä unionimuodolle tallenneta omia viitekuvia.
  - Polkuoperaation tarkistus ottaa jokaisen operandin jokaisen ääriviivan pisimmän palan, eikä sillä ole
    pituusrajaa: pisteen kartioleikkaukset tulevat unioniin 0,012 mm:n neliöllisinä käyrinä.

- **Hyväksyntä.** @Pauli 4.12.: "Kirjoita tiketti ja ota se työn alle. Kyllä se on aika selvää, mitä siitä puuttuu. Se
  mitä 032:sta jäi tekemättä."

- **Lähtökohta:** tiketin 032 kohta "Yhdistetty deviin" (4.12.).

- **Haara:** `feature/svg-union-form-finish`, joka juurtuu `dev`iin (e92943d7), kuten palettipinotyön haarat (päätös
  "The palette-stack branch is closed", 4.12.).

**Erotetut alatehtävät**

<!-- Ei vielä. -->
