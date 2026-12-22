# Suscripciones — Guía de uso (Español)

Aplicación de escritorio para Windows 11 que te ayuda a controlar suscripciones, fechas de pago o renovación, caducidad de tarjetas y avisos. Versión **1.0.7**.

## Idea general

No guarda el número completo de la tarjeta: solo marca, banco, últimos 4 dígitos y caducidad. Los datos viven en tu PC (`%LocalAppData%\Suscripciones\`).

La fecha que ves en la lista **no siempre es una caducidad**:

- Con **renovación automática** es la fecha del **próximo pago / renovación** (por ejemplo, el mes siguiente en un plan mensual).
- Con **renovación detenida** sí es la fecha en la que **termina**.
- **Lifetime** no tiene calendario de pagos ni caducidad.

## Pantallas

### Suscripciones

Lista principal con resumen (gasto del **próximo mes** separado por periodicidad, vigentes, próximo pago), búsqueda, filtros de estado y **filtro por tarjeta**.

Cada fila muestra imagen o inicial, plan, periodicidad, renovación, tarjeta, cuenta, promociones/beneficios, precio del periodo actual y cuántos días faltan.

Acciones rápidas:

- Abrir sitio(s) web configurados
- Pausar / reactivar la renovación automática
- Editar o eliminar

### Estadísticas

Arriba: gastos mensuales (mes anterior con nombre, próximo mes y promedio). Abajo: gastos anuales pasados (mes anterior si hubo y total del año). A la derecha: pagos anuales a realizar agrupados por mes de cobro.

### Tarjetas

Registro de medios de pago (Visa, Mastercard, Diners, American Express u otras marcas que añadas), con imagen opcional (recortable como en suscripciones). Puedes asociarlas a suscripciones y recibir avisos antes de que caduquen. También puedes indicar una **fecha de inicio**: la alerta se coloca 11 meses después (editable) y admite un mensaje opcional.

### Certificados

Caducidad, aviso (como las suscripciones) e imagen opcional.

### Alertas

- **Próximos vencimientos**: pagos/renovaciones, caducidades de tarjeta, avisos de inicio de tarjeta y caducidades de certificado.
- **Historial**: avisos ya mostrados.
- **Revisar ahora**: fuerza la comprobación.

### Atención

Pantalla aparte con lo que conviene mirar ya:

- suscripciones, tarjetas o certificados **con alertas activas**, o
- a **3 días o menos** del próximo pago, caducidad o aviso de inicio de tarjeta, **aunque no tengan avisos configurados**.

### Configuración

Antelación y hora por defecto de los avisos, avisos de tarjetas, marcas disponibles, **apariencia** (tema del sistema claro/oscuro, Midnight Blue, Esmeralda, Azul eléctrico, Naranja eléctrico, Amatista, o temas personalizados), moneda, inicio con Windows, segundo plano al cerrar, y acceso a la carpeta de datos.

**Exportar / importar:** en Datos puedes guardar un respaldo **ZIP** (datos + imágenes) o **JSON** (solo datos, mismo formato que `data.json`). Al importar se **reemplazan** suscripciones, tarjetas, avisos y ajustes actuales.

## Idioma

Bandera arriba a la derecha:

1. **Automático** — usa el idioma de Windows (si no está soportado, inglés).
2. Español, English, Italiano, Deutsch, Français.

El cambio es inmediato y se guarda. También afecta a la bandeja, los avisos, los diálogos y el formato de fechas y números.

## Cómo añadir o editar una suscripción

### Servicio

- **Suscrito a**: nombre del servicio (obligatorio).
- **Contratado a través de**: App Store, web, etc.
- **Usuario o correo**: cuenta con la que entras en el servicio.
- **Imagen**: opcional; al elegirla (o con **Ajustar región**) arrastras para elegir la zona del marco y usas zoom **50 %–250 %** (alejar reduce el tamaño del sujeto; acercar muestra más detalle).
- **Sitios web**: una o varias URL (con etiqueta). Desde la lista principal las abres con el icono de enlace.

### Plan

Tipo (Pro, Premium…), características originales y beneficios (tokens, créditos, dinero u otro).

### Tipo de suscripción

| Tipo | Comportamiento |
| --- | --- |
| **De pago** | Cobro periódico habitual. |
| **Gratis** | Sin cobro, o con periodos gratis antes de empezar a pagar. |
| **Lifetime** | Un solo pago; sin fecha de renovación ni caducidad. |
| **Sin tipo de pago** | Aún no defines cómo se cobra. |

### Cobro y fechas

- Precio, moneda y periodicidad (semanal, quincenal, mensual, bimestral, trimestral, semestral, anual o personalizada).
- **Fecha de contratación**.
- **Fecha de vencimiento / próximo pago**: por defecto **deshabilitada y calculada sola** (contratación + periodicidad). Marca “indicar manualmente” solo si quieres fijarla tú.
- **Renovación**: automática o detenida (no aplica a Lifetime).
- **Tarjeta de pago**: opcional.

Los cobros del día 31 se recalculan desde una fecha ancla: tras un mes corto pueden caer el 28, pero vuelven al 31 cuando el mes lo permite.

### Promociones

Puedes añadir varias. Tipos:

1. **% Descuento** — porcentaje, duración, y si el precio de la suscripción es el **actual (con dto.)** o el **final**
2. **Tiempo gratis** — desde el inicio o tras el primer pago; duración o fecha concreta para empezar a pagar
3. **Mejora de plan** — plan durante la promo (p. ej. Pro) y plan al terminar (p. ej. Basic), con duración

Al terminar vuelve la **tarifa/plan normales**. Lista, tooltips, **Avisos** y **Atención** muestran el precio/plan actual y el posterior.

### Avisos de la suscripción

- Usar el valor global (7 días antes por defecto)
- Días personalizados (`7, 3, 1`; `0` = el mismo día)
- Una fecha concreta anterior al pago
- Hora propia
- Desactivar avisos de fecha
- **Avisarme si cambia el monto o el método de pago** (guarda una referencia de fecha, monto y tarjeta)

## Tarjetas

Alta/edición: imagen opcional, marca, últimos 4 dígitos, banco, crédito/débito, mes/año de caducidad, fecha de inicio con alerta a 11 meses (mensaje opcional) y días de antelación del aviso de caducidad.

## Certificados

Nombre, emisor, fecha de caducidad, aviso e imagen opcional.

## Segundo plano

- Al cerrar la ventana (si está activado) la app sigue en el **icono de la bandeja**.
- Clic en el icono: abrir. Menú: abrir, agregar, revisar avisos, salir.
- Puede **iniciar con Windows** en segundo plano.
- Solo una instancia: abrir otra vez trae la ya abierta.

Los avisos salen como globo de la bandeja. Se comprueban cada ~30 s y al reanudar el equipo.

## Dónde se guardan los datos

`%LocalAppData%\Suscripciones\`

- `data.json` (+ `.bak`)
- `images\`
- `error.log` solo si hay un error inesperado

Variable `SUSCRIPCIONES_DATA` para usar otra carpeta.

## Consejos rápidos

1. Plan mensual con renovación automática → la fecha es el **próximo cobro**, no “cuándo se acaba”.
2. Lifetime → no esperes avisos de renovación.
3. Promo o meses gratis → configúralos en **Promociones**; al vencer vuelve la tarifa/plan normal.
4. Usa **Atención** como checklist de lo urgente.
5. Cambia el idioma con la bandera; no hace falta reiniciar.
