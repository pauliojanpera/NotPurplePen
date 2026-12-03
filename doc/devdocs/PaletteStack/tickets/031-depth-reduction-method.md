# Värisyvyyden typistysmenetelmä musteelle

**Kuvaus**

Kartan vienti yhden bitin syvyiseksi CMYK-rasteriksi typistää jokaisen musteen värierottelun yhteen bittiin pikseliä kohden. Muste kantaa typistysmenetelmän, ja menetelmä voi olla muukin kuin kynnysmenetelmä. Palettiväri valitsee musteen, ja kun sama ulkoasu tarvitaan kahdella menetelmällä, musteita on kaksi.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. -->

- [] Typistysmenetelmä on oma entiteettinsä, jolla on nimi ja menetelmän omat parametrit. Kynnysmenetelmän parametri on kynnystaulukko tai sen taajuus ja kulma; virheenhajotuksen parametreja ovat kerroinmatriisi, skannausjärjestys ja reunakäsittely.
- [] Muste kantaa typistysmenetelmän rasterin (`InkScreen`) tilalla: rasteritiheys ja -kulma ovat kynnysmenetelmän parametreja. Menetelmä on valinnainen: kun sitä ei ole määritelty, vienti käyttää oletusmenetelmäänsä.
- [] Kahdella musteella voi olla sama CMYK-ulkoasu ja eri typistysmenetelmä.
- [] Nykyinen piirto ei muutu. Typistys on vientireitin asia, eikä se kuulu vaiheisiin 1 ja 2.
- [] Jokainen koodaus, joka kirjaa mustedataa, kirjaa myös menetelmän. Menetelmä säilyy tuonnin ja viennin kierroksessa.
- [] Nelivärireitillä kunkin musteen osuus prosessikanavasta typistetään sen omalla menetelmällä, ja kanavan bitit ovat typistysten unioni. Saman menetelmän musteet yhdistetään ennen typistystä.
- [] Testit kattavat kartan, jossa kaksi mustetta on samalla CMYK-ulkoasulla ja eri menetelmällä, ja jossa niitä käyttävien palettivärien peitot ovat päällekkäin.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle. Se pysyy luonnoksena, kunnes piirtotilojen tiketti on kirjoitettu, koska typistys käsittelee värierotteluja, jotka vasta se tekee (@Pauli, 3.12.). Kun luonnos täydennetään, siihen tulevat menetelmän asettaminen Avalonian sovelluksessa, menetelmän merkintä kuhunkin tiedostomuotoon ja sanastomerkinnät sen sanoille (typistys, typistysmenetelmä, nelivärireitti, kynnysmenetelmä, virheenhajotus).

- **Typistys lukee menetelmän musteesta.** Se typistää värierottelun, joka on yhden musteen peitto (speksi, luku "The inks"). Muste on siis ainoa entiteetti, joka on läsnä typistyshetkellä. Se kantaa jo kynnysmenetelmän parametrit, rasteritiheyden ja -kulman, silloin kun ne on määritelty (tiketti [001](001-inks.md)), ja typistysmenetelmä tulee niiden tilalle (@Pauli, 3.12.).

- **Symboliston suunnittelija valitsee symbolille palettivärin** omalla perusteellaan, symbolilajin tai muun kriteerin mukaan (@Pauli). Kun sama ulkoasu tarvitaan kahdella menetelmällä, palettivärit viittaavat eri musteisiin, joilla on sama CMYK-ulkoasu ja eri menetelmä. Kaksi mustetta samalla ulkoasulla on jo nyt mahdollista, koska spottimuste on oma identiteettinsä.

- **Nelivärireitti** (@Pauli, 3.12., vaihtoehto A4). Kun kartta viedään prosessimusteille, spottimusteet muunnetaan C:ksi, M:ksi, Y:ksi ja K:ksi, ja useamman musteen osuudet voivat osua samaan kanavaan. Kunkin musteen osuus kanavasta typistetään sen omalla menetelmällä, ja kanavan bitit ovat näiden typistysten unioni. Saman menetelmän musteet yhdistetään ennen typistystä, koska samat kuviot osuisivat piste pisteen päälle. Musteet yhdistyvät kanavaan kertolaskuna, 1 − Π(1 − sᵢ·kᵢ), kuten speksin simuloitu päällepainatus ne yhdistää (luku 04, "The rendering modes"), ja riippumattomien kuvioiden unioni antaa saman odotusarvon: kahden 50 %:n peiton päällekkäisyys on 75 %. Eri menetelmien kuvioiden korrelaatio näkyy päällekkäisyyksissä peiton poikkeamana ja interferenssikuviona, mutta tilanne on äärimmäinen reunatapaus (@Pauli). Typistys ei näin tarvitse palettitietoa, musteiden järjestystä eikä menetelmäkarttaa.

- **Menetelmää ei voi kirjata mihinkään yleiseen vektoriformaattiin.** PostScript, PDF, PCL ja PCL XL antavat typistyksen parametrit, ja kaikissa neljässä se on kynnystaulukko tai pistefunktio. SVG, XPS ja CGM eivät anna mitään. Lähin on JDF, joka nimeää menetelmän tyyppinä (`AM`, `FM`, `Hybrid`), mutta se on työmääräin eikä grafiikkaformaatti, ja se nimeää menetelmän työlle eikä värille. Syy ei ole tekninen: virheenhajotuksen voisi määritellä bitilleen kuten PNG:n suodattimet tai CCITT G4 on määritelty. Sitä ei vain ole tehty, koska rasterointi on RIP-valmistajien kilpailuetu ja PostScriptin halftone-malli on valoladonnan AM-rasterista vuodelta 1985.

  Siitä seuraa, että menetelmä on vientimuodossa oma merkintänsä, jonka NotPurplePenin oma vienti kirjoittaa ja oma typistäjä lukee.

- **Mistä tarve tulee.** Kartta tulostetaan laitteelle, joka ottaa yhden bitin syvyisen nelikanavaisen CMYK-rasterin sellaisenaan. Typistys tehdään ennen laitetta, eikä laite typistä mitään. Mittaukset tuon reitin päästä ovat toisessa projektissa (`brother-revisited`, `BSI_PROTOCOL.md` kohdat 3.3.6 ja 7.12).

- **Nykytila.** Musteella on nimi, ulkoasun CMYK-arvo sekä rasteritiheys ja -kulma silloin kun ne on määritelty (tiketti [001](001-inks.md)). Palettiväri on musteiden kooste, jonka mustekomponenteilla on muste ja kerroin 0–1. Kummallakaan ei ole typistysmenetelmää.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
