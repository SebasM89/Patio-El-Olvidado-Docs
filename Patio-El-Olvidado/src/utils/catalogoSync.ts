const CANAL = 'peo-catalogo'
const REV_KEY = 'peo-catalogo-rev'

/** Avisa a otras pestañas que el menú o las promociones cambiaron. */
export function avisarCatalogoCambio() {
  try {
    const canal = new BroadcastChannel(CANAL)
    canal.postMessage({ tipo: 'catalogo' })
    canal.close()
  } catch {
    // BroadcastChannel no está disponible en este entorno.
  }
  try {
    localStorage.setItem(REV_KEY, String(Date.now()))
  } catch {
    // localStorage puede estar bloqueado.
  }
}

/** Recarga cuando otra pestaña activa/desactiva un producto o cambia el catálogo. */
export function escucharCatalogoCambio(onCambio: () => void): () => void {
  let canal: BroadcastChannel | null = null
  try {
    canal = new BroadcastChannel(CANAL)
    canal.onmessage = () => onCambio()
  } catch {
    canal = null
  }

  function onStorage(event: StorageEvent) {
    if (event.key === REV_KEY) onCambio()
  }

  window.addEventListener('storage', onStorage)
  return () => {
    canal?.close()
    window.removeEventListener('storage', onStorage)
  }
}
