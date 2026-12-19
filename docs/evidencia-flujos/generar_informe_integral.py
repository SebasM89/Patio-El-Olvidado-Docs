"""Informe de la prueba integral del 19/12/2026."""

from pathlib import Path

from fpdf import FPDF
from PIL import Image

ROOT = Path(__file__).resolve().parent
SRC = Path(r"C:\Users\sebam\AppData\Local\Temp\cursor\screenshots")
OUT = ROOT / "Patio-El-Olvidado-prueba-integral.pdf"
CAPTIONS = ROOT / "capturas-integral"

SHOTS = [
    ("rn02-cuenta-bloqueada.png", "RN-02: tras 3 fallos, el login correcto queda bloqueado."),
    ("01-dashboard-admin.png", "Panel del administrador."),
    ("02-menu-alta.png", "Alta de Ensalada integral a $ 4.200."),
    ("03-clientes.png", "Clientes antes del pago de Fideliza4."),
    ("05-pedido-fideliza-sin-descuento.png", "Pedido con 3 visitas: sin descuento."),
    ("06-pago-parcial-completo.png", "Pedido 16 cobrado en dos pagos."),
    ("07-rn05-descuento.png", "RN-05: con 4 visitas, total $ 1.080."),
    ("08-caja.png", "Caja del 19/12/2026: efectivo $ 1.200."),
    ("09-reserva-confirmada.png", "Reserva confirmada en la mesa 1."),
    ("10-rn06-solape.png", "RN-06: la reserva superpuesta fue rechazada."),
    ("11-bug-alta-usuario.png", "BUG-01: el alta de usuario devolvía error interno."),
    ("12-inventario.png", "Harina 000 en alerta."),
    ("13-notificacion-nueva.png", "RN-12: aviso nuevo de stock."),
    ("14-proveedores.png", "Catálogo de proveedores."),
    ("15-promociones.png", "Promoción vencida, visible para el administrador."),
    ("16-historia.png", "Historia editable por el administrador."),
    ("17-reportes.png", "Ventas del rango: 2 pagos, $ 1.200."),
    ("18-dashboard-empleado.png", "Panel del empleado."),
    ("19-fichaje-abierto.png", "Fichaje abierto; después se registró la salida."),
    ("20-dashboard-cliente.png", "Panel del cliente."),
    ("21-promociones-cliente.png", "El cliente no ve la promoción vencida."),
    ("22-mi-historial.png", "Historial propio de Cliente Dev."),
    ("23-usuario-creado.png", "Retest: el alta de usuario ya responde Usuario creado."),
    ("24-rol-promovido.png", "Retest: Prueba Integral quedó con rol Empleado."),
    ("25-panel-promovido.png", "Retest: el usuario promovido entra al panel de empleado."),
]


class Informe(FPDF):
    def footer(self):
        self.set_y(-12)
        self.set_font("Arial", "", 9)
        self.set_text_color(90, 90, 90)
        self.cell(0, 8, f"Patio El Olvidado  ·  prueba integral  ·  {self.page_no()}", align="C")


def write(pdf, text, size=11, style="", height=6):
    pdf.set_x(pdf.l_margin)
    pdf.set_font("Arial", style, size)
    pdf.multi_cell(0, height, text, align="L", new_x="LMARGIN", new_y="NEXT")


def image_size(path, max_w=180, max_h=200):
    with Image.open(path) as img:
        w_px, h_px = img.size
    ratio = h_px / w_px
    width = max_w
    height = width * ratio
    if height > max_h:
        height = max_h
        width = height / ratio
    return width, height


def main():
    CAPTIONS.mkdir(exist_ok=True)
    pdf = Informe(format="A4")
    pdf.set_auto_page_break(auto=True, margin=16)
    pdf.add_font("Arial", "", r"C:\Windows\Fonts\arial.ttf")
    pdf.add_font("Arial", "B", r"C:\Windows\Fonts\arialbd.ttf")

    pdf.add_page()
    write(pdf, "Patio El Olvidado", 22, "B", 12)
    write(pdf, "Prueba integral de los módulos implementados", 14, "", 8)
    pdf.ln(4)
    write(
        pdf,
        "Fecha: 19 de diciembre de 2026.\n"
        "Ambiente: API http://localhost:5186 y front http://localhost:5173, base local ElOlvidado.\n"
        "Recorrido en el navegador con administrador, empleado y cliente.",
    )
    pdf.ln(3)
    write(pdf, "Veredicto final: APROBADO", 13, "B", 8)
    write(
        pdf,
        "La primera pasada quedó RECHAZADA por BUG-01. El DBA y el desarrollador lo corrigieron. "
        "El retest del alta y de la promoción de rol pasó. El resto del flujo ya había cumplido.",
    )
    pdf.ln(3)
    write(pdf, "BUG-01 — alta de usuario", 13, "B", 8)
    write(
        pdf,
        "Dueño: DBA y desarrollador. Severidad: alta. Módulo: Usuarios.\n"
        "Pasos: administrador, Usuarios, Nuevo usuario, Prueba Integral, "
        "prueba.integral@patioelolvidado.local, rol Cliente, Guardar.\n"
        "Esperado: la cuenta queda creada. Obtenido en la primera pasada: «Error interno del servidor.»\n"
        "Causa: la base local tenía IntentosFallidos NOT NULL sin DEFAULT. EF omitía la columna cuando el "
        "valor era 0 y SQL Server insertaba NULL. El alta de Google tenía el mismo riesgo.\n"
        "Corrección: el seeder agrega DF_Usuarios_Intentos DEFAULT (0) en bases existentes. La API envía "
        "IntentosFallidos = 0 y EF ya no omite la columna. El alta de Google también deja el contador en 0.\n"
        "Retest: «Usuario creado.» El usuario 1004 quedó con IntentosFallidos = 0. Luego se promovió a "
        "Empleado y el login mostró el panel de empleado.",
    )
    pdf.ln(3)
    write(pdf, "Casos que cumplieron", 13, "B", 8)
    write(
        pdf,
        "RN-01: sin sesión, /usuarios redirige a login. Productos sin token: 401.\n"
        "RN-02: tres claves incorrectas bloquean el acceso unos 30 segundos.\n"
        "Login local de los tres roles.\n"
        "Menú: alta y filtro. El empleado ve el catálogo sin alta.\n"
        "Pedido 16 sin descuento con 3 visitas. Pago parcial y saldo. Las visitas pasan a 4.\n"
        "RN-05: el pedido siguiente queda en $ 1.080.\n"
        "RN-08: caja y reporte del 19/12 suman $ 1.200.\n"
        "Reserva confirmada. RN-06 rechaza el solape.\n"
        "Inventario: entrada saca de alerta; salida vuelve a alerta y genera aviso RN-12.\n"
        "Empleado: no entra a Usuarios. Fichaje de entrada y salida.\n"
        "Cliente: historia de solo lectura, promoción vencida oculta, historial propio, caja bloqueada.\n"
        "Google: token inválido responde 401. El botón no aparece porque no hay Client ID en este ambiente.",
    )

    for filename, caption in SHOTS:
        dest = CAPTIONS / filename
        src = SRC / filename
        if src.exists():
            dest.write_bytes(src.read_bytes())
        if not dest.exists():
            continue
        width, height = image_size(dest)
        pdf.add_page()
        write(pdf, caption, 11, "B")
        pdf.ln(2)
        pdf.image(str(dest), x=(210 - width) / 2, w=width, h=height)

    pdf.output(str(OUT))
    print(OUT)


if __name__ == "__main__":
    main()
