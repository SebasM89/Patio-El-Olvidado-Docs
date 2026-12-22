SET NOCOUNT ON;
-- Precios menú dic 2026 — parrilla de barrio, San Francisco, Córdoba (ARS). No TESTER-*.

UPDATE p SET p.Precio = v.Precio
FROM Productos p
INNER JOIN (VALUES
    (N'Empanada de carne', 2200.00),
    (N'Provoleta', 5200.00),
    (N'Tabla de quesos', 8200.00),
    (N'Milanesa napolitana', 9800.00),
    (N'Milanesa a caballo', 10800.00),
    (N'Milanesa con pure', 10200.00),
    (N'Bife de chorizo', 15800.00),
    (N'Asado', 17200.00),
    (N'Noquis con tuco', 8900.00),
    (N'Ensalada mixta', 6200.00),
    (N'Locro', 9800.00),
    (N'Hamburguesa', 8200.00),
    (N'Pizza muzzarella', 10800.00),
    (N'Pizza re loca', 11200.00),
    (N'Pizza re loca 2 sabores', 12800.00),
    (N'Pizza re loca 4 sabores', 14800.00),
    (N'Sandwich de milanesa', 6800.00),
    (N'Sandwich de lomo', 8500.00),
    (N'Flan casero', 3600.00),
    (N'Budin de pan', 3200.00),
    (N'Helado', 4000.00),
    (N'Agua mineral 500 ml', 1800.00),
    (N'Agua mineral 1,5 L', 2600.00),
    (N'Soda', 2400.00),
    (N'Limonada', 3500.00),
    (N'Cafe', 2200.00),
    (N'Aquarius limonada 1,5 L', 3400.00),
    (N'Aquarius manzana 1,5 L', 3400.00),
    (N'Aquarius naranja 1,5 L', 3400.00),
    (N'Aquarius pera 1,5 L', 3400.00),
    (N'Aquarius pomelo 1,5 L', 3400.00),
    (N'Aquarius uva 1,5 L', 3400.00),
    (N'Coca-Cola 1,25 L', 3600.00),
    (N'Coca-Cola 1,5 L', 4000.00),
    (N'Coca-Cola Zero 1,5 L', 4000.00),
    (N'Fanta 1,25 L', 3600.00),
    (N'Sprite 1,25 L', 3600.00),
    (N'Sprite 1,5 L', 4000.00),
    (N'Cerveza rubia', 4000.00),
    (N'Cerveza Santa Fe', 4200.00),
    (N'Brahma', 4800.00),
    (N'Fernet con cola', 5200.00),
    (N'Sangria', 5800.00),
    (N'Whisky', 6800.00),
    (N'Jarra Gancia', 8500.00),
    (N'Jarra Sky', 8500.00),
    (N'Vino dulce Santa Julia', 8800.00),
    (N'Vino dulce Alma Mora', 9200.00),
    (N'Espumante Estancia Mendoza', 10200.00),
    (N'Vino Estancia Mendoza 750 ml', 10800.00),
    (N'Vino Estate Malbec 750 ml', 11800.00),
    (N'Vino Rutini Malbec 750 ml', 15200.00)
) AS v(Nombre, Precio) ON p.Nombre = v.Nombre
WHERE p.Activo = 1 AND p.Nombre NOT LIKE N'TESTER-%';

SELECT @@ROWCOUNT AS FilasActualizadas;

SELECT Nombre, Precio, Categoria FROM Productos
WHERE Activo = 1 AND Nombre NOT LIKE N'TESTER-%'
ORDER BY Categoria, Precio;