-- Semilla canónica de Historia (RF-11): mismo texto que DbSeeder.HistoriaSemilla* y Script-BD-Patio-El-Olvidado.sql.
-- Secciones con # e imágenes [img:/fotos/Patio.jpg|...] servidas desde Patio-El-Olvidado/public/fotos/.
-- Actualiza si sigue placeholder, imágenes decorativas obsoletas o texto con mojibake; no pisa ediciones del Admin.
--
-- Ejecutar siempre con UTF-8:
--   sqlcmd -S (localdb)\mssqllocaldb -d ElOlvidado -f 65001 -i .cursor\scripts\apply-historia-semilla.sql
-- En Windows, preferir apply-historia-semilla.ps1 (SqlClient Unicode) si sqlcmd distorsiona acentos.
SET NOCOUNT ON;

DECLARE @Titulo NVARCHAR(120) = N'Patio El Olvidado — Tradición cordobesa';
DECLARE @Texto NVARCHAR(4000) = N'# Nuestros orígenes

Patio El Olvidado nació con la idea de recuperar la cocina casera argentina en un espacio que invite a quedarse: mesas largas, charla despacito y el aroma del asado o el locro según la estación.

# El patio, corazón del local

El nombre no es casualidad. Rodeado de madera y luces cálidas, el patio concentra lo mejor de las noches cordobesas: buena comida, mates y cerveza bien fría después del trabajo.

[img:/fotos/Patio.jpg|Vista del patio]

[img:/fotos/Patio2.jpg|Mesas bajo las luces]

# Cuando cae la noche

Al anochecer el ambiente cambia: las luces prenden, sube la música baja y el patio se llena de familias, amigos y vecinos que vuelven una y otra vez.

[img:/fotos/Patio-noche.jpg|El patio de noche]

# Cocina de autor, sabor de siempre

Preparamos empanadas, milanesas, pastas, pizzas y platos de parrilla con ingredientes frescos y recetas que pasan de generación en generación. Cada plato busca el equilibrio entre lo tradicional y lo que hoy esperás encontrar en un restaurante de barrio con calidad.

# Te esperamos

Reservá tu mesa, hacé tu pedido desde la carta digital o pasá sin avisar: en Patio El Olvidado siempre hay un lugar para quien quiere comer bien y sentirse en casa.';

IF OBJECT_ID(N'dbo.HistoriaRestaurante', N'U') IS NULL
BEGIN
    RAISERROR('Tabla HistoriaRestaurante no existe.', 16, 1);
    RETURN;
END

UPDATE dbo.HistoriaRestaurante
SET Titulo = @Titulo,
    Texto = @Texto,
    ActualizadoUtc = NULL,
    ActualizadoPorUsuarioId = NULL
WHERE Id = 1
  AND (
    Texto LIKE N'%administrador puede reemplazar este texto%'
    OR CHARINDEX(N'[img:/fotos/Logo-Nombre.jpg', Texto) > 0
    OR CHARINDEX(N'[img:/fotos/fondo-madera-luces.jpg', Texto) > 0
    OR LEN(Texto) < 200
    OR Titulo LIKE N'%Ã%'
    OR Titulo LIKE N'%â€%'
    OR Texto LIKE N'%Ã%'
    OR Texto LIKE N'%â€%'
    OR Texto LIKE N'%naciÃ³%'
  );

IF @@ROWCOUNT = 0
   AND NOT EXISTS (SELECT 1 FROM dbo.HistoriaRestaurante WHERE Id = 1)
BEGIN
    INSERT INTO dbo.HistoriaRestaurante (Id, Titulo, Texto, ActualizadoUtc, ActualizadoPorUsuarioId)
    VALUES (1, @Titulo, @Texto, NULL, NULL);
    PRINT 'Historia insertada (Id = 1).';
END
ELSE IF @@ROWCOUNT > 0
    PRINT 'Historia actualizada desde placeholder o imágenes decorativas.';
ELSE
    PRINT 'Historia Id = 1 ya tenía contenido propio; no se modificó.';