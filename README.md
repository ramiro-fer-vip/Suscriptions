# Suscripciones

Aplicación de escritorio para **Windows 11** (WPF, **.NET 10**, tema Fluent nativo con modo claro/oscuro del sistema) para gestionar suscripciones, recibir avisos antes de cada vencimiento y vigilar la caducidad de tarjetas y certificados.

## Qué hace

| Área | Detalle |
| --- | --- |
| **Suscripción** | Aplicación/sitio al que estás suscrito, aplicación/sitio por el que contrataste, imagen (se muestra en una cajita junto a la suscripción), notas. |
| **Plan** | Tipo de plan (Pro, Premium… editable), características del plan tal como se contrató, y beneficios incluidos: **tokens, créditos, dinero** u otros (varios por plan). |
| **Cobro** | Precio y moneda; periodicidad semanal, quincenal, mensual, bimestral, trimestral, semestral, anual o **personalizada** (cada N días/semanas/meses/años); fecha de contratación y de vencimiento. |
| **Fechas** | Los vencimientos se calculan siempre desde la fecha ancla: un cobro del día 31 cae el 28 en febrero y vuelve al 31 en marzo; un 29-feb anual cae el 28-feb en años no bisiestos. |
| **Renovación / pago** | En renovación automática la fecha es de **próximo pago/renovación** (p. ej. el mes siguiente), no de caducidad. Con renovación detenida sí es fecha de fin. Lifetime no tiene calendario. |
| **Tarjetas** | Marca (Visa, Mastercard, Diners y American Express por defecto; puedes añadir más), **últimos 4 dígitos**, banco, crédito/débito, caducidad e imagen. Fecha de inicio opcional, con alerta automática a **11 meses** (editable) y mensaje opcional. Nunca se guarda el número completo. En Suscripciones se puede **filtrar por tarjeta**. |
| **Certificados** | Nombre, emisor, fecha de caducidad, aviso (como las suscripciones) e imagen opcional. |
| **Avisos de suscripción** | Por defecto **7 días antes**. Por suscripción puedes elegir: valor por defecto, **uno o varios días antes** (p. ej. `7, 3, 1`, `0` = el mismo día) o **una fecha concreta** anterior al vencimiento; además hora propia y desactivarlos. |
| **Avisos de tarjeta** | Aviso antes de que caduque (30 días por defecto, configurable por tarjeta), indicando qué suscripciones la usan. También el aviso de la fecha de inicio. |
| **Avisos de certificado** | Aviso antes de que caduque (30 días por defecto, configurable por certificado). |
| **Segundo plano** | Icono en la bandeja de la barra de tareas (clic = abrir; menú: abrir, agregar suscripción, revisar avisos, salir). Al cerrar la ventana la app sigue viva. Opción de iniciar con Windows (`--background`, sin ventana). Una sola instancia: abrirla de nuevo muestra la ya existente. |
| **Alertas** | Notificaciones de Windows (globo de la bandeja), comprobación cada 30 s y al reanudar tras suspender; panel con próximos vencimientos e historial de avisos. Un aviso no se repite dentro del mismo ciclo. |
| **Tipos y promociones** | Paid, Free, Lifetime (pago único sin caducidad) o sin tipo definido. Promociones: **% descuento**, **tiempo gratis** (días/semanas/meses/años) o **mejora de plan** (Pro, Plus…). Al vencer vuelven la tarifa/plan normales; Atención lo indica. |
| **Cuenta y sitios** | Usuario/correo del servicio y uno o varios sitios web (abrirlos desde la lista con un clic). |
| **Atención** | Pantalla aparte con lo que tiene alertas o está a ≤3 días del próximo pago, caducidad o aviso de inicio de tarjeta, aunque no se hayan configurado avisos. |
| **Cambio de pago** | Opción de avisar si cambia el monto o el método de pago (guarda la referencia de fecha/monto/tarjeta). |
| **Idiomas** | Español, English, Italiano, Deutsch y Français. Al primer arranque se **detecta el idioma de Windows** (si no está soportado se usa inglés). Se cambia al instante, sin reiniciar, con la **bandera de la esquina superior derecha** (menú: Automático + 5 idiomas); la elección se guarda y también traduce el icono de la bandeja, los avisos, los diálogos y el formato de fechas y números. |
| **Exportar / importar** | En Configuración → Datos: **ZIP** (datos + imágenes) o **JSON** (mismo formato que `data.json`). La importación reemplaza los datos actuales tras confirmar. |

## Ejecutar y compilar

Requisitos: SDK de .NET 10 (o superior) en Windows 10/11.

```powershell
dotnet run --project src/Suscripciones.App      # ejecutar
dotnet build -c Release                         # compilar la app en Release (sin el proyecto ni las librerías de test)
dotnet test                                     # pruebas (lógica de fechas, avisos, persistencia y ViewModels)

# Publicar (requiere el runtime de escritorio de .NET 10 en el equipo destino)
dotnet publish src/Suscripciones.App -c Release -r win-x64 --self-contained false -o publish

# O autocontenido (no requiere instalar .NET)
dotnet publish src/Suscripciones.App -c Release -r win-x64 --self-contained true -o publish
```

El ejecutable queda en `publish\Suscripciones.exe`.

## Idiomas

Los textos viven en `src/Suscripciones.Core/Localization/Languages/{es,en,it,de,fr}.json` (incrustados en el ensamblado). En XAML se usan con `{loc:T Clave}` y en código con `Loc.T("Clave", args)`. Para añadir un idioma: crear su `.json` con las mismas claves, registrarlo en `Loc.Supported` y añadir su bandera en `Themes/Flags.xaml` (`Flag_xx`). Las pruebas comprueban que todos los idiomas tienen las mismas claves y marcadores `{0}`, y que cada clave usada en el código o en XAML existe.

Guías de funcionamiento para usuarios (una por idioma): carpeta [`docs/`](docs/README.md).

## Datos

Se guardan localmente en `%LocalAppData%\Suscripciones\`:

- `data.json` — suscripciones, tarjetas, certificados, ajustes e historial de avisos (con copia `.bak` en cada guardado).
- `images\` — imágenes de suscripciones, tarjetas y certificados (se copian al elegirlas).
- `error.log` — solo si ocurre un error inesperado.

Con la variable de entorno `SUSCRIPCIONES_DATA` puedes usar otra carpeta (p. ej. una sincronizada con OneDrive).

## Estructura

```
src/Suscripciones.Core   Modelos, cálculo de fechas (BillingCalendar), motor de avisos (AlertEngine), persistencia (DataStore)
src/Suscripciones.App    Interfaz WPF: vistas, ViewModels, bandeja, inicio con Windows, instancia única
tests/Suscripciones.Tests
```
