# SVG:n unionimuodon loppuosa: vertailu Chromiumissa ja asetuksen käännökset
**Kuvaus**
Tämä tiketti tekee sen, mikä tiketistä [032](032-svg-union-form.md) jäi tekemättä, kun sen haara yhdistettiin deviin
tiketin [033](033-union-duration.md) kanssa (4.12.): unionimuodon SVG:n vertailun Chromiumissa ja unionimuodon asetuksen
käännökset.

**Hyväksymiskriteerit**

- [] Kuvat: unionimuodon SVG tarkistetaan Chromiumissa Skian koodauksen vaiheen 2 piirtoa vastaan kuten tiketissä 030
  (tiketin 032 kriteeri "Kuvat"). Ero perusmuotoon kirjataan: reunapikseleissä, joissa yhden symbolin osat kohtaavat,
  unionimuoto antaa unionin peiton.
- [] Käännökset: unionimuodon asetuksen teksti (`CreateSvgCourses_checkBoxUnionForm_Text`, "Write the union form for
  transparency flattening") on samoissa 27 käännöstiedostossa kuin tiketin 030 asetuksen teksti
  (`CreateSvgCourses_checkBoxDrawAreaPatternsAsSeparateShapes_Text`), käännöstyön termein
  (`../../Translations/Terms.md`). Tämä on tiketin 032 kriteerin "Toimitettava sovellus" loppuosa: @Pauli kokeili
  viennin trial-paketista 4.0.438.220.
- [] Tiketti 032: sen kriteerit "Kuvat" ja "Toimitettava sovellus" merkitään, kun tämä tiketti on tehty.
- [] Ajot: täysi ajo (`wip/linux/<nimi>`, `--base dev`) ja SVG-silmukka menevät läpi.

**Lisätiedot**

- **Hyväksyntä.** @Pauli 4.12.: "Kirjoita tiketti ja ota se työn alle. Kyllä se on aika selvää, mitä siitä puuttuu. Se
  mitä 032:sta jäi tekemättä."

- **Lähtökohta:** tiketin 032 kohta "Yhdistetty deviin" (4.12.).

- **Haara:** `feature/svg-union-form-finish`, joka juurtuu `dev`iin (e92943d7), kuten palettipinotyön haarat (päätös
  "The palette-stack branch is closed", 4.12.).

**Erotetut alatehtävät**

<!-- Ei vielä. -->
