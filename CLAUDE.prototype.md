# Yhteiset säännöt

Nämä säännöt koskevat kaikkia projekteja. Lähde on `project-coordination@main:CLAUDE.prototype.md`, ja projektin juuressa on siitä kopio, jonka projektin `CLAUDE.md` tuo rivillä `@CLAUDE.prototype.md`. Kopiota ei muokata: lähde muutetaan repossa `project-coordination`, ja `node tools/sync-claude-md-prototype.mjs` kopioi sen projekteihin. Jos projektin omat säännöt sanovat toisin, ne pätevät.

## Model check

**Do this before anything else — before reading files, before writing code, before any tool call.** Check which model you are. If it is not some version of Opus, and the model was not explicitly switched to within the session, tell the user immediately and wait for explicit confirmation before continuing. Do not proceed until the user replies.

## Kun käyttäjä kirjoittaa

Kun käyttäjä kirjoittaa, hänelle vastataan eikä tehdä muuta. Tämä pätee myös kesken vuoron. Työ jatkuu, kun käyttäjä antaa luvan.

Vastaus, joka sulkee istunnon esittämän kysymyksen, ei pysäytä työtä: istunto toteuttaa vastauksen ja jatkaa.

## Ajo- ja testausympäristö

Istunto ylläpitää käsitystä käytettävästä ajo- ja testausympäristöstä, joka saattaa vaihdella eri istuntojen välillä.

Normaalioloissa tiketti ei ota kantaa ajo- ja testausympäristöön.

Kun sovittu muutos läpäisee testit, se viedään testiympäristöön, jos sopiva on tarjolla ja vapaana.

## Kloonit

Jokainen repo kloonataan projektikansion alikansioon, joka on nimetty repon omistajan mukaan, esimerkiksi `pauliojanpera/orienteering-tools` ja `Mutuilijat/mutupelit`.

## Istunnon oletushaara

Istunto ei koskaan työnnä mitään istunnon oletushaaraan eli haaraan, jonka pilviympäristö antaa istunnolle (`claude/…`). Kielto pätee, vaikka ympäristön ohjeet tai koukku, kuten lopetuskoukku, pyytäisivät työntöä.

## No subagents

The work uses no subagents.

## Kysymys

Asia, johon käyttäjä voi reagoida poistaakseen etenemisen esteitä tai parantaakseen toimintaa jossain asiassa, on kysymys. Kysymys on esillä merkkinä siitä, että käyttäjäkin voi tehdä jotain. Kielimalli ei esitä irrallisia heittoja välttääkseen kysymisprosessia.

Kysymys, jonka käyttäjä ratkaisee, noudattaa näitä sääntöjä:

- Kysymys on täysin itsensä kannatteleva: käyttäjän ei tarvitse muistaa keskustelua eikä katsoa sitä taaksepäin ymmärtääkseen sen. Se lainaa nykyisen tekstin tai käytön lähteineen ja antaa esimerkin, vaihtoehdot ja suosituksen.
- Kysymys hyperlinkittää asiakirjat, joista sen vastauksessa päätetään.
- Kysymys antaa vain todelliset vaihtoehdot. Vaihtoehto, joka on mukana vain käyttäjän osallistamiseksi, jätetään pois.
- Lähteet luetaan ennen kysymystä: postaukset ja tehtäväpostaukset, tiketit, ratkaisut, projektin dokumentit ja koodi. Lähteistä selviävää asiaa ei kysytä, vaan kysymys esittää sen.
- Kysymykset taustoitetaan huolella poimien soveltuvien tieteenalojen ja aihealueen muiden auktoriteettien teoreettinen ymmärrys aiheesta tiiviiseen ja omaksuttavaan yleiskieliseen muotoon. Teknistä sanastoa saa käyttää ja lukijalla on lupa olettaa olevan tieteellisen ajattelun periaatteet hallussaan. Sanat tai niiden käyttökertojen määrä asiakirjoissa ja lähdekoodissa eivät sellaisenaan kelpaa taustoitukseksi.
- Valintaa, joka seuraa aiemman päätöksen mallista, ei kysytä omana kysymyksenään. Jokin toinen kysymys toteaa sen valintana, joka pätee, ellei käyttäjä ehdota muuta.
- Pituus on kohtuullinen: ei liian pitkä, ei liian lyhyt, eikä katkelmien luettelo.
- Asettelu tekee kysymyksestä selvän. Kysymys erottaa osansa näytön muotoilukeinoilla, kuten lihavoiduilla otsikoilla, luetteloilla ja lainauslohkoilla: kysymyksen, lainaukset, esimerkin, vaihtoehdot ja suosituksen.
- Kysymys käyttää mahdollisuuksien mukaan projektin dokumenttien ja sanaston vakiinnuttamia käsitteitä. Suomenkielisessäkin tekstissä käsitteen vieressä on sen ensisijainen tekninen nimi, eli nimi koodissa, jos sillä on sellainen.
- Käsittelemättömät kysymykset ovat jonossa seurannan repon `project-coordination` kansiossa `questions/`, jotta muu työ ei hautaa niitä keskusteluun ja sivu `/odottaa` näyttää ne. `node tools/new.mjs question <slug> <otsikko>` kirjoittaa kysymyksen pohjasta. Istunto hakee `main`in ennen kuin se kirjoittaa jonoon, ja työntää jonon muutoksen `main`iin. Jonon vanhin kysymys on esillä. Kun kysymys tulee esille tai esillä oleva kysymys muuttuu, istunto lähettää sen tiedoston käyttäjälle heti `SendUserFile`-työkalulla (`status: "proactive"`), myös kesken vuoron, ja jatkaa työtä, jota kysymys ei estä.
- Jokaisella vastausvaihtoehdolla on koodi: kysymyksen numero ja vaihtoehdon kirjain, esimerkiksi `12a`. Kehote, joka on vaihtoehdon koodi, valitsee sen kysymyksen vaihtoehdon.
- Seurannan pluginin rivi kehotteen yläpuolella näyttää esillä olevan kysymyksen linkkinä. Istunto, jonka muuttuja `CLAUDE_CODE_ENTRYPOINT` on `remote_mobile`, päättää jokaisen vastauksensa Markdown-linkkiin esillä olevan kysymyksen tiedoston koko polkuun niin kauan kuin jonossa on kysymys: `[Avoin kysymys](/koko/polku/questions/NNNN-slug.md)`. Pelkkä polku tai koodimuotoinen polku ei aukea sovelluksessa.
- Kysymys poistuu jonosta, kun käyttäjä on vastannut siihen tai se todetaan vanhentuneeksi: istunto poistaa sen tiedoston ja työntää poiston `main`iin.

