# Cafecito Dex

Panel no oficial para Windows con encuentros por zona, estimaciones de captura y avisos de Swarms y Alfas.

**Edición local para Windows** · Versión en pruebas 1.64

Extrae el ZIP una sola vez, abre PokéMMO y ejecuta **CafecitoDex.exe** desde la carpeta extraída. Pulsa **Vincular PokéMMO**. Requiere Windows 10 u 11 de 64 bits y .NET Framework 4.8. El ejecutable no tiene firma digital.

Los avisos de manadas son temporales y se muestran cuando se leen en el mapa abierto o cuando una fuente pública los reporta. No se calculan porcentajes para un Alfa identificado.

## Entrenamiento de EVs

Abre **EVs** junto a Manadas y Alfas. El panel usa la región, estación y periodo detectados en pantalla. Solo muestra hordas de cinco que dan exactamente 10 EVs de la estadística elegida. El orden inicial «% primero» prioriza la probabilidad estimada al usar Dulce Aroma; «Más EXP» ordena por experiencia estimada. Muestra las alternativas del mismo lugar, método y periodo, incluidos los encuentros que no dan el EV elegido. Si la tabla o el horario no permiten estimarlo, no muestra un porcentaje. Usa un índice de EXP aproximado según el nivel y la especie. La EXP final en combate depende también del Pokémon que recibe la experiencia y de sus bonificaciones. Los avisos de riesgo por nivel son posibilidades, no una lectura del repertorio enemigo. Funciona con las tablas incluidas; no lee memoria ni envía entradas al juego.

Se muestra una sola tarjeta por especie, con hasta cuatro Pokémon por página. Pulsa la tarjeta para consultar sus ubicaciones y los porcentajes de cada una. Captura se abre automáticamente durante el combate. Al terminar, el Dex recupera la pestaña de EVs, Manadas o Alfas y la ficha que dejaste abierta.

Español, English y Português están en Ajustes. Los sprites de rutas y EVs animan cuadros de los mods locales ya compatibles cuando están disponibles; si no, usan los iconos incluidos con un movimiento suave. No se descargan ni se incluyen mods en el ZIP.

## Fuentes y créditos

- Rendimiento de EXP/EVs y movimientos por nivel: [PokeMMO Tools — datos exportados de la Pokédex](https://github.com/PokeMMO-Tools/pokemmo-data).

- Rutas y avisos: [MMOBreeder](https://mmobreeder.com/locations) y [PikaMMO](https://pikammo.fr/Pokemmo/en/guide/alphas).
- Tasas de captura: [PokéMMO Tools / PokéMMO Hub](https://github.com/PokeMMO-Tools/pokemmo-hub/blob/main/src/data/catchRates.json).
- Iconos y nombres: [Pokémon Showdown](https://play.pokemonshowdown.com/sprites/?view=icons), [PokéAPI](https://github.com/PokeAPI/pokeapi), MMOBreeder y PokéMMO Hub. Mods locales compatibles: Pokémon Icon Expansion de DarkXCrow y Shuffle Style de NoGoodLife.
- Diseño: Cafecito Chill, inspirado en [ShakeChecker](https://github.com/ghostpixxel/ShakeChecker) de ghostpixxel.

[Privacidad](PRIVACIDAD.md) · [Licencia](LICENSE.txt)
