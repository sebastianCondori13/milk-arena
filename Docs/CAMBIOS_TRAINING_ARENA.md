# TrainingArena — iteración visual y de sensación de juego

> Registro histórico de la iteración anterior. La versión actual está descrita en `CAMBIOS_REPLICA_GAMEPLAY.md`.

## Dirección visual

- La misma arena ahora marca un lado de leche y otro de cacao con suelo, muros y una ruta central persistentes. Se redujo la luz blanquecina y se ajustaron ambiente y contraste para distinguir mejor las coberturas.
- Nimbo y Coralín usan una silueta original pequeña, redondeada y expresiva. Comparten proporciones; Nimbo tiene cuerpo marfil y casco de combate azul, Coralín cuerpo cacao y casco rojo. Sus mallas conservan rig skinned de 12 huesos y animaciones originales.
- El HUD identifica leche/cacao y muestra la disponibilidad de la habilidad Q. Los impactos sobre el jugador producen salpicaduras de leche en las esquinas inferiores.

## Jugabilidad y respuesta

- Se conservan el movimiento, salto, disparos, daño por zonas, recarga, vida, obstáculos y dummy. El dummy sigue fijo, con respiración y reacción visual al impacto.
- La rodada Q dura 1,35 s y desplaza aproximadamente 2,86 m desde reposo en la prueba local. Mantiene dirección, enfriamiento y 28 puntos de daño de contacto una sola vez por objetivo. El efecto cian es más compacto y el cuerpo completa una vuelta.
- El rifle se adelanta y gira durante la recarga para hacer visible el gesto. La recarga reproduce una secuencia mecánica sintetizada original, sin archivos de sonido externos.
- Los disparos levantan progresivamente la mira, añaden una ligera desviación lateral y abren temporalmente la retícula. Se mantiene la línea de tiro desde la boca del arma y la comprobación de cobertura.

## Estructura

- `Assets/Scenes/TrainingArena.unity` guarda jugador, cámara, dummy, rifle, HUD, coberturas y marcas de equipo. La escena Alpha original se conserva.
- Los prefabs están en `Assets/Prefabs`; mallas, animaciones y materiales originales en `Assets/Art`. Las mallas se regeneraron sobre los mismos assets para conservar referencias de prefabs y escena.
- Antes de esta iteración se guardó una copia local en `ARENA_ZERO_TRAINING_BEFORE_VISUAL_PASS_2026-11-03`, junto al proyecto. No se creó ZIP ni se usó GitHub.

## Verificación en el Editor local

- Recompilación terminada sin errores. La consola registró 0 errores y 0 advertencias tras las pruebas realizadas.
- Se comprobó el disparo a la cabeza: dummy 100 → 66 HP; cargador 24 → 23. Seis disparos de prueba movieron la inclinación de la cámara aproximadamente 4,32° hacia arriba.
- Recarga con 4 balas: cargador 4 → 30, reserva 120 → 94. La pose y el HUD de recarga se observaron en Game View.
- Rodada contra el dummy: 100 → 72 HP y un solo impacto de contacto. Se observaron la animación y el efecto a mitad de la rodada.
- Se observaron en Game View el nuevo casco, las zonas de leche/cacao y la salpicadura al recibir daño. La evaluación humana de brillo, sonido, retroceso y sensación final queda para la próxima prueba del usuario.

## Para tu prueba

Abre `TrainingArena`, pulsa Play y prueba WASD, Shift, Espacio, Q, clic y R. F1 muestra controles. Compara especialmente el brillo, el casco/cuerpo, la fuerza del retroceso, la distancia de la rodada y el gesto/sonido de la recarga.
