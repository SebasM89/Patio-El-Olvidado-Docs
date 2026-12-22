SET NOCOUNT ON;

-- Imágenes en productos existentes (no tocar TESTER-*)
UPDATE Productos SET Imagen = N'/fotos/menu/empanadas.jpg' WHERE Id = 1 AND Nombre = N'Empanada de carne';
UPDATE Productos SET Imagen = N'/fotos/menu/mila-napo.jpg' WHERE Id = 2 AND Nombre = N'Milanesa napolitana';
UPDATE Productos SET Imagen = N'/fotos/menu/picada.jpg' WHERE Id = 5 AND Nombre = N'Tabla de quesos';
UPDATE Productos SET Imagen = N'/fotos/menu/noquis.jpg' WHERE Id = 7 AND Nombre = N'Noquis con tuco';
UPDATE Productos SET Imagen = N'/fotos/menu/flan-casero.jpg' WHERE Id = 9 AND Nombre = N'Flan casero';
UPDATE Productos SET Imagen = N'/fotos/menu/jarra-fernet.webp' WHERE Id = 11 AND Nombre = N'Fernet con cola';
UPDATE Productos SET Imagen = N'/fotos/menu/lata-brahma.jpg' WHERE Id = 12 AND Nombre = N'Cerveza rubia';

