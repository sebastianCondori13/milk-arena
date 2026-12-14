> **Versión actual: Milk Arena.** La réplica para PC está en `Assets/MilkArena` y es la primera escena del Build. Empieza por [`Docs/MILK_ARENA.md`](Docs/MILK_ARENA.md). Lo que sigue describe la base anterior, que se conserva como referencia.

# ARENA ZERO — TrainingArena (1 jugador)

**Proyecto real de Unity 6.3 LTS (C# y URP)**. Prototipo original inspirado en la agilidad de los shooters de arena como MilkChoco. **No incluye archivos, personajes, sonidos ni mapas extraídos del juego comercial.**

## Abrir la versión actual

1. Abre este proyecto local en **Unity 6.3 LTS**.
2. Abre `Assets/Scenes/TrainingArena.unity` si no está abierta. Es la escena principal y también la primera en Build Settings.
3. Pulsa **Play ▶** y haz clic dentro de Game para capturar el mouse. `Esc` lo libera.
4. La escena Alpha original permanece en `Assets/Scenes/ARENA_ZERO_ALPHA.unity` como referencia. Su arena todavía se genera durante Play; trabaja en `TrainingArena` para editar objetos persistentes.

### Controles

| Tecla | Acción |
|---|---|
| WASD | Moverse **relativo a donde mira la cámara**, incluso en diagonal |
| Mouse | Girar cámara y personaje juntos; **derecha = derecha**, izquierda = izquierda |
| Espacio | Saltar hasta aproximadamente **2,15 unidades** de altura |
| Shift | Correr |
| Clic izquierdo (mantener) | Disparar manualmente |
| Clic derecho (mantener) | Apuntar con la cámara más cerca |
| R | Recargar el rifle |
| Q | Rodar en dirección del movimiento, con contacto dañino y enfriamiento |
| T | Alternar disparo manual y disparo cuando la mira ya está sobre el rival; **NO autoapunta** |
| V | Invertir solo el eje vertical si lo prefieres |
| H | Restar 20 puntos a tu propia vida, solo para probar la interfaz |
| P | Restablecer la vida del enemigo |
| F1 | Mostrar u ocultar instrucciones |
| Esc | Liberar cursor |

## Qué probar

- Gira el mouse a la derecha y verifica que cámara/personaje sigan esa dirección.
- Mantén A o D mientras miras al enemigo: el personaje debe desplazarse lateralmente **sin girarse hacia su movimiento**.
- Pulsa W y A al mismo tiempo para moverte diagonalmente. La cámara sigue apuntando al frente.
- Salta desde el suelo a las plataformas **de 1,05 m, 1,55 m y 1,85 m**. Deberían ser alcanzables con la trayectoria y movimiento apropiados.
- Trata de saltar los muros de **3,25 m o 3,70 m** desde el suelo: no deberías poder; sirven como cobertura.
- Dispara a la cabeza del objetivo coral (multiplicador x1.55), cuerpo (x1), piernas (x0.8).
- Vacía las 30 balas, recarga con R y elimina al objetivo. Se restaura tras unos segundos.
- Presiona Q junto a WASD para rodar; observa la animación y la esfera cian. El contacto daña al dummy una vez por rodada.

## Exportar el juego a un EXE de Windows

En Unity, **File > Build Profiles > Windows**; comprueba que `TrainingArena` esté activa como primera escena y pulsa **Build**. Exporta a una carpeta vacía. Comparte el EXE junto con la carpeta `_Data` y demás archivos generados por Unity.

Esta etapa se probó dentro del Editor local de Unity; todavía no se generó un EXE. La siguiente iteración depende de tu prueba de sensación de juego.

## Solución de problemas

- **No aparece la escena:** abre `Assets/Scenes/TrainingArena.unity` desde Project.
- **Se ve todo rosado:** abrir menú Arena Zero > Preparar proyecto para crear/asignar URP. Asegurar que Unity descargó el paquete Universal Render Pipeline.
- **Unity muestra excepción sobre Input Manager:** `Edit > Project Settings > Player > Other Settings > Active Input Handling`, seleccionar **Both** o **Input Manager (Old)** y reiniciar Unity. El proyecto lo configura a **Both**, pero Unity puede cambiarlo al actualizar.
- **No puedes girar cámara:** haz clic sobre la pestaña Game. Si mouse queda libre, haz clic dentro de Game.
- **Personaje demasiado rápido/lento:** en `Assets/Scripts/ArenaPlayer.cs` ajustar `walkSpeed`, `sprintSpeed`, `acceleration`.
- **Saltos demasiado bajos/altos:** ajusta `jumpHeight` en `ArenaPlayer.cs`. Las plataformas persistentes se editan directamente en `TrainingArena`.
- **Mouse muy lento/rápido:** `sensitivity` en `ArenaLook.cs`.
- **Unity no ofrece Build:** instala el módulo Windows Build Support en Unity Hub.

## Archivos esenciales

- `Assets/Scenes/TrainingArena.unity` — Arena principal persistente.
- `Assets/Prefabs/PlayerAvatar.prefab` — Jugador con rig, rifle y rodada.
- `Assets/Prefabs/TrainingDummy.prefab` — Blanco inmóvil con tres hitboxes.
- `Assets/Scripts/ArenaBootstrap.cs` — Conserva la escena Alpha original y sirvió para crear la nueva escena.
- `Assets/Scripts/ArenaPlayer.cs` — Movimiento, saltos, rotación relativa, esquiva, vida.
- `Assets/Scripts/ArenaLook.cs` — Cámara y mouse sin inversión horizontal.
- `Assets/Scripts/ArenaAvatarMotion.cs` — Animación, apuntado y rodada del avatar.
- `Assets/Scripts/ArenaRollVFX.cs` — Efecto cian de la habilidad.
- `Assets/Scripts/ArenaVisuals.cs` — Materiales y decoración original.
- `Assets/Scripts/ArenaGun.cs` — Disparo, daño, recarga, auto-disparo opcional.
- `Assets/Scripts/ArenaDummy.cs` y `ArenaHitbox.cs` — Objetivo, zonas de impacto y reaparición.
- `Assets/Scripts/ArenaSounds.cs` — Sonidos originales sintetizados.
- `Assets/Scripts/ArenaHUD.cs` — Salud, munición, retícula y pruebas.
- `Assets/Editor/ArenaTrainingBuilder.cs` — Herramientas de edición de la arena persistente.

## Qué todavía NO incluye

- Multijugador, salas o códigos.
- Modo completo de recoger/transportar tarritos (los tarritos actuales son decoración para la futura fase).
- Tienda, monedas, más clases ni armas.
- Ragdolls, skins definitivas ni aprobación final del tacto de juego. Las animaciones actuales son originales con rig esquelético y seguirán ajustándose con tu prueba.

### Nota de licencia

Esta es una implementación independiente con modelos, animaciones, sonidos y código propios. Toma como referencia la sensación de un shooter de arena ágil sin incluir recursos extraídos de MilkChoco.
