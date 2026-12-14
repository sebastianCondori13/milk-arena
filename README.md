# Milk Arena

Shooter multijugador en tercera persona hecho en **Unity 6 (URP)**: ositos de **Leche** contra ositos de **Chocolate** en las islas flotantes de Lactalia.

## Descargar y jugar (sin Unity)

1. Ve a **[Releases](../../releases/latest)** y descarga `MilkArena.zip`.
2. Descomprímelo y abre `MilkArena.exe`. Si Windows muestra "Windows protegió su PC": **Más información → Ejecutar de todas formas**.
3. En el menú puedes **Practicar solo** contra bots, **Crear sala** (te da un código para tus amigos) o **Unirte** con un código o desde la lista de salas públicas.

Todos los jugadores deben tener la misma versión. La red funciona por internet (Unity Relay), sin abrir puertos.

## Qué tiene

- **12 héroes** (Asalto, Médico, Artillero, Sombra, Escudo, Bombardero, Explorador, Aire, Invisible, Acero, Voltio y Trampa), cada uno con su casco y un poder propio en la Q.
- **15 armas**: rifles, subfusiles, escopetas, francotiradores, ametralladora, pistolas y cuchara de combate, cada una con su propia mira.
- **Mapas**: Granja, Bosque (escolta), Lechería y Base Lunar.
- **Modos**: captura de la lechera, escolta de caracoles y todos contra todos, con salas públicas o por código.
- **Historia narrada** ("La guerra de Lactalia", 14 viñetas con voz).
- Cuentas, tienda, ropa y cosméticos, logros, podio de resultados y bots para practicar.

## Controles

| Tecla | Acción |
|---|---|
| WASD | Moverse |
| Mouse / clic izquierdo | Apuntar / disparar |
| Clic derecho | Mira |
| Espacio | Saltar |
| R | Recargar |
| 1, 2 o rueda | Cambiar de arma |
| Q | Poder del héroe |
| G | Granada |
| T | Disparo automático |
| Esc | Pausa y ajustes |
| F11 | Pantalla completa |

## Abrir el proyecto en Unity

1. Instala **Unity 6000.3.26f1** (Unity 6.3 LTS) desde Unity Hub.
2. Clona el repositorio y ábrelo desde Unity Hub (la primera importación tarda unos minutos).
3. Abre `Assets/MilkArena/Scenes/MilkArena_Main.unity` y pulsa **Play**.

## Estructura

| Carpeta | Contenido |
|---|---|
| `Assets/MilkArena/Scripts` | Código del juego: jugador, armas, poderes, red (Netcode for GameObjects + Relay), HUD y menús |
| `Assets/MilkArena/Editor` | Herramientas que arman prefabs, ositos, cascos y mapas |
| `Assets/MilkArena/Art`, `Resources` | Modelos, texturas, sonidos, música y voces |
| `Assets/MilkArena/Scenes` | Menú principal y un mapa por escena |
| `Docs` | Diseño del juego, guion de la historia y créditos de sonido |

## Créditos

Modelos 3D generados con Hyper3D Rodin y ajustados en Blender; voces y efectos con ElevenLabs (ver `Docs/CREDITOS_SONIDOS.md`). Todo el arte, personajes y mapas son propios.
