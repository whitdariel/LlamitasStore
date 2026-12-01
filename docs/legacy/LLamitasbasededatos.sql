-- phpMyAdmin SQL Dump
-- version 5.2.3
-- https://www.phpmyadmin.net/
--
-- Servidor: 127.0.0.1:3307
-- Tiempo de generación: 12-11-2026 a las 16:03:19
-- Versión del servidor: 11.4.9-MariaDB
-- Versión de PHP: 8.3.28

SET SQL_MODE = "NO_AUTO_VALUE_ON_ZERO";
START TRANSACTION;
SET time_zone = "+00:00";


/*!40101 SET @OLD_CHARACTER_SET_CLIENT=@@CHARACTER_SET_CLIENT */;
/*!40101 SET @OLD_CHARACTER_SET_RESULTS=@@CHARACTER_SET_RESULTS */;
/*!40101 SET @OLD_COLLATION_CONNECTION=@@COLLATION_CONNECTION */;
/*!40101 SET NAMES utf8mb4 */;

--
-- Base de datos: `llamitasstore`
--
CREATE DATABASE IF NOT EXISTS `llamitasstore` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE `llamitasstore`;
-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `analisis`
--

DROP TABLE IF EXISTS `analisis`;
CREATE TABLE IF NOT EXISTS `analisis` (
  `id_analisis` int(11) NOT NULL AUTO_INCREMENT,
  `id_producto` int(11) NOT NULL,
  `tipo` varchar(50) NOT NULL,
  `fecha` timestamp NULL DEFAULT current_timestamp(),
  `resultado_precio` decimal(10,2) DEFAULT NULL CHECK (`resultado_precio` >= 0),
  PRIMARY KEY (`id_analisis`),
  KEY `id_producto` (`id_producto`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `analisis`
--

INSERT INTO `analisis` (`id_analisis`, `id_producto`, `tipo`, `fecha`, `resultado_precio`) VALUES
(1, 1, 'Margen Competitivo Mercado', '2026-11-12 10:00:00', 390.00),
(2, 2, 'Ajuste Tipo de Cambio DDR5', '2026-11-12 10:05:00', 950.00),
(3, 3, 'Optimización Costo Almacenamiento', '2026-11-12 10:10:00', 470.00),
(4, 4, 'Benchmark Precio NVMe Gen4', '2026-11-12 10:15:00', 540.00),
(5, 5, 'Análisis Competencia Gama Media', '2026-11-12 10:20:00', 2690.00),
(6, 6, 'Precio Calidad-Rendimiento GPU', '2026-11-12 10:25:00', 2390.00),
(7, 7, 'Evaluación Margen Placas AM4', '2026-11-12 10:30:00', 1290.00),
(8, 8, 'Evaluación Margen Placas AM5', '2026-11-12 10:35:00', 1590.00),
(9, 9, 'Cálculo Costo Volumen Importación', '2026-11-12 10:40:00', 850.00),
(10, 10, 'Margen Fuentes Certificadas', '2026-11-12 10:45:00', 530.00),
(11, 11, 'Posicionamiento Audio Gamer', '2026-11-12 10:50:00', 690.00),
(12, 12, 'Análisis Teclados Custom 75%', '2026-11-12 10:55:00', 495.00),
(13, 13, 'Margen Mouse Ultraligero PAW3395', '2026-11-12 11:00:00', 310.00),
(14, 14, 'Precio Rotación Alta Logitech', '2026-11-12 11:05:00', 340.00),
(15, 15, 'Precio Entrada Teclado Mecánico', '2026-11-12 11:10:00', 320.00);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `categoria`
--

DROP TABLE IF EXISTS `categoria`;
CREATE TABLE IF NOT EXISTS `categoria` (
  `id_categoria` int(11) NOT NULL AUTO_INCREMENT,
  `nombre` varchar(50) NOT NULL,
  `descripcion` varchar(150) DEFAULT NULL,
  PRIMARY KEY (`id_categoria`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `categoria`
--

INSERT INTO `categoria` (`id_categoria`, `nombre`, `descripcion`) VALUES
(1, 'Memorias RAM DDR4', 'Módulos de memoria DDR4 para plataformas AM4 e Intel LGA1200/1700'),
(2, 'Memorias RAM DDR5', 'Módulos de memoria de alta frecuencia DDR5 para AM5 e Intel'),
(3, 'Unidades SSD SATA', 'Unidades de estado sólido de 2.5 pulgadas interfaz SATA III'),
(4, 'Unidades SSD NVMe', 'Unidades M.2 PCIe Gen3 y Gen4 de alta velocidad'),
(5, 'Tarjetas Gráficas RTX', 'GPUs NVIDIA GeForce serie RTX con Ray Tracing y DLSS'),
(6, 'Tarjetas Gráficas RX', 'GPUs AMD Radeon serie RX arquitectura RDNA'),
(7, 'Placas Madre', 'Tarjetas madre ATX, Micro-ATX y Mini-ITX para AMD e Intel'),
(8, 'Gabinetes', 'Chasis ATX y Micro-ATX con panel de vidrio templado y alto flujo de aire'),
(9, 'Fuentes de Poder', 'Fuentes certificadas 80 Plus Bronze, Gold y modulares'),
(10, 'Teclados Mecánicos', 'Teclados mecánicos custom y gaming 60%, 75% y TKL'),
(11, 'Mouse Gamer', 'Ratones ópticos ultraligeros y ergonómicos cableados e inalámbricos'),
(12, 'Audífonos Gamer', 'Headsets con sonido envolvente y micrófono desmontable'),
(13, 'Procesadores', 'CPUs de escritorio AMD Ryzen e Intel Core'),
(14, 'Refrigeración PC', 'Disipadores por aire tipo torre y refrigeración líquida AIO'),
(15, 'Mousepads y Accesorios', 'Alfombrillas XXL, cables mallados y soportes de GPU');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `detalle_venta`
--

DROP TABLE IF EXISTS `detalle_venta`;
CREATE TABLE IF NOT EXISTS `detalle_venta` (
  `id_detalle` int(11) NOT NULL AUTO_INCREMENT,
  `id_venta` int(11) NOT NULL,
  `id_producto` int(11) NOT NULL,
  `cantidad` int(11) NOT NULL CHECK (`cantidad` > 0),
  `precio_unitario` decimal(10,2) NOT NULL CHECK (`precio_unitario` >= 0),
  PRIMARY KEY (`id_detalle`),
  KEY `id_venta` (`id_venta`),
  KEY `id_producto` (`id_producto`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Disparadores `detalle_venta`
--
DROP TRIGGER IF EXISTS `trg_restar_stock_venta`;
DELIMITER $$
CREATE TRIGGER `trg_restar_stock_venta` AFTER INSERT ON `detalle_venta` FOR EACH ROW BEGIN
    UPDATE `producto`
    SET stock_actual = stock_actual - NEW.cantidad 
    WHERE id_producto = NEW.id_producto;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `inventario`
--

DROP TABLE IF EXISTS `inventario`;
CREATE TABLE IF NOT EXISTS `inventario` (
  `id_inventario` int(11) NOT NULL AUTO_INCREMENT,
  `id_producto` int(11) NOT NULL,
  `id_proveedor` int(11) NOT NULL,
  `cantidad` int(11) NOT NULL CHECK (`cantidad` > 0),
  `ubicacion` varchar(100) DEFAULT NULL,
  `fecha_ingreso` timestamp NULL DEFAULT current_timestamp(),
  `estado` enum('Completado','En Tránsito','Cancelado') DEFAULT 'Completado',
  PRIMARY KEY (`id_inventario`),
  KEY `id_producto` (`id_producto`),
  KEY `id_proveedor` (`id_proveedor`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Disparadores `inventario`
--
DROP TRIGGER IF EXISTS `trg_sumar_stock_inventario`;
DELIMITER $$
CREATE TRIGGER `trg_sumar_stock_inventario` AFTER INSERT ON `inventario` FOR EACH ROW BEGIN
    IF NEW.estado = 'Completado' THEN
        UPDATE `producto`
        SET stock_actual = stock_actual + NEW.cantidad 
        WHERE id_producto = NEW.id_producto;
    END IF;
END
$$
DELIMITER ;

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `material_precio`
--

DROP TABLE IF EXISTS `material_precio`;
CREATE TABLE IF NOT EXISTS `material_precio` (
  `id_material` int(11) NOT NULL AUTO_INCREMENT,
  `id_producto` int(11) NOT NULL,
  `nombre` varchar(100) NOT NULL,
  `precio` decimal(10,2) NOT NULL CHECK (`precio` >= 0),
  `fecha_actualizacion` timestamp NULL DEFAULT current_timestamp() ON UPDATE current_timestamp(),
  PRIMARY KEY (`id_material`),
  KEY `id_producto` (`id_producto`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `material_precio`
--

INSERT INTO `material_precio` (`id_material`, `id_producto`, `nombre`, `precio`, `fecha_actualizacion`) VALUES
(1, 1, 'Blíster Antiestático y Flete Aéreo RAM', 28.00, '2026-11-12 09:00:00'),
(2, 2, 'Importación y Seguro Módulo DDR5', 55.00, '2026-11-12 09:05:00'),
(3, 3, 'Embalaje Protector y Transporte SSD', 30.00, '2026-11-12 09:10:00'),
(4, 4, 'Disipador Térmico Adhesivo + Flete M.2', 35.00, '2026-11-12 09:15:00'),
(5, 5, 'Flete Asegurado y Póliza Aduanera GPU RTX', 180.00, '2026-11-12 09:20:00'),
(6, 6, 'Flete Asegurado y Póliza Aduanera GPU RX', 160.00, '2026-11-12 09:25:00'),
(7, 7, 'Caja Reforzada y Desaduanización Motherboard', 95.00, '2026-11-12 09:30:00'),
(8, 8, 'Flete Internacional Placa AM5', 110.00, '2026-11-12 09:35:00'),
(9, 9, 'Transporte Volumétrico Chasis Vidrio Templado', 120.00, '2026-11-12 09:40:00'),
(10, 10, 'Cable Power Certificado US/BO + Flete', 45.00, '2026-11-12 09:45:00'),
(11, 11, 'Importación Directa Audio HyperX', 48.00, '2026-11-12 09:50:00'),
(12, 12, 'Flete Aéreo y Switches Repuesto Ajazz', 38.00, '2026-11-12 09:55:00'),
(13, 13, 'Skates PTFE Extra y Flete Mouse', 22.00, '2026-11-12 10:00:00'),
(14, 14, 'Pila AA Alcalina + Importación Logitech', 25.00, '2026-11-12 10:05:00'),
(15, 15, 'Keycaps Adicionales + Flete Redragon', 26.00, '2026-11-12 10:10:00');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `modulo`
--

DROP TABLE IF EXISTS `modulo`;
CREATE TABLE IF NOT EXISTS `modulo` (
  `id_modulo` int(11) NOT NULL AUTO_INCREMENT,
  `nombre` varchar(50) NOT NULL,
  `descripcion` varchar(150) DEFAULT NULL,
  `id_categoria` int(11) NOT NULL,
  PRIMARY KEY (`id_modulo`),
  KEY `id_categoria` (`id_categoria`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `modulo`
--

INSERT INTO `modulo` (`id_modulo`, `nombre`, `descripcion`, `id_categoria`) VALUES
(1, 'Gestión de Memorias DDR4', 'Control de catálogo y precios de RAM DDR4', 1),
(2, 'Gestión de Memorias DDR5', 'Control de catálogo y precios de RAM DDR5', 2),
(3, 'Almacenamiento SATA', 'Administración de unidades SSD 2.5 pulgadas', 3),
(4, 'Almacenamiento NVMe', 'Administración de unidades M.2 PCIe', 4),
(5, 'Catálogo NVIDIA RTX', 'Gestión de tarjetas gráficas GeForce RTX', 5),
(6, 'Catálogo AMD Radeon RX', 'Gestión de tarjetas gráficas Radeon RX', 6),
(7, 'Gestión de Motherboards', 'Compatibilidad y stock de placas madre', 7),
(8, 'Gestión de Gabinetes', 'Control de dimensiones y stock de chasis', 8),
(9, 'Gestión de Fuentes PSU', 'Control de certificación y wattaje de fuentes', 9),
(10, 'Periféricos - Teclados', 'Gestión de teclados mecánicos HyperX, Ajazz y Redragon', 10),
(11, 'Periféricos - Mouse', 'Gestión de ratones Logitech, Attack Shark y HyperX', 11),
(12, 'Periféricos - Audio', 'Gestión de headsets HyperX y Logitech', 12),
(13, 'Gestión de Procesadores', 'Control de stock de CPUs AMD e Intel', 13),
(14, 'Gestión de Refrigeración', 'Control de coolers de aire y líquida', 14),
(15, 'Accesorios y Varios', 'Gestión de accesorios de escritorio y setup', 15);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `permiso`
--

DROP TABLE IF EXISTS `permiso`;
CREATE TABLE IF NOT EXISTS `permiso` (
  `id_permiso` int(11) NOT NULL AUTO_INCREMENT,
  `id_rol` int(11) NOT NULL,
  `id_modulo` int(11) NOT NULL,
  `puede_leer` tinyint(1) DEFAULT 0,
  `puede_crear` tinyint(1) DEFAULT 0,
  `puede_editar` tinyint(1) DEFAULT 0,
  `puede_eliminar` tinyint(1) DEFAULT 0,
  PRIMARY KEY (`id_permiso`),
  UNIQUE KEY `id_rol` (`id_rol`,`id_modulo`),
  KEY `id_modulo` (`id_modulo`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `permiso`
--

INSERT INTO `permiso` (`id_permiso`, `id_rol`, `id_modulo`, `puede_leer`, `puede_crear`, `puede_editar`, `puede_eliminar`) VALUES
(1, 1, 1, 1, 1, 1, 1),
(2, 1, 5, 1, 1, 1, 1),
(3, 1, 6, 1, 1, 1, 1),
(4, 2, 1, 1, 0, 0, 0),
(5, 2, 5, 1, 0, 0, 0),
(6, 2, 10, 1, 0, 0, 0),
(7, 2, 11, 1, 0, 0, 0),
(8, 3, 3, 1, 1, 1, 0),
(9, 3, 4, 1, 1, 1, 0),
(10, 3, 8, 1, 1, 1, 0),
(11, 4, 7, 1, 1, 1, 0),
(12, 4, 9, 1, 1, 1, 0),
(13, 5, 2, 1, 0, 1, 0),
(14, 6, 12, 1, 1, 1, 0),
(15, 9, 13, 1, 0, 0, 0);

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `producto`
--

DROP TABLE IF EXISTS `producto`;
CREATE TABLE IF NOT EXISTS `producto` (
  `id_producto` int(11) NOT NULL AUTO_INCREMENT,
  `id_categoria` int(11) NOT NULL,
  `nombre` varchar(100) NOT NULL,
  `marca` varchar(50) DEFAULT NULL,
  `modelo` varchar(50) DEFAULT NULL,
  `descripcion` varchar(200) DEFAULT NULL,
  `precio_compra` decimal(10,2) NOT NULL CHECK (`precio_compra` >= 0),
  `precio_venta` decimal(10,2) NOT NULL CHECK (`precio_venta` >= 0),
  `stock_actual` int(11) DEFAULT 0 CHECK (`stock_actual` >= 0),
  `estado` enum('Activo','Inactivo','Descontinuado') DEFAULT 'Activo',
  PRIMARY KEY (`id_producto`),
  KEY `id_categoria` (`id_categoria`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `producto`
--

INSERT INTO `producto` (`id_producto`, `id_categoria`, `nombre`, `marca`, `modelo`, `descripcion`, `precio_compra`, `precio_venta`, `stock_actual`, `estado`) VALUES
(1, 1, 'Memoria RAM Corsair Vengeance LPX 16GB (2x8GB) DDR4 3200MHz', 'Corsair', 'CMK16GX4M2B3200C16', 'Kit Dual Channel DDR4 3200MHz CL16 disipador aluminio bajo perfil negro', 310.00, 390.00, 15, 'Activo'),
(2, 2, 'Memoria RAM Kingston FURY Beast 32GB (2x16GB) DDR5 6000MHz', 'Kingston', 'KF560C36BBEK2-32', 'Kit DDR5 6000MT/s CL36 compatible con perfiles AMD EXPO e Intel XMP 3.0', 780.00, 950.00, 15, 'Activo'),
(3, 3, 'SSD Crucial BX500 1TB 2.5" SATA III', 'Crucial', 'CT1000BX500SSD1', 'Unidad SSD 2.5 pulgadas interfaz SATA 6Gb/s lectura hasta 540MB/s', 380.00, 470.00, 15, 'Activo'),
(4, 4, 'SSD NVMe Kingston NV3 1TB M.2 2280 PCIe 4.0', 'Kingston', 'SNV3S/1000G', 'Unidad M.2 2280 PCIe 4.0 x4 NVMe velocidad lectura hasta 6000MB/s', 430.00, 540.00, 15, 'Activo'),
(5, 5, 'Tarjeta Gráfica MSI GeForce RTX 4060 Ventus 2X Black 8GB OC', 'MSI', 'RTX 4060 VENTUS 2X 8G', 'GPU NVIDIA Ada Lovelace 8GB GDDR6 DLSS 3.5 doble ventilador TORX 4.0', 2250.00, 2690.00, 15, 'Activo'),
(6, 6, 'Tarjeta Gráfica Sapphire Pulse AMD Radeon RX 7600 8GB GDDR6', 'Sapphire', '11324-01-20G', 'GPU AMD RDNA 3 8GB GDDR6 128-bit refrigeración Dual-X HDMI/3xDP', 1980.00, 2390.00, 15, 'Activo'),
(7, 7, 'Placa Madre ASUS TUF GAMING B550-PLUS WIFI II', 'ASUS', 'B550-PLUS WIFI II', 'Motherboard ATX socket AM4 chipset B550 DDR4 PCIe 4.0 WiFi 6 y LAN 2.5Gb', 1050.00, 1290.00, 15, 'Activo'),
(8, 7, 'Placa Madre MSI B650 GAMING PLUS WIFI', 'MSI', 'B650 GAMING PLUS WIFI', 'Motherboard ATX socket AM5 chipset B650 soporta Ryzen 7000/8000/9000 DDR5', 1320.00, 1590.00, 15, 'Activo'),
(9, 8, 'Gabinete Corsair 4000D Airflow Mid-Tower ATX', 'Corsair', 'CC-9011200-WW', 'Chasis ATX panel frontal mallado alto flujo de aire vidrio templado negro', 680.00, 850.00, 15, 'Activo'),
(10, 9, 'Fuente de Poder MSI MAG A650BN 650W 80 Plus Bronze', 'MSI', 'MAG A650BN', 'Fuente 650W certificación 80 Plus Bronze ventilador 120mm protecciones OCP/OVP', 420.00, 530.00, 15, 'Activo'),
(11, 12, 'Audífonos Gamer HyperX Cloud III Cableados', 'HyperX', '727A8AA', 'Headset drivers 53mm DTS Headphone:X micrófono 10mm USB-C/USB-A/3.5mm', 560.00, 690.00, 15, 'Activo'),
(12, 10, 'Teclado Mecánico Ajazz AK820 Pro 75% Gasket', 'Ajazz', 'AK820 PRO', 'Teclado 75% trimodo Bluetooth/2.4GHz/USB-C pantalla TFT hot-swap switches Flying Fish', 390.00, 495.00, 15, 'Activo'),
(13, 11, 'Mouse Gamer Inalámbrico Attack Shark X3 PAW3395', 'Attack Shark', 'X3', 'Mouse ultraligero 49g sensor PixArt PAW3395 26000 DPI trimodo 2.4G/BT/USB-C', 230.00, 310.00, 15, 'Activo'),
(14, 11, 'Mouse Inalámbrico Logitech G305 Lightspeed', 'Logitech', '910-005281', 'Mouse gamer inalámbrico sensor HERO 12000 DPI respuesta 1ms color negro', 260.00, 340.00, 15, 'Activo'),
(15, 10, 'Teclado Mecánico Redragon Kumara K552 RGB', 'Redragon', 'K552RGB-1', 'Teclado compacto TKL sin pad numérico switches Outemu Red retroiluminación RGB', 240.00, 320.00, 15, 'Activo');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `proveedor`
--

DROP TABLE IF EXISTS `proveedor`;
CREATE TABLE IF NOT EXISTS `proveedor` (
  `id_proveedor` int(11) NOT NULL AUTO_INCREMENT,
  `nombre` varchar(100) NOT NULL,
  `telefono` varchar(20) DEFAULT NULL,
  `direccion` varchar(150) DEFAULT NULL,
  `email` varchar(100) DEFAULT NULL,
  PRIMARY KEY (`id_proveedor`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `proveedor`
--

INSERT INTO `proveedor` (`id_proveedor`, `nombre`, `telefono`, `direccion`, `email`) VALUES
(1, 'Ingram Micro Bolivia S.A.', '22445501', 'Av. Arce #2631, Edif. Multicine Piso 8, La Paz', 'ventas@ingrammicro-bo.com'),
(2, 'Intcomex Distribuidora Tech', '22445502', 'Av. Ballivián Calle 15 Calacoto, La Paz', 'pedidos@intcomex-tech.com'),
(3, 'DMC Mayorista de Cómputo', '33445503', 'Av. Cristo Redentor Km 3, Santa Cruz', 'contacto@dmcmayorista.com'),
(4, 'Nexus Hardware Importaciones', '22445504', 'Calle Comercio #1045, Zona Central, La Paz', 'importaciones@nexushw.com'),
(5, 'Andes Gaming Supply', '44445505', 'Av. América #450, Cochabamba', 'compras@andesgaming.com'),
(6, 'CompuCenter Mayorista', '22445506', 'Av. 16 de Julio #1490, El Prado, La Paz', 'distribucion@compucenter.com'),
(7, 'TechGlobal LATAM', '33445507', 'Parque Industrial PI-14, Santa Cruz', 'ventas@techgloballatam.com'),
(8, 'Periféricos del Sur S.R.L.', '22445508', 'Av. Montenegro #812, San Miguel, La Paz', 'info@perifericosdelsur.com'),
(9, 'Altiplano PC Components', '22825509', 'Av. 6 de Marzo #320, El Alto', 'pedidos@altiplanopc.com'),
(10, 'Silicon Valley Imports', '33445510', 'Av. Banzer 4to Anillo, Santa Cruz', 'ventas@svimports.com'),
(11, 'HyperGaming Distribuciones', '44445511', 'Av. Heroínas #610, Cochabamba', 'canal@hypergamingdist.com'),
(12, 'MegaByte Mayorista Tech', '22445512', 'Calle Potosí #1120, La Paz', 'soporte@megabytemayorista.com'),
(13, 'RedDragon & Gear LATAM', '33445513', 'Equipetrol Norte Calle 8, Santa Cruz', 'b2b@gearlatam.com'),
(14, 'Corsair & Kingston Partner BO', '22445514', 'Av. Hernando Siles #5200, Obrajes, La Paz', 'partners@ckbolivia.com'),
(15, 'GPU Directo Importadora', '33445515', 'Av. San Martín #230, Santa Cruz', 'cotizaciones@gpudirecto.com');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `rol`
--

DROP TABLE IF EXISTS `rol`;
CREATE TABLE IF NOT EXISTS `rol` (
  `id_rol` int(11) NOT NULL AUTO_INCREMENT,
  `nombre` varchar(50) NOT NULL,
  `descripcion` varchar(150) DEFAULT NULL,
  PRIMARY KEY (`id_rol`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `rol`
--

INSERT INTO `rol` (`id_rol`, `nombre`, `descripcion`) VALUES
(1, 'Administrador', 'Control total del sistema'),
(2, 'Vendedor', 'Control de ventas y pagos'),
(3, 'Almacenero', 'Gestión de ingresos, stock y ubicaciones en inventario'),
(4, 'Gerente de Compras', 'Gestión de proveedores y órdenes de reposición'),
(5, 'Soporte Técnico', 'Revisión de garantías, ensamblaje y compatibilidad'),
(6, 'Analista de Precios', 'Evaluación de costos de materiales y márgenes de venta'),
(7, 'Cajero', 'Registro de cobros y emisión de comprobantes'),
(8, 'Supervisor de Tienda', 'Supervisión operativa de ventas y personal'),
(9, 'Auditor', 'Consulta y verificación de movimientos e inventario'),
(10, 'Encargado de Garantías', 'Gestión de devoluciones y RMA con proveedores'),
(11, 'Especialista Hardware', 'Asesoría técnica en armado de PCs y periféricos'),
(12, 'Marketing y Catálogo', 'Actualización de descripciones y estado de productos'),
(13, 'Recepcionista', 'Recepción de mercadería y control de envíos'),
(14, 'Asistente Administrativo', 'Apoyo en reportes de ventas y facturación'),
(15, 'Invitado', 'Acceso de solo lectura a catálogo básico');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `usuario`
--

DROP TABLE IF EXISTS `usuario`;
CREATE TABLE IF NOT EXISTS `usuario` (
  `id_usuario` int(11) NOT NULL AUTO_INCREMENT,
  `nombre` varchar(50) NOT NULL,
  `apellido` varchar(50) NOT NULL,
  `correo` varchar(100) NOT NULL,
  `contrasena` varchar(255) NOT NULL,
  `telefono` varchar(20) DEFAULT NULL,
  `id_rol` int(11) NOT NULL,
  `estado` enum('Activo','Inactivo','Suspendido') DEFAULT 'Activo',
  `fecha_creacion` timestamp NULL DEFAULT current_timestamp(),
  PRIMARY KEY (`id_usuario`),
  UNIQUE KEY `correo` (`correo`),
  KEY `id_rol` (`id_rol`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `usuario`
--

INSERT INTO `usuario` (`id_usuario`, `nombre`, `apellido`, `correo`, `contrasena`, `telefono`, `id_rol`, `estado`, `fecha_creacion`) VALUES
(1, 'Admin', 'General', 'admin@sistema.com', '$2y$10$EjemploDeHashSuperSeguro1234567890', '70000000', 1, 'Activo', '2026-11-11 18:22:44'),
(2, 'Carlos', 'Mendoza', 'cmendoza@llamitasstore.com', '$2y$10$HashEjemploCarlosMendoza002', '71234501', 2, 'Activo', '2026-11-11 18:30:00'),
(3, 'Valeria', 'Quispe', 'vquispe@llamitasstore.com', '$2y$10$HashEjemploValeriaQuispe003', '72345602', 2, 'Activo', '2026-11-11 18:35:00'),
(4, 'Diego', 'Fernández', 'dfernandez@llamitasstore.com', '$2y$10$HashEjemploDiegoFernandez04', '73456703', 3, 'Activo', '2026-11-11 18:40:00'),
(5, 'Camila', 'Rojas', 'crojas@llamitasstore.com', '$2y$10$HashEjemploCamilaRojas00005', '74567804', 4, 'Activo', '2026-11-11 18:45:00'),
(6, 'Javier', 'Mamani', 'jmamani@llamitasstore.com', '$2y$10$HashEjemploJavierMamani0006', '75678905', 5, 'Activo', '2026-11-11 18:50:00'),
(7, 'Sofía', 'Vargas', 'svargas@llamitasstore.com', '$2y$10$HashEjemploSofiaVargas00007', '76789006', 6, 'Activo', '2026-11-11 18:55:00'),
(8, 'Andrés', 'Torrico', 'atorrico@llamitasstore.com', '$2y$10$HashEjemploAndresTorrico008', '77890107', 7, 'Activo', '2026-11-11 19:00:00'),
(9, 'Lucía', 'Paredes', 'lparedes@llamitasstore.com', '$2y$10$HashEjemploLuciaParedes0009', '68901208', 8, 'Activo', '2026-11-11 19:05:00'),
(10, 'Mateo', 'Salazar', 'msalazar@llamitasstore.com', '$2y$10$HashEjemploMateoSalazar0010', '69012309', 9, 'Activo', '2026-11-11 19:10:00'),
(11, 'Natalia', 'Chávez', 'nchavez@llamitasstore.com', '$2y$10$HashEjemploNataliaChavez011', '70123410', 10, 'Activo', '2026-11-11 19:15:00'),
(12, 'Sebastián', 'Gutiérrez', 'sgutierrez@llamitasstore.com', '$2y$10$HashEjemploSebastianGut12', '71234911', 11, 'Activo', '2026-11-11 19:20:00'),
(13, 'Mariana', 'Flores', 'mflores@llamitasstore.com', '$2y$10$HashEjemploMarianaFlores013', '72345812', 12, 'Activo', '2026-11-11 19:25:00'),
(14, 'Rodrigo', 'Aguilar', 'raguilar@llamitasstore.com', '$2y$10$HashEjemploRodrigoAguilar14', '73456113', 13, 'Inactivo', '2026-11-11 19:30:00'),
(15, 'Paola', 'Céspedes', 'pcespedes@llamitasstore.com', '$2y$10$HashEjemploPaolaCespedes015', '74567214', 14, 'Suspendido', '2026-11-11 19:35:00');

-- --------------------------------------------------------

--
-- Estructura de tabla para la tabla `venta`
--

DROP TABLE IF EXISTS `venta`;
CREATE TABLE IF NOT EXISTS `venta` (
  `id_venta` int(11) NOT NULL AUTO_INCREMENT,
  `id_usuario` int(11) NOT NULL,
  `fecha` timestamp NULL DEFAULT current_timestamp(),
  `total` decimal(10,2) NOT NULL CHECK (`total` >= 0),
  `metodo_pago` enum('Efectivo','Tarjeta','Transferencia','Otro') NOT NULL,
  `estado` enum('Completada','Pendiente','Cancelada') DEFAULT 'Completada',
  PRIMARY KEY (`id_venta`),
  KEY `id_usuario` (`id_usuario`)
) ENGINE=InnoDB AUTO_INCREMENT=16 DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

--
-- Volcado de datos para la tabla `venta`
--

INSERT INTO `venta` (`id_venta`, `id_usuario`, `fecha`, `total`, `metodo_pago`, `estado`) VALUES
(1, 2, '2026-11-12 11:15:00', 780.00, 'Efectivo', 'Completada'),
(2, 2, '2026-11-12 11:30:00', 950.00, 'Transferencia', 'Completada'),
(3, 3, '2026-11-12 11:45:00', 940.00, 'Tarjeta', 'Completada'),
(4, 3, '2026-11-12 12:00:00', 540.00, 'Efectivo', 'Completada'),
(5, 2, '2026-11-12 12:20:00', 2690.00, 'Transferencia', 'Completada'),
(6, 3, '2026-11-12 12:40:00', 2390.00, 'Tarjeta', 'Completada'),
(7, 2, '2026-11-12 13:00:00', 1290.00, 'Efectivo', 'Completada'),
(8, 3, '2026-11-12 13:15:00', 1590.00, 'Transferencia', 'Completada'),
(9, 2, '2026-11-12 13:30:00', 850.00, 'Efectivo', 'Completada'),
(10, 3, '2026-11-12 13:50:00', 1060.00, 'Tarjeta', 'Completada'),
(11, 2, '2026-11-12 14:10:00', 690.00, 'Transferencia', 'Completada'),
(12, 3, '2026-11-12 14:25:00', 495.00, 'Efectivo', 'Completada'),
(13, 2, '2026-11-12 14:40:00', 620.00, 'Transferencia', 'Pendiente'),
(14, 3, '2026-11-12 15:00:00', 340.00, 'Efectivo', 'Completada'),
(15, 2, '2026-11-12 15:20:00', 640.00, 'Tarjeta', 'Completada');

-- --------------------------------------------------------

--
-- Volcado de datos para `inventario` y `detalle_venta` (después de `producto` para respetar triggers de stock)
--

INSERT INTO `inventario` (`id_inventario`, `id_producto`, `id_proveedor`, `cantidad`, `ubicacion`, `fecha_ingreso`, `estado`) VALUES
(1, 1, 14, 10, 'Estante A1 - Memorias', '2026-11-11 08:00:00', 'Completado'),
(2, 2, 14, 8, 'Estante A2 - Memorias DDR5', '2026-11-11 08:15:00', 'Completado'),
(3, 3, 1, 12, 'Estante B1 - Almacenamiento', '2026-11-11 08:30:00', 'Completado'),
(4, 4, 2, 15, 'Estante B2 - Unidades M.2', '2026-11-11 08:45:00', 'Completado'),
(5, 5, 15, 6, 'Bóveda Seguridad C1 - GPUs', '2026-11-11 09:00:00', 'Completado'),
(6, 6, 15, 6, 'Bóveda Seguridad C2 - GPUs', '2026-11-11 09:15:00', 'Completado'),
(7, 7, 3, 7, 'Estante D1 - Motherboards', '2026-11-11 09:30:00', 'Completado'),
(8, 8, 4, 5, 'Estante D2 - Motherboards AM5', '2026-11-11 09:45:00', 'Completado'),
(9, 9, 6, 8, 'Zona Voluminosos E1 - Gabinetes', '2026-11-11 10:00:00', 'Completado'),
(10, 10, 7, 10, 'Estante F1 - Fuentes PSU', '2026-11-11 10:15:00', 'Completado'),
(11, 11, 11, 9, 'Vitrina G1 - Audio Gamer', '2026-11-11 10:30:00', 'Completado'),
(12, 12, 8, 10, 'Vitrina G2 - Teclados', '2026-11-11 10:45:00', 'Completado'),
(13, 13, 8, 12, 'Vitrina G3 - Mouse', '2026-11-11 11:00:00', 'En Tránsito'),
(14, 14, 2, 14, 'Vitrina G3 - Mouse', '2026-11-11 11:15:00', 'Completado'),
(15, 15, 13, 10, 'Vitrina G2 - Teclados', '2026-11-11 11:30:00', 'Cancelado');

INSERT INTO `detalle_venta` (`id_detalle`, `id_venta`, `id_producto`, `cantidad`, `precio_unitario`) VALUES
(1, 1, 1, 2, 390.00),
(2, 2, 2, 1, 950.00),
(3, 3, 3, 2, 470.00),
(4, 4, 4, 1, 540.00),
(5, 5, 5, 1, 2690.00),
(6, 6, 6, 1, 2390.00),
(7, 7, 7, 1, 1290.00),
(8, 8, 8, 1, 1590.00),
(9, 9, 9, 1, 850.00),
(10, 10, 10, 2, 530.00),
(11, 11, 11, 1, 690.00),
(12, 12, 12, 1, 495.00),
(13, 13, 13, 2, 310.00),
(14, 14, 14, 1, 340.00),
(15, 15, 15, 2, 320.00);

--
-- Restricciones para tablas volcadas
--

--
-- Filtros para la tabla `analisis`
--
ALTER TABLE `analisis`
  ADD CONSTRAINT `analisis_ibfk_1` FOREIGN KEY (`id_producto`) REFERENCES `producto` (`id_producto`) ON DELETE CASCADE;

--
-- Filtros para la tabla `detalle_venta`
--
ALTER TABLE `detalle_venta`
  ADD CONSTRAINT `detalle_venta_ibfk_1` FOREIGN KEY (`id_venta`) REFERENCES `venta` (`id_venta`) ON DELETE CASCADE,
  ADD CONSTRAINT `detalle_venta_ibfk_2` FOREIGN KEY (`id_producto`) REFERENCES `producto` (`id_producto`);

--
-- Filtros para la tabla `inventario`
--
ALTER TABLE `inventario`
  ADD CONSTRAINT `inventario_ibfk_1` FOREIGN KEY (`id_producto`) REFERENCES `producto` (`id_producto`),
  ADD CONSTRAINT `inventario_ibfk_2` FOREIGN KEY (`id_proveedor`) REFERENCES `proveedor` (`id_proveedor`);

--
-- Filtros para la tabla `material_precio`
--
ALTER TABLE `material_precio`
  ADD CONSTRAINT `material_precio_ibfk_1` FOREIGN KEY (`id_producto`) REFERENCES `producto` (`id_producto`) ON DELETE CASCADE;

--
-- Filtros para la tabla `modulo`
--
ALTER TABLE `modulo`
  ADD CONSTRAINT `modulo_ibfk_1` FOREIGN KEY (`id_categoria`) REFERENCES `categoria` (`id_categoria`) ON UPDATE CASCADE;

--
-- Filtros para la tabla `permiso`
--
ALTER TABLE `permiso`
  ADD CONSTRAINT `permiso_ibfk_1` FOREIGN KEY (`id_rol`) REFERENCES `rol` (`id_rol`) ON DELETE CASCADE,
  ADD CONSTRAINT `permiso_ibfk_2` FOREIGN KEY (`id_modulo`) REFERENCES `modulo` (`id_modulo`) ON DELETE CASCADE;

--
-- Filtros para la tabla `producto`
--
ALTER TABLE `producto`
  ADD CONSTRAINT `producto_ibfk_1` FOREIGN KEY (`id_categoria`) REFERENCES `categoria` (`id_categoria`);

--
-- Filtros para la tabla `usuario`
--
ALTER TABLE `usuario`
  ADD CONSTRAINT `usuario_ibfk_1` FOREIGN KEY (`id_rol`) REFERENCES `rol` (`id_rol`) ON UPDATE CASCADE;

--
-- Filtros para la tabla `venta`
--
ALTER TABLE `venta`
  ADD CONSTRAINT `venta_ibfk_1` FOREIGN KEY (`id_usuario`) REFERENCES `usuario` (`id_usuario`);
COMMIT;

/*!40101 SET CHARACTER_SET_CLIENT=@OLD_CHARACTER_SET_CLIENT */;
/*!40101 SET CHARACTER_SET_RESULTS=@OLD_CHARACTER_SET_RESULTS */;
/*!40101 SET COLLATION_CONNECTION=@OLD_COLLATION_CONNECTION */;
