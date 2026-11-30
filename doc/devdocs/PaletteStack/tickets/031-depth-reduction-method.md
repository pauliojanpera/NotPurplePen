# Värisyvyyden typistysmenetelmä musteelle tai palettivärille

**Kuvaus**

Kartan vienti yhden bitin syvyiseksi CMYK-rasteriksi typistää jokaisen musteen peiton yhteen bittiin pikseliä kohden. `Map` saa tiedon siitä, millä menetelmällä typistys tehdään, ja menetelmä voi olla muukin kuin kynnysmenetelmä. **Luonnos: avoin on, kuuluuko menetelmä musteelle vai palettivärille.**

**Hyväksymiskriteerit**

<!-- Luonnoksen kriteerit ovat alustavia. Ne saavat lopullisen muotonsa vasta, kun Lisätietojen avoin kysymys on ratkaistu. -->

- [] Typistysmenetelmä on oma entiteettinsä, jolla on nimi ja menetelmän omat parametrit. Kynnysmenetelmän parametri on kynnystaulukko tai sen taajuus ja kulma; virheenhajotuksen parametreja ovat kerroinmatriisi, skannausjärjestys ja reunakäsittely.
- [] Menetelmä on valinnainen. Kun sitä ei ole määritelty, vienti käyttää oletusmenetelmäänsä, ja nykyinen piirto ei muutu.
- [] Menetelmä säilyy tuonnin ja viennin kierroksessa niissä muodoissa, jotka osaavat kantaa sen.
- [] Kaksi palettiväriä, joilla on sama ulkoasun CMYK-arvo, voivat typistyä eri menetelmillä.
- [] Testit kattavat tapauksen, jossa kaksi palettiväriä käyttää samaa mustetta eri menetelmillä ja niiden peitot ovat päällekkäin.

**Lisätiedot**

- **Luonnos.** Tätä ei toteuteta. @Pauli hyväksyy sen ensin tiketiksi, joka ei ole enää luonnos, ja vasta sitten se toteutetaan (@Pauli, 21.11. ja 23.11.). Luonnos ei aseta vaatimuksia muulle työlle.

- **Avoin kysymys: muste vai palettiväri.** Molemmille on peruste, ja ne johtavat eri rakenteeseen.

  - **Muste.** Typistys tapahtuu fyysisesti musteen tasolla: yksi bitti musteelle pikseliä kohden. Muste kantaa jo saman lajin tietoa, nimittäin rasteritiheyden ja -kulman silloin kun ne on määritelty (tiketti [001](001-inks.md)). Menetelmä sopisi niiden viereen, ja silloin jokainen muste typistyy yhdellä tavalla koko kartassa eikä ristiriitaa synny.
  - **Palettiväri.** Menetelmän valinta seuraa sisältöä: pohjapinta ja hiusviiva kaipaavat eri menetelmää, vaikka molemmat tulostuisivat samalla musteella. Palettivärillä menetelmä olisi siellä, missä sisältö on. Tämä on myös se tarve, josta tiketti syntyi.

  Rakenteellinen este palettivärin puolella: vaihe 2 koostaa palettierottelut (`Map.PaletteSeparations`) palettijärjestyksessä peittävyydellä ja sekoitustilalla, ja sen tulos on jatkuvasävyinen. Jos menetelmä on palettivärillä, se on tiedettävä **ennen** koostamista tai koostetun pinnan on kannettava se pikselikohtaisesti. Kun kaksi palettiväriä, joilla on eri menetelmä, osuvat samaan pikseliin saman musteen kautta, jokin sääntö ratkaisee kumpi voittaa. Sellaista sääntöä ei ole.

  Kolmas mahdollisuus: muste kantaa oletusmenetelmän ja palettiväri saa ohittaa sen. Ristiriita päällekkäisissä peitoissa jää silloinkin ratkaistavaksi.

- **Typistys ei ole koostamista.** Vaihe 2 tuottaa jatkuvasävyisen tuloksen, ja typistys on sen jälkeen. Tämä tiketti ei muuta vaiheita 1 ja 2 eikä piirtoa.

- **Menetelmää ei voi kirjata mihinkään yleiseen vektoriformaattiin.** PostScript, PDF, PCL ja PCL XL antavat typistyksen parametrit, ja kaikissa neljässä se on kynnystaulukko tai pistefunktio. SVG, XPS ja CGM eivät anna mitään. Lähin on JDF, joka nimeää menetelmän tyyppinä (`AM`, `FM`, `Hybrid`), mutta se on työmääräin eikä grafiikkaformaatti, ja se nimeää menetelmän työlle eikä värille. Syy ei ole tekninen: virheenhajotuksen voisi määritellä bitilleen kuten PNG:n suodattimet tai CCITT G4 on määritelty. Sitä ei vain ole tehty, koska rasterointi on RIP-valmistajien kilpailuetu ja PostScriptin halftone-malli on valoladonnan AM-rasterista vuodelta 1985.

  Siitä seuraa, että vientimuoto kantaa menetelmän vain omana merkintänään, jonka NotPurplePenin oma vienti kirjoittaa ja oma typistäjä lukee. SVG on siihen kätevin, koska XML-nimiavaruus on tehty juuri tähän; PDF vaatisi optional content groupin tai `/PieceInfo`-rakenteen.

- **Mistä tarve tulee.** Kartta tulostetaan laitteelle, joka ottaa yhden bitin syvyisen nelikanavaisen CMYK-rasterin sellaisenaan. Typistys tehdään ennen laitetta, eikä laite typistä mitään. Mittaukset tuon reitin päästä ovat toisessa projektissa (`brother-revisited`, `BSI_PROTOCOL.md` kohdat 3.3.6 ja 7.12).

- **Nykytila.** Musteella on nimi, ulkoasun CMYK-arvo sekä rasteritiheys ja -kulma silloin kun ne on määritelty (tiketti [001](001-inks.md)). Palettiväri on musteiden kooste, jonka mustekomponenteilla on muste ja kerroin 0–1. Kummallakaan ei ole typistysmenetelmää.

**Erotetut alatehtävät**

<!-- Ei vielä. -->
