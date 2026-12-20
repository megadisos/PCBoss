# PCBoss

Panel de escritorio para Windows x64 con un control para Android. Presenta 12 espacios por página, permite cambiar el orden y agregar webs y programas locales. Las ventanas de fábrica incluyen Customania, Search Console, Instagram, Facebook, estado del equipo, Dónde Jugar, notas, correo, Visor VTA+, archivos y ChatGPT.

**[Guía de instalación y uso](LEEME.txt)**

## Novedades de la versión 1.1

- El mosaico visita por turnos las webs de la página visible, captura cada ventana completa y libera la vista temporal. Las imágenes solo se mantienen en memoria. Los controles de privacidad por ventana permiten excluir sitios de esa carga automática.
- «Actualiza el mosaico» pide una actualización inmediata. Los intervalos disponibles son 1, 3 y 5 minutos, además del modo manual.
- «Cambio pantalla» mueve el panel al siguiente monitor extendido y conserva la vista activa. El botón del monitor hace lo mismo. El control Android original admite la orden por voz sin instalar otro APK.
- El explorador muestra el contenido de la carpeta. Los programas configurados muestran la última captura de su ventana cuando está disponible. No se ejecutan al iniciar el mosaico.

## Diseño

- Windows Forms y .NET Framework 4.8 alojan el panel en WebView2. El contenido de cada web se abre en otra vista sin acceso al puente de comandos. Por defecto se libera al salir.
- El explorador y las métricas leen Windows directamente. Las notas, las rutas y el perfil web se guardan en la cuenta local del equipo.
- Visor VTA+ se integra por localhost en el puerto 8765. Se requiere una instalación existente. Su código y sus credenciales quedan fuera de este proyecto.
- El micrófono del PC usa NAudio y el modelo pequeño español de Vosk. Android usa el reconocimiento de voz del sistema, que puede necesitar internet.
- El control móvil comparte los nombres de las ventanas y acepta órdenes para el catálogo configurado. El envío periódico de imágenes es opcional. No se ofrece una consola remota ni acceso arbitrario a rutas. El servicio HTTP solo se inicia al solicitar el QR. La clave de sesión se invalida al desconectarlo.
- Para acceso desde fuera de la red local se recomienda [Tailscale](https://tailscale.com/docs/how-to/quickstart). Usa la dirección que figura en el cliente de Tailscale del PC. No expongas TCP 18765 a internet. La vista periódica puede incluir información privada.

## Compilar el panel

Desde la raíz del repositorio, con Python 3.10 o superior y el runtime de .NET 8 disponible como `dotnet`, ejecuta `python build.py`. Puedes indicar la ruta absoluta al ejecutable de .NET mediante la variable `DOTNET`. Se puede compilar desde Linux. El resultado se ejecuta en Windows.

El script descarga las dependencias en `../deps`, verifica sus SHA-256 y genera `../pack/PCBoss`. Distribuye el directorio completo, incluida la carpeta de voz y las licencias. Usa un directorio de trabajo limpio. El HTML generado durante la compilación necesita el ejecutable para las funciones nativas.

## Compilar el control

Usa Linux, JDK 17, Android SDK Platform 34, Build Tools 34.0.0 y zip. Define `JAVA_HOME` y `ANDROID_HOME`. Indica en `KEYSTORE` la ruta absoluta de un almacén de firma privado con una clave propia y en `STOREPASS` su contraseña mediante tu gestor de secretos. El script presupone la misma contraseña para la clave y el almacén. Ejecuta `bash android.sh`. El resultado es `../PCBoss-Voz.apk`. Conserva tu clave en privado para firmar futuras actualizaciones.

## Verificación

Tras compilar el panel, instala Playwright para Python y Chromium. Ejecuta `python test_ui.py`. Para usar un Chromium local define `CHROMIUM` con su ruta. La prueba simula el puente de Windows y cubre navegación, comandos, notas, alta y eliminación de ventanas, paginación, ajustes y cuatro tamaños de pantalla. También comprueba el cambio de monitor por voz, la exclusión de ventanas privadas, el formato del catálogo móvil y el ajuste de las imágenes sin recortar.

Antes de distribuir una nueva versión, comprueba en equipos reales el inicio y cierre de Windows, el lector de voz, la vinculación del visor, la vista de aplicaciones externas y una sesión Android por Wi-Fi y por datos móviles.

## Componentes

El SDK WebView2 se obtiene de Microsoft. NAudio y QRCoder usan licencia MIT. El motor Vosk y el modelo español se obtienen de Alpha Cephei. Consulta [las licencias](licenses) y los avisos incluidos en la compilación. Los nombres de terceros identifican sus servicios. El repositorio no contiene perfiles de navegador ni claves de firma.
