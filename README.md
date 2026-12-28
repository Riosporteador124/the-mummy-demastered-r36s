<h1 align="center">The Mummy Demastered</h1>
<p align="center"><strong>PC · R36S y R36 Max · Port de Dani · R3 en pruebas</strong></p>
<p align="center"><img src="portada.jpg" width="540" alt="The Mummy Demastered"></p>
<p align="center">
<a href="https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/download/r36s-2026-12-28/the-mummy-demastered-r36s.zip"><img src="https://img.shields.io/badge/Descargar_port-ZIP-c81f35?style=for-the-badge" alt="Descargar port ZIP"></a>
<a href="https://riosporteador124.github.io/ports-by-dani/#ports"><img src="https://img.shields.io/badge/Ports_by_Dani-Cat%C3%A1logo-24292f?style=for-the-badge" alt="Ports by Dani · Catálogo"></a>
</p>
<p align="center"><a href="#instalación">Instalación</a> · <a href="#controles">Controles</a> · <a href="#ayuda">Ayuda</a> · <a href="https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/tag/r36s-2026-12-28">Ver release</a></p>

Explora los túneles bajo Londres y enfréntate al ejército de Ahmanet. Este port utiliza los datos de tu [copia de PC](https://store.steampowered.com/app/630310/The_Mummy_Demastered/) y permite prepararlos en la consola o en Windows x64.

> [!IMPORTANT]
> Falta validar la conversión completa desde `Mummy_Data` y probar esta revisión en cada sistema. FPS pendientes.

## Qué cambia en R3

La revisión del 28 de diciembre de 2026 reduce el posprocesado, las llamadas de depuración y las asignaciones de memoria durante las colisiones. También ajusta las consultas de cámara y plataformas móviles. Conserva el guardado local y los ajustes de vídeo.

| Requisito | Detalle |
|---|---|
| Juego original | Windows de 32 bits · Unity 5.5.3p4 Mono |
| Sistemas previstos | dArkOSClone · ArkOSClone · dArkOSRE · dArkOSEN · DavOS |
| Preparación | Linux AArch64 o Windows x64 · 2 GiB libres como mínimo |
| Ejecución | ARMhf de 32 bits · OpenGL ES 3 · texturas ASTC |

## Instalación

> [!WARNING]
> Guarda los originales fuera de la tarjeta. Al verificar la instalación, el preparador elimina de `gamedata` los archivos de entrada utilizados.

1. Descarga [el ZIP del port](https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/download/r36s-2026-12-28/the-mummy-demastered-r36s.zip) y extrae juntos `The Mummy Demastered.sh` y `mummydemastered/`.
2. Copia la carpeta completa del juego a `mummydemastered/gamedata/Mummy_Data/`. Mantén las escenas, las texturas, `Resources` y `Managed`. Puedes omitir el EXE.
3. **En consola**, coloca el lanzador y la carpeta en `ports/` y abre el juego desde Ports. **En Windows x64**, ejecuta primero `mummydemastered/Preparar en Windows.cmd` y copia ambos elementos a `ports/` al terminar.

### Actualizar desde otra revisión

Respalda `mummydemastered/saves/` y conserva el archivo activo `mummydemastered/mummy.apk`. Extrae R3 sobre el port anterior y abre el lanzador. Este APK es el contenedor local que genera el port de PC. Si usas una copia de ese contenedor en `gamedata/`, retira antes la carpeta `Mummy_Data`, que tiene prioridad.

## Controles

| Momento | Botón | Acción |
|---|---|---|
| Preparación en consola | Select + Start | Cancela la conversión. Al abrir de nuevo se retoma el progreso guardado de shaders y texturas. |
| Partida | R3 (pulsar el stick derecho) | Muestra u oculta los FPS. El contador empieza oculto. |
| Partida | Select + Start | Sale del juego. Guarda antes de salir. |

## Ayuda

- Si falla la extracción, abre `Verificar adaptador.cmd` en Windows o compara el ZIP con [SHA256SUMS.txt](SHA256SUMS.txt).
- Si falla la conversión, revisa `reports/setup.log` y comprueba que el SHA-256 de `Mummy_Data/Managed/Assembly-CSharp.dll` sea `35a1e7f24a70f0ae8de20d9b18e20b3e2012ce079f97d6f6a126562ec5fd66fd`.
- Si el juego se cierra, consulta `logs/game.log` o `log.txt`. [Reporta el problema](https://github.com/Riosporteador124/the-mummy-demastered-r36s/issues) con tu consola, sistema y paso donde ocurrió.

## Código y licencias

Dani mantiene el port. Puedes consultar el [código C#](mummydemastered/source), el [lanzador](The%20Mummy%20Demastered.sh) y la [conversión gráfica](mummydemastered/tools/convert_graphics.py). Para instalar usa el ZIP de la release, que incluye las dependencias y sus avisos en `mummydemastered/licenses/`.

[Mono.Cecil](mummydemastered/licenses/Mono.Cecil.txt) y [PortMaster-Unity](mummydemastered/licenses/PortMaster-Unity.txt) conservan sus licencias. El juego de WayForward y su [arte promocional](https://www.nintendo.com/es-ar/store/products/the-mummy-demastered-switch/) pertenecen a sus respectivos titulares. El port requiere los datos de tu propia copia.
