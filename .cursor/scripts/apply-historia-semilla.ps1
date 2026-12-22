# Aplica semilla de Historia con SqlClient (Unicode). Uso: .\apply-historia-semilla.ps1
param(
    [string] $Server = '(localdb)\mssqllocaldb',
    [string] $Database = 'ElOlvidado'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8

$cs = "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"

$titulo = 'Patio El Olvidado — Tradición cordobesa'
$texto = @'
# Nuestros orígenes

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

Reservá tu mesa, hacé tu pedido desde la carta digital o pasá sin avisar: en Patio El Olvidado siempre hay un lugar para quien quiere comer bien y sentirse en casa.
'@

Add-Type -AssemblyName System.Data
$conn = New-Object System.Data.SqlClient.SqlConnection $cs
$conn.Open()
try {
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = @'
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
'@
    $pTitulo = $cmd.Parameters.Add('@Titulo', [System.Data.SqlDbType]::NVarChar, 120)
    $pTitulo.Value = $titulo
    $pTexto = $cmd.Parameters.Add('@Texto', [System.Data.SqlDbType]::NVarChar, 4000)
    $pTexto.Value = $texto
    $rows = $cmd.ExecuteNonQuery()
    Write-Host "Filas actualizadas: $rows"

    $verify = $conn.CreateCommand()
    $verify.CommandText = 'SELECT Titulo, UNICODE(SUBSTRING(Titulo, 19, 1)) AS U19 FROM dbo.HistoriaRestaurante WHERE Id = 1'
    $reader = $verify.ExecuteReader()
    if ($reader.Read()) {
        Write-Host ('Titulo: {0}' -f $reader['Titulo'])
        Write-Host ('U19 (guión largo = 8212): {0}' -f $reader['U19'])
    }
    $reader.Close()
}
finally {
    $conn.Close()
}