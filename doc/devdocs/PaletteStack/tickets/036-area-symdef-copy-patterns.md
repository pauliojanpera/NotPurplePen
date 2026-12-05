# Alueen symbolimäärittelyn kopio toiseen karttaan menettää aluekuvionsa

**Konteksti**  
`AreaSymDef.CopyToMap` kopioi alueen symbolimäärittelyn (`AreaSymDef`) toiseen karttaan, mutta kopiosta puuttuvat
aluekuviot. Metodi kopioi kunkin aluekuvion (`PatternInfo`) glyyfin kohdekartan väreihin muuttujaan
`newPatternInfo`, mutta ei lisää kuviota kopioon (`AddPattern`). Viivoitukset (`HatchInfo`) se lisää
(`AddHatching`), joten kopiosta tulee viivoitettu alue ilman kuvioita.

```csharp
foreach (PatternInfo patternInfo in patterns) {
    PatternInfo newPatternInfo = patternInfo;
    newPatternInfo.patternGlyph = patternInfo.patternGlyph.CopyToMap(map);
}
```

- **Vaikutus.** Upstreamin eikä haarukan koodi kutsu symbolimäärittelyn `CopyToMap`ia (`git grep` d48f4456:ssa ja
  `dev`issä). Saman nimiset kutsut ovat glyyfien kopioita (`Glyph.CopyToMap`) symbolimäärittelyjen omissa
  `CopyToMap`-metodeissa. Vika ei siis näy sovelluksessa nyt. Se näkyy, kun jokin ominaisuus alkaa kopioida
  symbolimäärittelyjä karttojen välillä.
- **Upstream.** Vika on upstreamissa (d48f4456), ainakin `MapModel`in uudelleenjärjestelystä 66853184 (petergolde,
  2.2.2026) lähtien, jossa `SymDef.cs` sai nykyisen paikkansa.
- **Muut kopiot.** Yhdistelmien kopiot (`LineComboSymDef.CopyToMap` ja `AreaComboSymDef.CopyToMap`) heittävät
  `NotImplementedException`in, ja `HoleSymDef.CopyToMap` palauttaa saman olion. Ne eivät ole tämän tiketin vika, mutta
  korjaaja tietää ne.

Vika löytyi tiketin [035](035-vector-file-structure.md) työssä. Sen kirjoittaja ja testien lukija eivät käytä
`CopyToMap`ia.

**Toistamisohjeet**  
1. Tee kartta, jossa on palettiväri ja alueen symbolimäärittely, jolla on yksi viivoitus ja yksi aluekuvio.
2. Lisää toiseen karttaan sama palettiväri (sama OCAD-tunnus, nimi ja väriarvo, `Map.SymColorFromSymColor`).
3. Kopioi symbolimäärittely toiseen karttaan: `area.CopyToMap(target)`.
4. Laske kopion viivoitukset (`GetHatchings`) ja aluekuviot (`GetPatterns`).

**Odotettu vs. Todellinen käytös**  
`odotettu:` kopiolla on yksi viivoitus ja yksi aluekuvio, jonka glyyfi on kohdekartan väreissä.  
`todellinen:` kopiolla on yksi viivoitus eikä yhtään aluekuviota. Tämä on tarkistettu paikallisella testillä 5.12.

**Versio / commit / järjestelmätiedot**  
`Purple Pen upstream d48f4456 / base, basewithfixes, dev / kaikki alustat`

(_valinnainen_) **Ehdotettu korjaus / hypoteesi**  
Silmukka lisää kopioidun kuvion kopioon (`newSymDef.AddPattern(newPatternInfo)`). `Test_MapModel`in testi kopioi
alueen symbolimäärittelyn, jolla on viivoitus ja aluekuvio, ja tarkistaa kopion viivoitukset, aluekuviot ja kuvion
glyyfin värit kohdekartassa. Ilman korjausta testi epäonnistuu. Korjaus on upstreamin vika, joten haara on
`fix/area-symdef-copy-patterns`, ja se juurtuu siihen, missä `base` kohtaa upstreamin (`git merge-base origin/base
upstream/master`). Se ei muuta piirtoa eikä yhtään baselinea, koska metodia ei kutsuta.

**Tila.** @Pauli pyysi tiketin 5.12.: "korjataan joskus jos kiinnostaa". Ei haaraa, ei toteutettu.

(_valinnainen_) **Erotetut alatehtävät**  
<!-- Tästä tiketistä erotetut korjaukset ja ominaisuudet: tiketti, haara ja se, onko haara yhdistetty tämän tiketin haaraan -->