INSERT INTO Productos (Nombre, Descripcion, Precio, Categoria, Imagen, Etiquetas, Activo)
SELECT v.Nombre, v.Descripcion, v.Precio, v.Categoria, v.Imagen, v.Etiquetas, 1
FROM (VALUES
    (N'Milanesa a caballo', N'Con papas fritas y huevo frito', 10800.00, N'Platos', N'/fotos/menu/mila-caballo.jpg', N'clasico'),
    (N'Milanesa con pure', N'Con pure casero', 10200.00, N'Platos', N'/fotos/menu/mila-pure.jpg', N'clasico'),
    (N'Asado', N'Parrilla de cortes varios', 17200.00, N'Platos', N'/fotos/menu/asado.jpg', N'parrilla,compartir'),
    (N'Locro', N'Locro tradicional', 9800.00, N'Platos', N'/fotos/menu/locro.jpg', N'clasico'),
    (N'Hamburguesa', N'Hamburguesa completa', 8200.00, N'Platos', N'/fotos/menu/hamburguesa.jpg', N'clasico'),
    (N'Pizza muzzarella', N'Pizza a la piedra', 10800.00, N'Platos', N'/fotos/menu/pizza.jpg', N'clasico'),
    (N'Pizza re loca', N'Especial de la casa', 11200.00, N'Platos', N'/fotos/menu/pizza-re-loca.jpg', N'clasico'),
    (N'Pizza re loca 2 sabores', N'Dos gustos a eleccion', 12800.00, N'Platos', N'/fotos/menu/pizza-re-loca-2.jpg', N'clasico'),
    (N'Pizza re loca 4 sabores', N'Cuatro gustos a eleccion', 14800.00, N'Platos', N'/fotos/menu/pizza-re-loca-4.jpg', N'clasico'),
    (N'Sandwich de milanesa', N'En pan francés', 6800.00, N'Platos', N'/fotos/menu/sandwich-milanesa.jpg', N'clasico'),
    (N'Sandwich de lomo', N'Con tomate y lechuga', 8500.00, N'Platos', N'/fotos/menu/sandwich-lomo.jpg', N'clasico'),
    (N'Budin de pan', N'Casero con dulce', 3200.00, N'Postres', N'/fotos/menu/budin-pan.jpg', N'dulce'),
    (N'Helado', N'Porcion de helado', 4000.00, N'Postres', N'/fotos/menu/helado.jpg', N'dulce'),
    (N'Jarra Gancia', N'Jarra para compartir', 8500.00, N'Bebidas', N'/fotos/menu/jarra-gancia.jpg', N'alcohol'),
    (N'Jarra Sky', N'Jarra para compartir', 8500.00, N'Bebidas', N'/fotos/menu/jarra-sky.jpg', N'alcohol'),
    (N'Brahma', N'Cerveza rubia 1 L', 4800.00, N'Bebidas', N'/fotos/menu/brahma.jpg', N'alcohol'),
    (N'Cerveza Santa Fe', N'Lata o botella', 4200.00, N'Bebidas', N'/fotos/menu/santa-fe.jpg', N'alcohol'),
    (N'Sangria', N'Copa de sangria', 5800.00, N'Bebidas', N'/fotos/menu/sangria.jpg', N'alcohol'),
    (N'Whisky', N'Vaso', 6800.00, N'Bebidas', N'/fotos/menu/whisky.jpg', N'alcohol'),
    (N'Soda', N'Sifon o botella', 2400.00, N'Bebidas', N'/fotos/menu/soda.jpg', N'sin alcohol'),
    (N'Agua mineral 500 ml', N'Botella', 1800.00, N'Bebidas', N'/fotos/menu/agua-500.jpg', N'sin alcohol'),
    (N'Agua mineral 1,5 L', N'Botella', 2600.00, N'Bebidas', N'/fotos/menu/agua-1-5l.jpg', N'sin alcohol'),
    (N'Aquarius limonada 1,5 L', N'Gaseosa sabor limonada', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-limonada.jpg', N'sin alcohol'),
    (N'Aquarius manzana 1,5 L', N'Gaseosa sabor manzana', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-manzana.jpg', N'sin alcohol'),
    (N'Aquarius naranja 1,5 L', N'Gaseosa sabor naranja', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-naranja.jpg', N'sin alcohol'),
    (N'Aquarius pera 1,5 L', N'Gaseosa sabor pera', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-pera.jpg', N'sin alcohol'),
    (N'Aquarius pomelo 1,5 L', N'Gaseosa sabor pomelo', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-pomelo.jpg', N'sin alcohol'),
    (N'Aquarius uva 1,5 L', N'Gaseosa sabor uva', 3400.00, N'Bebidas', N'/fotos/menu/aquarius-uva.jpg', N'sin alcohol'),
    (N'Coca-Cola 1,25 L', N'Gaseosa', 3600.00, N'Bebidas', N'/fotos/menu/coca-1-25.jpg', N'sin alcohol'),
    (N'Coca-Cola 1,5 L', N'Gaseosa', 4000.00, N'Bebidas', N'/fotos/menu/coca-1-5.jpg', N'sin alcohol'),
    (N'Coca-Cola Zero 1,5 L', N'Gaseosa sin azucar', 4000.00, N'Bebidas', N'/fotos/menu/coca-zero-1-5.jpg', N'sin alcohol'),
    (N'Fanta 1,25 L', N'Gaseosa sabor naranja', 3600.00, N'Bebidas', N'/fotos/menu/fanta-1-25.webp', N'sin alcohol'),
    (N'Sprite 1,25 L', N'Gaseosa lima-limon', 3600.00, N'Bebidas', N'/fotos/menu/sprite-1-25.webp', N'sin alcohol'),
    (N'Sprite 1,5 L', N'Gaseosa lima-limon', 4000.00, N'Bebidas', N'/fotos/menu/sprite-1-5.jpg', N'sin alcohol'),
    (N'Vino Estancia Mendoza 750 ml', N'Tinto', 10800.00, N'Bebidas', N'/fotos/menu/vino-estancia-mendoza.jpg', N'alcohol'),
    (N'Vino Estate Malbec 750 ml', N'Malbec', 11800.00, N'Bebidas', N'/fotos/menu/vino-estate-malbec.jpg', N'alcohol'),
    (N'Vino Rutini Malbec 750 ml', N'Malbec premium', 15200.00, N'Bebidas', N'/fotos/menu/vino-rutini-malbec.jpg', N'alcohol'),
    (N'Vino dulce Alma Mora', N'Tinto dulce', 9200.00, N'Bebidas', N'/fotos/menu/vino-alma-mora.jpg', N'alcohol'),
    (N'Vino dulce Santa Julia', N'Tinto dulce', 8800.00, N'Bebidas', N'/fotos/menu/vino-santa-julia.jpg', N'alcohol'),
    (N'Espumante Estancia Mendoza', N'Brut', 10200.00, N'Bebidas', N'/fotos/menu/espumante-estancia-mendoza.jpg', N'alcohol')
) AS v(Nombre, Descripcion, Precio, Categoria, Imagen, Etiquetas)
WHERE NOT EXISTS (SELECT 1 FROM Productos p WHERE p.Nombre = v.Nombre);

SELECT COUNT(*) AS ProductosActivosConFotoMenu FROM Productos WHERE Activo = 1 AND Imagen LIKE N'/fotos/menu/%';
SELECT COUNT(*) AS ProductosActivos FROM Productos WHERE Activo = 1;