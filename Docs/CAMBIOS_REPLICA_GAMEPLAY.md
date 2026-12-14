# Pase de gameplay de referencia — TrainingArena

Referencia: gameplay móvil aportado por el usuario en `1793759333162_original-4c870f50-4f05-43b5-b10e-cae19c7727d6.mp4`.

## Cambios guardados

- La misma escena `TrainingArena` reemplaza el aspecto anterior: zona de leche casi blanca, zona cacao malva, coberturas grises y cacao oscuro, fachadas azules, pilares verdes, fondo azul, árboles estilizados y nubes. Los límites físicos siguen presentes.
- Nimbo ahora tiene cuerpo blanco sencillo y casco redondo turquesa. El rostro es más pequeño y las botas no destacan; Coralín mantiene una forma compatible con colores cacao. Se conservaron el rig real de 12 huesos y los clips de movimiento, salto, disparo, recarga y rodada.
- El rifle se reconstruyó como un arma angular oscura con culata, cajón, cargador, cañón y miras. El disparo probado y sus reglas de daño se conservaron. Se añadieron fogonazo de varias puntas, casquillos temporales y números de daño amarillos.
- HUD compacto de equipo, vida, arma y habilidad al estilo de la composición del video; la habilidad Q queda abajo a la derecha. Las salpicaduras claras aparecen al recibir daño.
- Tres rivales cacao se desplazan lateralmente, animan el cuerpo, comprueban si ven al jugador y disparan. Comparten el sistema de vida, hitboxes y reaparición. Es combate local contra bots en una sola arena.

## Verificación

- Compilación de scripts terminada sin errores.
- En Play se comprobaron 3 `ArenaBotAI`, casquillos tras disparar, cargador 30 → 29 y daño recibido de bots (100 → 84 HP en una prueba cercana).
- Capturas de Game View revisadas para inicio y combate; la prueba de combate mostró 1 eliminación, dos rivales visibles y salpicadura de daño.
- Consola: 0 errores y 0 advertencias tras el pase y las pruebas.

## Alcance de esta versión

Esta versión reproduce la presentación y el núcleo de combate observado para que el usuario evalúe la sensación en PC. Sigue siendo una partida local contra bots: aún no reproduce la red, la selección completa de héroes y armas, ni la lógica exacta de llenar la botella del video. Las imágenes, mallas, efectos y sonidos usados en el proyecto son originales.

## Prueba del usuario

Abrir `TrainingArena` y pulsar Play. Probar WASD, Shift, Espacio, clic, botón derecho, R y Q; F1 muestra ayuda. Evaluar especialmente parecido visual con el video, lectura del rifle, movimiento de rivales, retroceso, recarga, fogonazo, casquillos y dificultad del combate.
