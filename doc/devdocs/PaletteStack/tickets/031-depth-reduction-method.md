# Värisyvyyden typistysmenetelmä musteelle

**Kuvaus**

Kartan vienti yhden bitin syvyiseksi CMYK-rasteriksi typistää jokaisen musteen värierottelun yhteen bittiin pikseliä kohden. Muste kantaa typistysmenetelmän, ja menetelmä voi olla muukin kuin kynnysmenetelmä. Palettiväri valitsee musteen, ja kun sama ulkoasu tarvitaan kahdella menetelmällä, musteita on kaksi.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. -->

- [] Typistysmenetelmä on oma entiteettinsä, jolla on nimi ja menetelmän omat parametrit. Kynnysmenetelmän parametri on kynnystaulukko tai sen taajuus ja kulma; virheenhajotuksen parametreja ovat kerroinmatriisi, skannausjärjestys ja reunakäsittely.
- [] Muste kantaa typistysmenetelmän, rasteritiheyden ja -kulman vieressä. Menetelmä on valinnainen: kun sitä ei ole määritelty, vienti käyttää oletusmenetelmäänsä.
- [] Kahdella musteella voi olla sama CMYK-ulkoasu ja eri typistysmenetelmä.
- [] Nykyinen piirto ei muutu. Typistys on vientireitin asia, eikä se kuulu vaiheisiin 1 ja 2.
- [] Menetelmä säilyy tuonnin ja viennin kierroksessa niissä muodoissa, jotka osaavat kantaa sen.
- [] Testit kattavat kartan, jossa kaksi mustetta on samalla CMYK-ulkoasulla ja eri menetelmällä, ja jossa niitä käyttävien palettivärien peitot ovat päällekkäin.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle.

- **Menetelmä kuuluu musteelle, koska typistys on musteoperaatio.** Typistys typistää värierottelun, joka on yhden musteen peitto (speksi, luku "The inks"). Siinä kohdassa on muste ja sen peitto, eikä palettiväriä enää ole. Muste kantaa jo saman lajin tietoa, nimittäin rasteritiheyden ja -kulman silloin kun ne on määritelty (tiketti [001](001-inks.md)), ja menetelmä sopii niiden viereen.

- **Symboliston suunnittelijan valinta säilyy.** Hän valitsee symbolille palettivärin omalla perusteellaan, symbolilajin tai muun kriteerin mukaan (@Pauli). Kun sama ulkoasu tarvitaan kahdella menetelmällä, palettivärit viittaavat eri musteisiin, joilla on sama CMYK-ulkoasu ja eri menetelmä. Kaksi mustetta samalla ulkoasulla on jo nyt mahdollista, koska spottimuste on oma identiteettinsä.

- **Mitään ei tarvitse kuljettaa.** Palettiväri valitsee musteen, värierottelu on musteen peitto, ja typistys lukee menetelmän musteesta. Jos menetelmä olisi palettivärillä, se pitäisi kuljettaa värierottelun rakentamisen läpi pikselikohtaisena lisätietona, koska värierottelussa ei ole palettiväriä.

- **Vaihtoehto, jota ei valittu: menetelmä palettivärille.** Menetelmän valinta seuraa sisältöä, ja palettivärillä se olisi siellä missä valinta tehdään. Päällekkäisten peittojen ristiriitaan olisi sääntö: värierottelu rakentuu palettijärjestyksessä korvaavasti, sillä puuttuva osuus jättää erottelun ennalleen, osuus 0 % pyyhkii sen ja positiivinen osuus asettaa peiton, joten ylin palettiväri määräisi. Sääntö vastaa kuitenkin kysymykseen kumpi voittaa eikä kysymykseen kuuluuko menetelmä sinne, eikä typistys näe palettiväriä.

- **Auki: nelivärireitin latistus.** Kun kartta viedään prosessimusteille, spottimusteet muunnetaan C:ksi, M:ksi, Y:ksi ja K:ksi, eikä menetelmä seuraa mukana. Kaksi eri menetelmän mustetta päätyy silloin samaan kanavaan, ja kanavasta typistetään yksi bitti; peittoja ei voi typistää erikseen ja yhdistää jälkikäteen, koska kahden 50 %:n rasterin unioni on noin 75 % eikä 100 %. Tämä on vientireitin kysymys, ja se koskee yhtä lailla menetelmää palettivärillä. Musteilla ei ole keskinäistä järjestystä — järjestys on palettivärin ominaisuus (`Priority`) — joten ratkaisusääntö ei tule järjestyksestä.

- **Menetelmää ei voi kirjata mihinkään yleiseen vektoriformaattiin.** PostScript, PDF, PCL ja PCL XL antavat typistyksen parametrit, ja kaikissa neljässä se on kynnystaulukko tai pistefunktio. SVG, XPS ja CGM eivät anna mitään. Lähin on JDF, joka nimeää menetelmän tyyppinä (`AM`, `FM`, `Hybrid`), mutta se on työmääräin eikä grafiikkaformaatti, ja se nimeää menetelmän työlle eikä värille. Syy ei ole tekninen: virheenhajotuksen voisi määritellä bitilleen kuten PNG:n suodattimet tai CCITT G4 on määritelty. Sitä ei vain ole tehty, koska rasterointi on RIP-valmistajien kilpailuetu ja PostScriptin halftone-malli on valoladonnan AM-rasterista vuodelta 1985.

  Siitä seuraa, että vientimuoto kantaa menetelmän vain omana merkintänään, jonka NotPurplePenin oma vienti kirjoittaa ja oma typistäjä lukee. SVG on siihen kätevin, koska XML-nimiavaruus on tehty juuri tähän; PDF vaatisi optional content groupin tai `/PieceInfo`-rakenteen.

- **Mistä tarve tulee.** Kartta tulostetaan laitteelle, joka ottaa yhden bitin syvyisen nelikanavaisen CMYK-rasterin sellaisenaan. Typistys tehdään ennen laitetta, eikä laite typistä mitään. Mittaukset tuon reitin päästä ovat toisessa projektissa (`brother-revisited`, `BSI_PROTOCOL.md` kohdat 3.3.6 ja 7.12).

- **Nykytila.** Musteella on nimi, ulkoasun CMYK-arvo sekä rasteritiheys ja -kulma silloin kun ne on määritelty (tiketti [001](001-inks.md)). Palettiväri on musteiden kooste, jonka mustekomponenteilla on muste ja kerroin 0–1. Kummallakaan ei ole typistysmenetelmää.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
