import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'
import { useAuthStore } from './auth'
import type { PedidoTipo } from '../types/pedido'

export interface CarritoLinea {
  productoId: number
  nombre: string
  precio: number
  cantidad: number
}

interface CarritoPersistido {
  lineas: CarritoLinea[]
  tipo: PedidoTipo
  personas: number
}

const KEY_PREFIX = 'patio.carrito.v1.'

function storageKey(usuarioId: number) {
  return `${KEY_PREFIX}${usuarioId}`
}

function clampPersonas(value: number | null | undefined): number {
  const n = Math.trunc(Number(value))
  if (!Number.isFinite(n) || n < 1) return 2
  if (n > 100) return 100
  return n
}

function sanitizeLineas(raw: unknown): CarritoLinea[] {
  if (!Array.isArray(raw)) return []
  const lineas: CarritoLinea[] = []
  for (const item of raw) {
    if (!item || typeof item !== 'object') continue
    const row = item as Partial<CarritoLinea>
    const productoId = Math.trunc(Number(row.productoId))
    const cantidad = Math.trunc(Number(row.cantidad))
    const precio = Number(row.precio)
    const nombre = typeof row.nombre === 'string' ? row.nombre : ''
    if (!Number.isFinite(productoId) || productoId <= 0) continue
    if (!Number.isFinite(cantidad) || cantidad < 1) continue
    if (!Number.isFinite(precio) || precio < 0) continue
    const existente = lineas.find((l) => l.productoId === productoId)
    if (existente) {
      existente.cantidad += cantidad
      continue
    }
    lineas.push({ productoId, nombre, precio, cantidad })
  }
  return lineas
}

export const useCarritoStore = defineStore('carrito', () => {
  const auth = useAuthStore()
  const lineas = ref<CarritoLinea[]>([])
  const tipo = ref<PedidoTipo>('Local')
  const personas = ref(2)

  const cantidadItems = computed(() => lineas.value.reduce((acc, l) => acc + l.cantidad, 0))
  const subtotal = computed(() =>
    Number(lineas.value.reduce((acc, l) => acc + l.precio * l.cantidad, 0).toFixed(2)),
  )
  const vacio = computed(() => lineas.value.length === 0)

  function usuarioClienteId(): number | null {
    if (auth.rol !== 'Cliente' || !auth.usuario?.id) return null
    return auth.usuario.id
  }

  function persist() {
    const id = usuarioClienteId()
    if (!id) return
    const payload: CarritoPersistido = {
      lineas: lineas.value,
      tipo: tipo.value,
      personas: personas.value,
    }
    sessionStorage.setItem(storageKey(id), JSON.stringify(payload))
  }

  function resetLocal() {
    lineas.value = []
    tipo.value = 'Local'
    personas.value = 2
  }

  function load() {
    const id = usuarioClienteId()
    if (!id) {
      resetLocal()
      return
    }
    const raw = sessionStorage.getItem(storageKey(id))
    if (!raw) {
      resetLocal()
      return
    }
    try {
      const parsed = JSON.parse(raw) as Partial<CarritoPersistido>
      lineas.value = sanitizeLineas(parsed.lineas)
      tipo.value = parsed.tipo === 'ParaLlevar' ? 'ParaLlevar' : 'Local'
      personas.value = clampPersonas(parsed.personas)
    } catch {
      resetLocal()
    }
  }

  function cantidadDe(productoId: number) {
    return lineas.value.find((l) => l.productoId === productoId)?.cantidad ?? 0
  }

  function agregar(producto: { id: number; nombre: string; precio: number; activo: boolean }) {
    if (!usuarioClienteId() || !producto.activo) return
    const existente = lineas.value.find((l) => l.productoId === producto.id)
    if (existente) {
      existente.cantidad += 1
    } else {
      lineas.value.push({
        productoId: producto.id,
        nombre: producto.nombre,
        precio: Number(producto.precio),
        cantidad: 1,
      })
    }
    persist()
  }

  function setCantidad(productoId: number, cantidad: number | null) {
    if (!usuarioClienteId()) return
    const n = Math.trunc(Number(cantidad))
    if (!Number.isFinite(n) || n < 1) return
    const linea = lineas.value.find((l) => l.productoId === productoId)
    if (!linea) return
    linea.cantidad = n
    persist()
  }

  function quitar(productoId: number) {
    if (!usuarioClienteId()) return
    lineas.value = lineas.value.filter((l) => l.productoId !== productoId)
    persist()
  }

  function setTipo(value: PedidoTipo) {
    tipo.value = value === 'ParaLlevar' ? 'ParaLlevar' : 'Local'
    if (tipo.value === 'Local' && (personas.value < 1 || personas.value > 100)) {
      personas.value = 2
    }
    persist()
  }

  function setPersonas(value: number | null) {
    personas.value = clampPersonas(value)
    persist()
  }

  function vaciar() {
    const id = usuarioClienteId()
    resetLocal()
    if (id) sessionStorage.removeItem(storageKey(id))
  }

  function vaciarUsuario(usuarioId: number) {
    sessionStorage.removeItem(storageKey(usuarioId))
    if (auth.usuario?.id === usuarioId) resetLocal()
  }

  watch(
    () => [auth.usuario?.id, auth.rol] as const,
    () => load(),
    { immediate: true },
  )

  return {
    lineas,
    tipo,
    personas,
    cantidadItems,
    subtotal,
    vacio,
    cantidadDe,
    agregar,
    setCantidad,
    quitar,
    setTipo,
    setPersonas,
    vaciar,
    vaciarUsuario,
    load,
  }
})
