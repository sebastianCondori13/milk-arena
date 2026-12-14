# Milk Arena: versión de PC

Réplica para PC de MilkChoco, hecha para jugar entre amigos. Tiene dos mapas con su modo (Granja: captura la leche; Bosque nocturno: escolta de caracoles), tres héroes, dos armas principales y multijugador por código.



Todo el arte es propio: se modeló y se pintó midiendo tus videos. No se extrajo ningún archivo del juego original.

## Cómo jugar

- **Sin Unity:** ejecuta `Builds/MilkArena/MilkArena.exe`. Para compartirlo, comprime y envía toda la carpeta `Builds/MilkArena`.
- **En Unity:** abre `Assets/MilkArena/Scenes/MilkArena_Main.unity` y pulsa Play. Los mapas son escenas aparte que el juego carga solo.

Al abrir aparece el menú. A la izquierda se entra a una partida; a la derecha eliges **héroe**, **arma principal** y el **mapa** de la partida que tú crees (el fondo del menú cambia al mapa elegido). Quien se une juega en el mapa de quien creó la partida.

| Botón | Para qué sirve |
|---|---|
| Crear partida con código | Te da un código para pasárselo a tu amigo y lo deja copiado. Funciona por internet sin abrir puertos. |
| Unirse | Escribes el código de tu amigo y entras. |
| Practicar solo | Tú contra un muñeco en el mapa elegido, sin internet. |
| Crear por IP / Unirse por IP | Para red local o VPN. No necesita cuenta. |

### Jugar con amigos por código

El proyecto ya está vinculado a Unity Cloud como "Milk Arena", así que no hay nada más que configurar.

1. Envía `Builds/MilkArena.zip` a tu amigo. Si generas un `.exe` nuevo, primero vuelve a comprimir la carpeta `Builds/MilkArena`.
2. Tu amigo lo descomprime y abre `MilkArena.exe`. No necesita Unity ni cuenta. Si Windows avisa que protegió la PC: **Más información > Ejecutar de todas formas**.
3. Tú pulsas **Crear partida con código**. El código queda copiado y se ve arriba a la izquierda y en la pausa.
4. Tu amigo lo escribe o lo pega en el menú y pulsa **Unirse**.

Todos deben tener la misma versión del juego. Quien crea la partida hace de servidor: si sale, la partida termina para todos.

Según Unity, Relay es gratis hasta un promedio de 50 usuarios simultáneos al mes; la cuota de datos conviene revisarla en su página de precios.

## Salas públicas (desde la versión 1.3)

En el menú, **Crear sala** con el botón en **Pública** hace que tu sala salga en la lista **Salas públicas** de todos los que tengan la misma versión; entran con **Entrar**, sin código. En **Privada** solo se entra con el código, como antes.

## Controles

| Tecla | Acción |
|---|---|
| WASD | Moverse |
| Mouse | Apuntar |
| Clic izquierdo | Disparar |
| T | Activar o apagar el disparo automático |
| Clic derecho | Acercar la mira |
| Espacio | Saltar |
| R | Recargar |
| 1, 2 o rueda | Cambiar entre el arma principal y el revólver |
| Q (o E) | Habilidad del héroe (rodando, WASD dirige la bola) |
| G | Granada |
| + / − | Sensibilidad |
| H | Mostrar u ocultar controles |
| F11 | Pantalla completa o ventana |
| Esc | Pausa, ajustes y código de la partida |

Solo para quien creó la partida: **F1** hace que los muñecos se muevan, **F2** que disparen y **F3** agrega dos rivales.

## Héroes

Cada héroe tiene **una sola habilidad**, en la tecla Q. Al morir aparece abajo una barra para cambiar de héroe y de arma; el cambio vale al reaparecer.

