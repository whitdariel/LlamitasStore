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

