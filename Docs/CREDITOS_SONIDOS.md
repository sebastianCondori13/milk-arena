# Créditos de sonidos

Todos los sonidos del juego son de licencia **CC0** (dominio público): se pueden usar gratis, sin pagar y sin dar crédito. Aun así los anotamos aquí.

| Fuente | Licencia | Qué se usó |
|---|---|---|
| [The Free Firearm Sound Library](https://opengameart.org/content/the-free-firearm-sound-library) (Ben Jaszczak, Brian Nelson, Kevin Heras y Matthew Nanney) | CC0 | Disparos de AK-47 (rifle), Benelli Nova (escopeta) y Smith & Wesson 642 (revólver) |
| [Kenney Impact Sounds](https://kenney.nl/assets/impact-sounds) | CC0 | Pasos (concreto y nieve), aterrizaje, golpes, metal de recarga y corredera, casquillos |
| [Kenney Interface Sounds](https://kenney.nl/assets/interface-sounds) | CC0 | Clic sin balas, cambio de arma, dings de cabeza y de baja, burbuja, recoger lechera, rodada, granada |
| [Kenney Sci-fi Sounds](https://kenney.nl/assets/sci-fi-sounds) | CC0 | Explosiones, mortero, salpicadura de leche |
| [Kenney Digital Audio](https://kenney.nl/assets/digital-audio) | CC0 | Salto, placa de salto, entrega, curación |

## Cómo se arman

`Tools/audio/build_sfx.py` toma las fuentes de `Tools/audio/fuentes/` y deja WAV mono de 48 kHz en `Assets/MilkArena/Resources/Sfx/`, con nombre `<Id>_<n>.wav`:
- Disparos: mezcla la toma cercana con un poco del eco de la toma a media distancia, con compresión suave.
- Lo demás: recorta el silencio y normaliza el volumen.

El juego (`Fx/Sfx.cs`) carga esa carpeta al arrancar y, si un Id tiene varias, toca una al azar. Lo que no tenga grabación se sintetiza como antes.

Para regenerar (FFmpeg instalado, Python con numpy):

```
python Tools/audio/build_sfx.py <carpeta con los zip de Kenney descomprimidos> "Tools/audio/fuentes/armas_free_firearm_library" Assets/MilkArena/Resources/Sfx
```