| Héroe | Habilidad | Espera | Vida |
|---|---|---|---|
| Assault | **Rodar**: se hace bola cian, va rápido, casi no recibe daño y lastima 60 al chocar | 9 s | 260 |
| Medic | **Curar**: la mira se pone azul; el primer aliado o tu caracol que toque recibe 90 de vida, a cualquier distancia, y tú 30. Si apuntas al **cuerpo** de un aliado caído, lo revive con 90 | 8 s | 260 |
| Launcher | **Mortero**: mantén Q para ver la diana en el piso y suelta para disparar | 11 s | 263 |

## Armas

Los números son los de la tienda del juego original. Los metros de la mira también son los del original: 1 metro suyo = 1.5 m de este juego (`MilkTuning.WorldScale`). Los metros se ponen rojos donde el daño empieza a bajar.

| Arma | Tipo | Cómo es |
|---|---|---|
| AT-43 | Automática pesada | 40 de daño (140% a la cabeza), 10.81 disparos/s, 30 balas; daño completo hasta 8.7 m y baja hasta 27.6 m |
| SB-18 | Escopeta | 30 x 4 perdigones, 0.87 disparos/s, 9 cartuchos, 0.59 s por cartucho; daño completo hasta 0.8 m y baja hasta 7.7 m |
| Revólver | Pistola (segunda arma) | 45 de daño (63 a la cabeza), 6 balas; es la única que puedes usar mientras llevas la lechera |

## Cuerpos

Al morir tu cuerpo queda acostado en el piso con tu nombre y una barra. Tus aliados ven un fantasmita con cruz y el médico te puede revivir apuntándote. Los rivales ven una diana: si le disparan (120 de daño) lo rompen y ya no te pueden revivir. Si caes al vacío no queda cuerpo.

## Modo Escolta (Bosque nocturno)

- Es de noche: el lado **Milk** es de nieve y el lado **Choco** de tierra, separados por setos con huecos.
- Cada minuto sale un **caracol** de cada equipo (5 en total). Camina por su lado hasta su casa, una botella de leche en el otro extremo.
- Dañar el caracol rival da puntos: hasta **25 por caracol** si lo matas. Gana el primero en llegar a **100**, o quien tenga más al acabar los 6 minutos.
- Si pasan dos cosas a la vez (por ejemplo, llegan los dos caracoles) salen los dos avisos, uno debajo del otro.
- Protege el tuyo: el Medic lo puede curar. Si llega a su casa, el rival ya no saca más puntos de él.

## Modo Captura la leche (Granja)

- Hay dos equipos, Milk (isla crema) y Choco (isla chocolate). Caben hasta 10 jugadores y el juego equilibra los equipos solo.
- Cada equipo tiene **4 lecheras en fila** al fondo de la base **rival**. Pasa sobre una de tu color para recogerla. La que entregas ya no vuelve.
- Mientras la llevas solo puedes usar el revólver.
- Llévala a tu frasco de vidrio para entregarla. Gana el primer equipo que llene 4 veces, o quien vaya ganando cuando se acaben los 6 minutos.
- Si te matan mientras la llevas, la lechera vuelve a su sitio (así lo describe la wiki del juego).
- Hay 4 plataformas: las dos bases, la de arriba (techo) y la de abajo, entre las bases. La placa de cada base te lanza arriba; las 4 placas de las esquinas de abajo te suben a las bases.
- Si caes de la isla, mueres y reapareces en tu base.

## Los mapas y los gráficos

