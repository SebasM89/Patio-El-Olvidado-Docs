export type BloqueHistoria =
  | { tipo: 'titulo'; texto: string }
  | { tipo: 'imagen'; src: string; alt: string }
  | { tipo: 'parrafo'; texto: string }

/** Marcadores: `# título` e `[img:/ruta|alt]` en líneas propias; párrafos por líneas contiguas. */
export function parseHistoriaTexto(texto: string): BloqueHistoria[] {
  const bloques: BloqueHistoria[] = []
  const lineasParrafo: string[] = []

  const cerrarParrafo = () => {
    if (!lineasParrafo.length) return
    bloques.push({ tipo: 'parrafo', texto: lineasParrafo.join(' ').trim() })
    lineasParrafo.length = 0
  }

  for (const linea of texto.split(/\n/)) {
    const trimmed = linea.trim()
    if (!trimmed) {
      cerrarParrafo()
      continue
    }

    const img = trimmed.match(/^\[img:([^\]|]+)(?:\|([^\]]*))?\]$/)
    if (img) {
      cerrarParrafo()
      bloques.push({ tipo: 'imagen', src: img[1].trim(), alt: (img[2] ?? '').trim() })
      continue
    }

    if (trimmed.startsWith('# ')) {
      cerrarParrafo()
      bloques.push({ tipo: 'titulo', texto: trimmed.slice(2).trim() })
      continue
    }

    lineasParrafo.push(trimmed)
  }

  cerrarParrafo()
  return bloques
}