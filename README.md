# 🦙 LlamitasStore

### Sistema de gestión y administración de una tienda

LlamitasStore es una aplicación web desarrollada para facilitar la administración de una tienda, permitiendo gestionar productos, categorías, proveedores, usuarios, ventas e inventario desde un mismo sistema.

El proyecto busca optimizar el manejo de la información, mantener un mejor control de las operaciones y garantizar una administración organizada mediante una base de datos relacional.

---

## 📌 Características principales

- **Gestión de usuarios:** registro y administración de usuarios del sistema.
- **Roles y permisos:** organización de accesos según las funciones de cada usuario.
- **Productos y categorías:** administración de productos, precios y existencias.
- **Proveedores:** registro y gestión de información de proveedores.
- **Inventario:** control de entradas y disponibilidad de productos.
- **Ventas:** registro y administración de operaciones de venta.
- **Detalle de ventas:** control de productos, cantidades y precios por operación.
- **Control de stock:** descuento y devolución automáticos al vender o cancelar, con historial de movimientos.
- **Pagos:** tarjeta, QR bancario, criptomonedas (Binance Pay), transferencia y contra entrega.
- **Cierre de caja:** resumen de ventas por día, semana y mes para el administrador, exportable a Excel (CSV).

## 🛠️ Tecnologías utilizadas

| Tecnología | Función |
|---|---|
| C# | Lenguaje de programación |
| ASP.NET Core | Desarrollo de la aplicación web |
| Entity Framework Core | Acceso y gestión de datos |
| PostgreSQL (Supabase) | Sistema de base de datos |
| HTML5 y CSS3 | Estructura y estilos de interfaz |
| Visual Studio Code | Entorno de desarrollo |
| Supabase Studio | Administración de la base de datos |

## 🗄️ Base de datos

El sistema utiliza una base de datos relacional para organizar la información y mantener las relaciones entre sus diferentes entidades.

### Principales entidades

- Usuario
- Rol
- Permiso
- Módulo
- Producto
- Categoría
- Proveedor
- Inventario
- Venta
- Detalle de venta

### Normalización

La estructura de la base de datos está diseñada siguiendo las tres formas normales (1FN, 2FN y 3FN), buscando:

- Evitar la duplicación innecesaria de información.
- Mantener los datos organizados.
- Establecer relaciones mediante claves primarias y foráneas.
- Mejorar la integridad y consistencia de los registros.

## ⚙️ Control de stock e integridad

El stock se actualiza desde la aplicación, dentro de transacciones, y cada cambio queda registrado:

- **Ventas:** al confirmar un pedido se descuenta el stock y se registra un movimiento de inventario de tipo *Salida*.
- **Cancelaciones:** si un pedido se cancela, el stock se devuelve con un movimiento de tipo *Devolución*.
- **Historial:** la tabla `movimiento_inventario` guarda cada entrada y salida con el stock resultante, el motivo y el usuario.

La base de datos también protege la información con reglas propias:

- **Restricciones CHECK:** precios, stock y cantidades nunca negativos; fechas de cupones y promociones coherentes; calificaciones de 1 a 5.
- **Índices únicos:** SKU, slugs, números de pedido y códigos de cupón no se repiten.
- **Claves foráneas:** mantienen las relaciones entre productos, pedidos, usuarios, etc.

> El script de la base anterior en MySQL (con triggers y un procedimiento almacenado) se conserva como referencia en `docs/legacy/`.

## 💳 Pagos

| Método | Cómo se confirma |
|---|---|
| Tarjeta de crédito/débito | Automático: la pasarela avisa por webhook firmado. |
| Criptomonedas (Binance Pay, USDT) | Automático: webhook de Binance verificado con su clave pública. |
| QR bancario | El cliente sube el comprobante y el personal lo confirma en `/admin/pagos`. |
| Transferencia | Igual que QR. |
| Contra entrega | El personal lo confirma al recibir el dinero. |

**Plazos:** los pedidos con tarjeta o cripto sin pagar se cancelan a los 30 minutos y los de QR sin comprobante a las 24 horas; el stock vuelve al inventario (`Pagos:MinutosExpiracionEnLinea`, `Pagos:HorasExpiracionQr`).

### Seguridad de los pagos

- **La tienda nunca ve ni guarda números de tarjeta ni CVV.** El cliente los escribe en la página de la pasarela; la tienda solo recibe el resultado.
- **Webhooks verificados:** se aceptan solo con firma criptográfica válida (HMAC-SHA256 en la pasarela de prueba, RSA-SHA256 en Binance Pay) y de menos de 5 minutos; cada evento se procesa una sola vez y el monto/moneda deben coincidir con lo cobrado.
- **Cifrado de datos:** los comprobantes, los detalles que devuelve la pasarela (marca y últimos 4 dígitos, id del pagador) y los webhooks recibidos se guardan cifrados con ASP.NET Data Protection (AES-256 + HMAC).
- **Claves fuera de la base de datos:** las claves de cifrado están en `App_Data/claves` (configurable con `Seguridad:CarpetaClaves`), no en Supabase. **Respáldalas**: si se pierden, lo cifrado no se puede recuperar. En producción usa una carpeta en un volumen persistente.
- **Archivos validados por contenido:** solo se aceptan JPG, PNG, WEBP o PDF reales (se revisan los bytes, no la extensión).
- Las claves de las pasarelas van en user-secrets o variables de entorno, nunca en `appsettings.json`.