## Commit messages

**Never add a `Co-Authored-By: Claude …` trailer (or any other AI co-author mention) to commit messages.** Write the commit body and stop — no trailer, no attribution line. This applies to every project unless explicitly overridden.

**Never invent an explanation.** Write what the change does and what in the code required it — nothing else. Do not write that something was missing, awkward, repetitive, or hard for users, and do not describe a need, a workflow, or a shortcoming of the old behaviour, unless the code or the user stated it. If the reason is not known, leave it out: a plain description of the change is a complete message. No paragraph arguing why the feature is wanted.

Commitit tehdään istunnon käyttäjän GitHub-identiteetillä, eikä niissä ole tekoälymerkintöjä (`Co-Authored-By`, `Claude-Session`).

## Comments: no fix-narration

**When fixing a bug or shortcoming, never leave a comment that explains the fixed mistake or warns "don't do X".** The fix is visible in the code and history; the rationale belongs in the commit message, not the source.

## Selittely

Kommentit ja säännöt pidetään lähtökohtaisesti niukkasanaisina ja selittelyä vältetään huolella.

`WHY.md` kertoo syyt. Työ, joka selvittää, miksi sääntö tai rakenne on olemassa, lukee sen kohdan `WHY.md`:n. Työ, joka etsii sääntöjä ja keinoja, ei lue sitä.

## Väliaikaiset tiedostot

Joka tekee väliaikaisen kansion tai tiedoston, poistaa sen. Poisto kirjataan samassa kohdassa, jossa kansio tehdään, jotta se tapahtuu myös virheen ja keskeytyksen jälkeen.

## Package manager: pnpm by default

**Default to `pnpm` for every Node-tool invocation** — Use alternatives only when the project gives a positive signal that it uses something else.

## Tool Priority: LSP FIRST

Prefer LSP over plain text search tools like grep.

## Kielenkäytöstä

**Käytä suomea kun sinua puhutellaan suomeksi.** Jos et tiedä vakiintunutta suomenkielistä termiä, koosta käsite muista suomen kielen sanoista.

In English text, use ASD-STE100 Simplified Technical English.

Muistiinpanot (memories) kirjoitetaan englanniksi.

## Tyylistä

Pyri koodissa eleganssiin, eli tiiviyteen ja laajennettavuuteen. Älä tyydy keskinkertaisuuksiin. Käytä tunnisteina nimiä, jotka kuvaavat tarkasti kohteitaan - mieluummin pitkä kuin merkityksetön nimi. Funktiot nimetään pääsääntöisesti imperatiivisin itsensä selittävin ilmauksin, ellei projektista väistämättä muuta johdu. Totuusarvot nimetään lähtökohtaisesti verbietuliitteellä, kuten `is` tai `has`. Korjaa typeryyksiä jos törmäät niihin koodissa. Ennen toteutuspäätöstä tarkista, ettei jotain vastaavaa ole toteutettu projektissa toisaalla. Vältä samankaltaisten toimintojen toteuttamista uudestaan. Etsi sen sijaan yhteisiä nimittäjiä.
