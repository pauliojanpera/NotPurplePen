# Värisyvyyden typistysmenetelmä palettivärille

**Kuvaus**

Kartan vienti yhden bitin syvyiseksi CMYK-rasteriksi typistää jokaisen musteen peiton yhteen bittiin pikseliä kohden. Palettiväri kantaa typistysmenetelmän, ja menetelmä voi olla muukin kuin kynnysmenetelmä.

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. Auki on, miten palettivärin tieto kulkee vaiheen 2 läpi typistykseen. -->

- [] Typistysmenetelmä on oma entiteettinsä, jolla on nimi ja menetelmän omat parametrit. Kynnysmenetelmän parametri on kynnystaulukko tai sen taajuus ja kulma; virheenhajotuksen parametreja ovat kerroinmatriisi, skannausjärjestys ja reunakäsittely.
- [] Menetelmä on valinnainen. Kun sitä ei ole määritelty, vienti käyttää oletusmenetelmäänsä, ja nykyinen piirto ei muutu.
- [] Menetelmä säilyy tuonnin ja viennin kierroksessa niissä muodoissa, jotka osaavat kantaa sen.
- [] Palettiväri kantaa typistysmenetelmän. Kaksi palettiväriä, joilla on sama ulkoasun CMYK-arvo, voivat typistyä eri menetelmillä.
- [] Kun kaksi eri menetelmän palettiväriä asettaa saman musteen peiton samaan pikseliin, menetelmän antaa se palettiväri, joka asetti peiton: ylin palettijärjestyksessä.
- [] Testit kattavat tapauksen, jossa kaksi palettiväriä käyttää samaa mustetta eri menetelmillä ja niiden peitot ovat päällekkäin.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle.

- **Menetelmä kuuluu palettivärille.** Symboliston suunnittelija valitsee symbolille palettivärin omalla
  perusteellaan, symbolilajin tai muun kriteerin mukaan, ja menetelmä on silloin siellä missä valinta tehdään
  (@Pauli). Tämä on myös se tarve, josta tiketti syntyi: pohjapinta ja hiusviiva kaipaavat eri menetelmää, vaikka
  molemmat tulostuisivat samalla musteella.

- **Päällekkäisten peittojen ristiriita ei synny, koska värierottelu on korvaava.** Musteen värierottelu rakentuu
  palettijärjestyksessä, eikä se ole kontribuutioiden summa: puuttuva osuus jättää erottelun ennalleen, osuus 0 %
  pyyhkii sen ja positiivinen osuus **asettaa** peiton (speksi, luku "The inks"). Musteen peitto pikselissä tulee siis
  siitä palettiväristä, joka ylimpänä asetti sen. Sama palettiväri asettaa myös menetelmän, eikä uutta sääntöä
  tarvita.

- **Musteilla ei ole keskinäistä järjestystä.** Muste on `colorant identity`, jolla on nimi, CMYK-ulkoasu sekä
  rasteritiheys ja -kulma; järjestys on palettivärin ominaisuus (`Priority`, paikka palettijärjestyksessä), ja speksin
  mukaan musteet ovat riippumattomia palettiväreistä ja leikkureista. Menetelmä musteella ei siksi saisi järjestyksestä
  ratkaisusääntöä, toisin kuin palettivärillä.

- **Vaihtoehto, jota ei valittu: menetelmä musteelle.** Muste kantaa jo rasteritiheyden ja -kulman (tiketti
  [001](001-inks.md)), ja typistys tapahtuu fyysisesti musteen tasolla, yksi bitti musteelle pikseliä kohden. Palettiväri
  valitsisi eri menetelmälle eri musteen, jolloin typistys pysyisi puhtaasti kanavakohtaisena. Kaksi eri menetelmän
  mustetta latistuu kuitenkin nelivärireitillä samaan prosessikanavaan, ja kanavasta typistetään yksi bitti: peittoja ei
  voi typistää erikseen ja yhdistää jälkikäteen, koska kahden 50 %:n rasterin unioni on noin 75 % eikä 100 %. Sama
  ristiriita siis palaisi, ja ilman järjestystä sille ei olisi sääntöä.

- **Mitä typistys tarvitsee vaiheelta 2.** Vaihe 2 koostaa palettierottelut peittävyydellä ja sekoitustilalla, ja sen
  tulos on jatkuvasävyinen. Menetelmä on palettivärillä, joten typistys tarvitsee värin rinnalla tiedon siitä, mikä
  palettiväri asetti kunkin musteen peiton kussakin pikselissä. Miten se kulkee vaiheen 2 läpi, on tämän tiketin
  ratkaistava.

- **Typistys ei ole koostamista.** Vaihe 2 tuottaa jatkuvasävyisen tuloksen, ja typistys on sen jälkeen. Tämä tiketti ei muuta vaiheita 1 ja 2 eikä piirtoa.

- **Menetelmää ei voi kirjata mihinkään yleiseen vektoriformaattiin.** PostScript, PDF, PCL ja PCL XL antavat typistyksen parametrit, ja kaikissa neljässä se on kynnystaulukko tai pistefunktio. SVG, XPS ja CGM eivät anna mitään. Lähin on JDF, joka nimeää menetelmän tyyppinä (`AM`, `FM`, `Hybrid`), mutta se on työmääräin eikä grafiikkaformaatti, ja se nimeää menetelmän työlle eikä värille. Syy ei ole tekninen: virheenhajotuksen voisi määritellä bitilleen kuten PNG:n suodattimet tai CCITT G4 on määritelty. Sitä ei vain ole tehty, koska rasterointi on RIP-valmistajien kilpailuetu ja PostScriptin halftone-malli on valoladonnan AM-rasterista vuodelta 1985.

  Siitä seuraa, että vientimuoto kantaa menetelmän vain omana merkintänään, jonka NotPurplePenin oma vienti kirjoittaa ja oma typistäjä lukee. SVG on siihen kätevin, koska XML-nimiavaruus on tehty juuri tähän; PDF vaatisi optional content groupin tai `/PieceInfo`-rakenteen.

- **Mistä tarve tulee.** Kartta tulostetaan laitteelle, joka ottaa yhden bitin syvyisen nelikanavaisen CMYK-rasterin sellaisenaan. Typistys tehdään ennen laitetta, eikä laite typistä mitään. Mittaukset tuon reitin päästä ovat toisessa projektissa (`brother-revisited`, `BSI_PROTOCOL.md` kohdat 3.3.6 ja 7.12).

- **Nykytila.** Musteella on nimi, ulkoasun CMYK-arvo sekä rasteritiheys ja -kulma silloin kun ne on määritelty (tiketti [001](001-inks.md)). Palettiväri on musteiden kooste, jonka mustekomponenteilla on muste ja kerroin 0–1. Kummallakaan ei ole typistysmenetelmää.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