### Modo prueba y pasarelas reales

En desarrollo (`appsettings.Development.json`) tarjeta y cripto usan una **pasarela simulada** que no cobra dinero. Tarjetas de prueba: `4242 4242 4242 4242` (aprobada), `4000 0000 0000 0002` (rechazada), `4000 0000 0000 9995` (sin fondos).

Para activar **Binance Pay** real (requiere cuenta Binance Merchant):

```bash
dotnet user-secrets set --project src/LlamitasStore "Pagos:Cripto:Proveedor" "binancepay"
dotnet user-secrets set --project src/LlamitasStore "Pagos:BinancePay:ApiKey" "<api-key>"
dotnet user-secrets set --project src/LlamitasStore "Pagos:BinancePay:SecretKey" "<secret-key>"
```

Binance necesita llegar al webhook `https://<tu-dominio>/pagos/webhook/binancepay`, así que la tienda debe estar publicada con HTTPS (`Pagos:UrlPublica`). El QR del banco, las instrucciones de pago y la tasa Bs./USDT se configuran en `/admin/configuracion-pagos`.

## 📊 Panel de administración

En `/admin` (menú de usuario → Administración):

- **Resumen de ventas** (solo administrador): ingresos cobrados, pedidos, ticket promedio, monto por cobrar, cobros por método de pago, productos más vendidos y detalle día por día; navegación por día, semana y mes, comparación con el periodo anterior y **exportación a CSV** para Excel. Los días se cortan a la medianoche de Bolivia (`Tienda:ZonaHoraria`).
- **Pagos por revisar** (administrador y vendedor): ver comprobantes, confirmar o rechazar con motivo, y pagos que hay que reembolsar.
- **Configuración de pagos** (solo administrador).

## 💻 Requisitos previos

Antes de ejecutar el proyecto, se necesita:

- .NET SDK 10.
- Un proyecto de Supabase (PostgreSQL).
- Visual Studio Code o Visual Studio.
- Supabase Studio (panel web) para ver y administrar las tablas.

## 🚀 Instalación y ejecución

**1. Clonar el repositorio**

```bash
git clone URL_DEL_REPOSITORIO
```

**2. Ingresar a la carpeta del proyecto**

```bash
cd LlamitasStore-main
```

**3. Restaurar los paquetes**

```bash
dotnet restore
```

**4. Configurar la conexión a la base de datos (Supabase / PostgreSQL)**

La base de datos está en [Supabase](https://supabase.com). En el panel del proyecto, abrir **Connect** y elegir **Method: Session pooler** (la conexión directa `db.<ref>.supabase.co` solo funciona con IPv6). Con esos datos, guardar la cadena con *user-secrets* para que la contraseña nunca quede en el repositorio:

```bash
dotnet user-secrets set --project src/LlamitasStore "ConnectionStrings:DefaultConnection" "Host=aws-2-us-east-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.<ref-del-proyecto>;Password=<contraseña>;SSL Mode=Require"
```

> No escribir la contraseña en `appsettings.json`. En producción, usar la variable de entorno `ConnectionStrings__DefaultConnection`.

**5. Crear las tablas (migraciones)**

```bash
dotnet tool restore
dotnet ef database update --project src/LlamitasStore
```

En desarrollo (`Database:MigrarAlIniciar = true`) la app también aplica las migraciones y carga los datos de demo al iniciar.

**6. Iniciar la aplicación**

```bash
dotnet run --project src/LlamitasStore/LlamitasStore.csproj
```

Una vez iniciada, acceder a la dirección local indicada en la consola.

## 📁 Estructura del proyecto

```text
LlamitasStore/
│
├── src/
│   └── LlamitasStore/
│       ├── Controllers/    # Controladores
│       ├── Models/         # Modelos y entidades
│       ├── Data/           # Contexto y datos
│       ├── Views/          # Vistas de la aplicación
│       ├── wwwroot/        # Archivos estáticos
│       ├── Infraestructura/# Configuraciones y servicios
│       ├── Program.cs      # Punto de entrada
│       └── appsettings.json
│
├── README.md
└── LlamitasStore.sln
```

## 👨‍💻 Objetivo del proyecto

Desarrollar un sistema web que permita gestionar de manera eficiente las operaciones principales de una tienda, aplicando conocimientos de programación, desarrollo web, bases de datos relacionales, consultas SQL y diseño de sistemas.

---

**LlamitasStore** 🦙  
*Organización, control y administración en un solo lugar.*