- **Granja:** bases flotantes crema y chocolate de 50 x 40 m, plataforma de arriba con la pared de botellas de vidrio colgando y plataforma de abajo 4.5 m más baja.
- **Bosque nocturno (92 x 64 m):** nieve, tierra, setos en columnas con un árbol grande en cada orilla, caminos en zigzag, casas-botella para los caracoles y una luna grande. No tiene paredes en el borde: una protección invisible y, afuera, pinos y piedras.
- **Medidas del original:** se sacaron de sus fotos usando al personaje como regla. Las cajas largas miden más que el personaje (cubren de verdad) y los setos bajos se suben de un salto.
- **Objetos angulares:** vacas de bloques en damero, árboles prisma, lecheras y frascos octagonales. No hay cápsulas ni formas redondeadas.
- **El fondo es una imagen:** paisaje, pinos, montañas, nubes, estrellas y luna se renderizan una vez en Blender como panorámica de 360 grados. Por eso no gasta rendimiento.
- **Luz horneada, más nítida:** cada mapa tiene su propia luz calculada con más resolución, más muestras y limpieza de ruido, sin compresión. Es lo que da el aspecto liso y limpio del original.
- **Sin dientes de sierra:** el juego abre a la resolución real de tu pantalla, con suavizado de bordes e íconos con mipmaps.
- **Paredes:** ya no se vuelven transparentes al acercarte. Solo se aclara lo que queda entre la cámara y tu personaje, como en el video.

## Cómo funciona la red

- Usa **Netcode for GameObjects** y **Unity Relay**. Quien crea la partida hace de servidor desde su propio `.exe`.
- Cada jugador mueve su personaje en su PC y los demás lo ven interpolado.
- Quien dispara detecta el impacto en su PC y se lo avisa al host. Se siente inmediato, pero confía en los jugadores: está bien entre amigos, no para un juego público.

## Cómo ajustar cosas

| Quiero cambiar | Dónde |
|---|---|
| Velocidad, salto, daño, cadencia, retroceso, cámara | `Assets/MilkArena/Resources/MilkTuning.asset` |
| Héroes, armas, vida del caracol, puntos de la escolta | `Assets/MilkArena/Resources/MilkTuning.asset` |
| Reglas de la partida | `Assets/MilkArena/Scripts/Net/MilkMatch.cs`, `MilkCan.cs` y `MilkSnail.cs` |
| Mapas | `BuildMap()` (granja) y `BuildEscortMap()` (bosque) en `Assets/MilkArena/Editor/MilkBuilder.cs` |
| Lista de mapas, héroes y armas | `Assets/MilkArena/Scripts/Core/MilkCatalog.cs` |
| Colores de cada equipo | `MilkColors` y `ChocoColors` en `MilkBuilder.cs` |
| Modelos 3D | `Tools/blender/build_models.py` |
| Fondos | `Tools/blender/build_backdrop.py` (granja) y `build_backdrop_night.py` (bosque) |
| Animaciones | `Assets/MilkArena/Scripts/Player/ChibiRig.cs` |
| HUD | `Assets/MilkArena/Scripts/UI/MilkHud.cs` |

**Importante:** el menú **Milk Arena > Reconstruir todo** vuelve a crear las escenas, los prefabs y la luz horneada de cada mapa (tarda varios minutos). Si editaste el mapa a mano dentro de Unity, esos cambios se pierden. Los valores de `MilkTuning.asset` no se tocan.

Para regenerar el arte 3D, con Blender 4.0:

```bash
"C:/Program Files/Blender Foundation/Blender 4.0/blender.exe" --background --factory-startup --python Tools/blender/build_models.py -- "RUTA_DEL_PROYECTO"
```

```bash
"C:/Program Files/Blender Foundation/Blender 4.0/blender.exe" --background --factory-startup --python Tools/blender/build_backdrop.py -- "RUTA_DEL_PROYECTO" 6144
```

```bash
"C:/Program Files/Blender Foundation/Blender 4.0/blender.exe" --background --factory-startup --python Tools/blender/build_backdrop_night.py -- "RUTA_DEL_PROYECTO" 6144
```

## Herramientas usadas (todas gratuitas)

- **Unity 6.3 con URP**, Netcode for GameObjects y Multiplayer Services.
- **Blender 4.0** por script para modelos, íconos y el fondo panorámico.
- **Fuente Lilita One** (licencia libre OFL).
- **FFmpeg** para analizar los videos cuadro a cuadro.
