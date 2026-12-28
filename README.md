<h1 align="center">The Mummy Demastered</h1>
<p align="center"><strong>PC · R36S y R36 Max · Port de Dani · R3 · Cámara 4:3 · En pruebas</strong></p>
<p align="center"><img src="portada.jpg" width="540" alt="The Mummy Demastered"></p>
<p align="center">
<a href="https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/download/r3-camara-4-3/the-mummy-demastered-r36s.zip"><img src="https://img.shields.io/badge/Descargar_port-ZIP-c81f35?style=for-the-badge" alt="Descargar port ZIP"></a>
<a href="https://riosporteador124.github.io/ports-by-dani/#ports"><img src="https://img.shields.io/badge/Ports_by_Dani-Cat%C3%A1logo-24292f?style=for-the-badge" alt="Ports by Dani · Catálogo"></a>
</p>
<p align="center"><a href="#instalación">Instalación</a> · <a href="#controles">Controles</a> · <a href="#rendimiento">Rendimiento</a> · <a href="#ayuda">Ayuda</a> · <a href="https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/tag/r3-camara-4-3">Ver release</a></p>

Explora los túneles bajo Londres y enfréntate al ejército de Ahmanet. Este port utiliza los datos de tu [copia de PC](https://store.steampowered.com/app/630310/The_Mummy_Demastered/) y permite prepararlos en la consola o en Windows x64.

> [!IMPORTANT]
> **R3 en pruebas.** Si ya tienes una instalación compatible, ve a [Actualizar sin perder la partida](#actualizar-sin-perder-la-partida). Para una instalación nueva necesitas la carpeta completa `Mummy_Data` de Windows. Falta validar esa conversión de principio a fin.

## Novedades de R3 · Cámara 4:3

En **640 × 480**, la cámara recupera el ancho de referencia en las zonas verticales. En las zonas de poca altura y en la **R36S Max** se mantiene el encuadre anterior. El ajuste se comprobó en PC con los límites del mapa. Queda pendiente la comprobación física en consola.

El lanzador también reconoce un perfil gráfico de dArkOS RE para equipos RK3326 compatibles. Comprueba la versión del sistema y del controlador antes de seleccionar la biblioteca privada de 32 bits. Los controladores instalados se mantienen intactos.

**Si ya instalaste la [R3 anterior](https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/tag/r36s-2026-12-28)**, sigue los pasos de actualización. El lanzador distingue las dos revisiones y puede volver a preparar el contenedor al abrir el juego por primera vez.

## Requisitos

| Componente | Detalle |
|---|---|
| Edición de PC | Windows x86 de 32 bits · Unity 5.5.3p4 Mono |
| Descarga | 135,2 MiB en ZIP · 294,7 MiB extraídos antes de añadir el juego |
| Espacio de trabajo | Deja al menos 2 GiB libres **después** de copiar `Mummy_Data`. |
| Preparación | Consola Linux ARM64 o PC con Windows x64 |
| Ejecución | Soporte ARMhf de 32 bits, EGL, OpenGL ES 3 y texturas ASTC |
| Idioma y guardado | Español por defecto · Tres ranuras locales |

El preparador de la consola funciona en ARM64 y el juego se ejecuta en ARMhf. Si el sistema solo admite aplicaciones de 64 bits, la preparación puede terminar aunque el juego no arranque.

**Sistemas previstos** · dArkOSClone, ArkOSClone, dArkOS RE, dArkOS EN y DavOS. Hay mediciones previas en una R36S Max con dArkOS4Clone a 720 × 720. ArkOSClone cuenta con un perfil gráfico específico. Queda por comprobar la primera instalación en cada sistema y la imagen a 640 × 480.

## Instalación

> [!WARNING]
> Guarda los originales fuera del port. Después de verificar la instalación, el preparador elimina de `gamedata` las copias utilizadas para liberar espacio. Esto ocurre tanto en Windows como en la consola.

1. Descarga [the-mummy-demastered-r36s.zip](https://github.com/Riosporteador124/the-mummy-demastered-r36s/releases/download/r3-camara-4-3/the-mummy-demastered-r36s.zip) y extráelo por completo. Mantén juntos `The Mummy Demastered.sh` y la carpeta `mummydemastered/`.
2. En Windows puedes ejecutar `Verificar adaptador.cmd` antes de añadir los datos del juego.
3. Busca `Mummy_Data` junto al ejecutable de tu copia de PC. Copia la carpeta completa dentro de `mummydemastered/gamedata/`. Incluye las escenas, texturas, `Resources` y `Managed`. Puedes omitir el EXE.
4. Comprueba que existe `mummydemastered/gamedata/Mummy_Data/Managed/Assembly-CSharp.dll`. Si encuentras dos carpetas `Mummy_Data` anidadas, corrige la ruta. Linux distingue mayúsculas y minúsculas.

Elige **uno** de los dos métodos.

### Desde la consola

Copia el lanzador y la carpeta a `ports/` en la tarjeta que usa tu sistema. Abre **The Mummy Demastered** desde Ports. El primer inicio comprueba los archivos, aplica los parches y convierte los gráficos. La duración depende de la consola y de la tarjeta.

Para interrumpir el proceso, pulsa **Select + Start**. Conserva los datos y archivos temporales. Al abrir el port de nuevo, el preparador puede reutilizar el progreso de shaders y texturas.

### Desde Windows x64

Ejecuta `mummydemastered/Preparar en Windows.cmd` en la carpeta extraída. Espera el mensaje de instalación completa. Copia el lanzador y toda la carpeta `mummydemastered/`, incluidos los archivos ocultos, a `ports/`. Expulsa la tarjeta de forma segura y abre el juego desde Ports.

### Actualizar sin perder la partida

1. Guarda en un punto de guardado, cierra el juego y copia `mummydemastered/saves/` fuera de la tarjeta. Las tres ranuras son `slot1.save`, `slot2.save` y `slot3.save`.
2. Conserva la instalación actual, incluido `mummydemastered/mummy.apk`, el OBB generado, `android_package.json`, `plugins.map` y los archivos ocultos.
3. Extrae R3 sobre la instalación existente. **Combina las carpetas** y reemplaza solo los archivos incluidos en el ZIP. Sustituir la carpeta completa puede borrar las partidas.
4. Abre el port o usa el preparador de Windows. Reconoce la base compatible, R1, R2 y R3. Carga tu ranura y comprueba el progreso antes de eliminar el respaldo.

<details>
<summary>¿Cómo traslado el port a una tarjeta nueva?</summary>

Extrae R3 en una carpeta nueva. Copia el `mummy.apk` de tu instalación anterior compatible dentro de `mummydemastered/gamedata/` y las partidas en `mummydemastered/saves/`. El contenedor se genera a partir de la edición de PC y no incluye las partidas. No necesitas una edición móvil.

Usa una sola entrada. Si también copias `Mummy_Data`, el preparador dará prioridad a esa carpeta. Tras la preparación, conserva el archivo activo `mummydemastered/mummy.apk`.

</details>

## Controles

El port utiliza la distribución Nintendo. Si las letras de tu consola son distintas, guíate por la posición de los botones.

| Botón | Acción |
|---|---|
| Cruceta o stick izquierdo | Moverse y dirigir la puntería |
| **A** · derecha | Saltar o confirmar en los menús |
| **B** · abajo | Acción o desplazamiento, volver en los menús |
| **X** · arriba | Disparar el arma principal |
| **Y** · izquierda | Cambiar de arma |
| **R1** | Usar el arma secundaria o lanzar |
| **L2** o **R2** | Fijar la puntería |
| **Start** | Pausar |
| **Select** | Abrir el mapa o la pantalla secundaria |
| **R3** · pulsar el stick derecho | Mostrar u ocultar los FPS |
| **Select + Start** | Cancelar la preparación o salir de la partida **sin guardar** |

El contador empieza oculto y se actualiza aproximadamente cada segundo. La tabla refleja la asignación del código. La configuración SDL del sistema puede cambiar la correspondencia física de los botones y gatillos.

## Rendimiento

**41,84 FPS de promedio** en tres pasadas comparables de R3 de unos 14 segundos cada una, frente a **15,58 FPS** en la versión anterior. Se utilizó una R36S Max con dArkOS4Clone 20261008, RK3326, Mali-G31 y pantalla de 720 × 720.

Las mediciones corresponden a la R3 previa al ajuste de cámara. Esta revisión todavía no tiene un promedio propio. El rendimiento puede variar durante la campaña, especialmente al cargar una zona.

### Qué cambia en R3

- **Gráficos.** Se desactivan 15 pases de posprocesado, incluidos el desenfoque y la oclusión ambiental. Se reducen las sombras y se evita volver a dibujar partes del mapa sin necesidad.
- **Físicas y memoria.** El juego reutiliza memoria para las colisiones 2D y datos de la cámara y las plataformas móviles. Se eliminan 39 llamadas de dibujo de depuración.
- **Conversión.** El preparador convierte los shaders para OpenGL ES 3 y las texturas compatibles a bloques ASTC de 4 × 4. El lanzador selecciona el perfil gráfico y la salida de audio disponible.

Las pruebas de actualización de la R3 anterior se realizaron antes del cambio de encuadre. Quedan pendientes las pruebas físicas de imagen, sonido, mandos, guardado y transiciones en cada sistema.

## Ayuda

| Problema | Qué revisar |
|---|---|
| El juego no aparece en Ports | Comprueba que el archivo `.sh` y la carpeta estén juntos en `ports/` de la tarjeta correcta, sin una carpeta intermedia. |
| El preparador rechaza los datos | Revisa la ruta y la edición de Windows. Evita mezclar DLL de distintas versiones. Comprueba la huella indicada abajo. |
| La conversión se detiene | Comprueba el espacio libre y revisa `reports/setup.log` o el mensaje de Windows antes de volver a intentarlo. |
| Pantalla negra o regreso al menú | Revisa `logs/startup.log` y `log.txt`. Si aparece `Can't load EGL/GL library`, incluye esa línea en el reporte. Conserva los controladores del sistema. |
| Falta una partida | Cierra el juego, respalda la carpeta actual y restaura tu copia en `mummydemastered/saves/`. Verifica la tarjeta y la ranura. |

<details>
<summary>Comprobar los archivos en Windows</summary>

Abre PowerShell en la carpeta donde descargaste el ZIP y ejecuta este comando.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath ".\the-mummy-demastered-r36s.zip"
```

Compara el resultado con [SHA256SUMS.txt](SHA256SUMS.txt). Para verificar la edición del juego, abre PowerShell junto a la carpeta original `Mummy_Data` y ejecuta lo siguiente.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath ".\Mummy_Data\Managed\Assembly-CSharp.dll"
```

La huella esperada antes de preparar los datos es `35a1e7f24a70f0ae8de20d9b18e20b3e2012ce079f97d6f6a126562ec5fd66fd`. La DLL optimizada tendrá una huella diferente.

</details>

### Informar de un fallo

Guarda los registros **antes de volver a abrir el port**. Las rutas de la tabla parten de `mummydemastered/`. El registro de partida se copia desde `/tmp` a `logs/game.log` al salir y puede faltar si la consola se bloquea.

[Abre una incidencia](https://github.com/Riosporteador124/the-mummy-demastered-r36s/issues) con el modelo, sistema y versión, resolución, método de instalación y pasos para reproducir el fallo. Si actualizaste, indica la revisión anterior. Adjunta solo los registros relevantes, sin datos personales ni archivos del juego.

## Código y licencias

Dani mantiene el port. Puedes consultar el [código C#](mummydemastered/source), el [ajuste de cámara](mummydemastered/source/framing/Frame.cs), el [lanzador](The%20Mummy%20Demastered.sh) y la [conversión gráfica](mummydemastered/tools/convert_graphics.py). Para instalar usa el ZIP de la release, que incluye las dependencias y sus avisos en `mummydemastered/licenses/`.

[Mono.Cecil](mummydemastered/licenses/Mono.Cecil.txt) y [PortMaster-Unity](mummydemastered/licenses/PortMaster-Unity.txt) conservan sus licencias. El juego de WayForward y su [arte promocional](https://www.nintendo.com/es-ar/store/products/the-mummy-demastered-switch/) pertenecen a sus respectivos titulares. El port requiere los datos de tu propia copia.
