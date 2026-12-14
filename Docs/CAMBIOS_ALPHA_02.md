# Cambios respecto al prototipo anterior

- Implementación completa **dentro de Unity** (C#) en lugar de un juego HTML/WebGL.
- Cámara horizontal sin inversión (eje positivo de Mouse X suma al yaw).
- Movimiento WASD relativo a la cámara con giro del personaje orientado a la misma dirección de apuntado.
- Movimiento más ágil, aceleración y control en el aire.
- Salto alto (2.15 m aprox) y plataformas 1.05 / 1.55 / 1.85 m; muros 3.25 / 3.7 m.
- Mascotas blanditas y redondeadas **Nimbo** y **Coralín**, no robots; diseños propios.
- Sonidos sintéticos originales (disparo, salto, paso, recarga, impacto, esquiva, eliminación).
- Rifle con 30 balas y 120 de reserva, cadencia, recarga, disparos a zonas del cuerpo, diana inmóvil y respawn.
- Opción T de autodisparo al apuntar sobre el personaje, sin asistencia de apuntado.
- Tarritos visuales para mostrar la temática futura; sin lógica de captura todavía.
- Construcción automática de escena y URP en Unity Editor.
- Herramientas visuales y gameplay parametrizables para la siguiente iteración.

Limitación conocida: no fue posible ejecutar Unity Editor para inspeccionar visualmente el proyecto o compilar un EXE en este entorno. La primera ejecución real en Unity 6.3 debe validarse siguiendo PLAN_DE_PRUEBAS.md.
