<script setup lang="ts">
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '../stores/auth'
import { useCarritoStore } from '../stores/carrito'
import { pedidoService } from '../services/pedidoService'
import type { Pedido, PedidoTipo } from '../types/pedido'
import Button from 'primevue/button'
import InputNumber from 'primevue/inputnumber'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import Select from 'primevue/select'
import PagoClienteDialog from './PagoClienteDialog.vue'

const auth = useAuthStore()
const carrito = useCarritoStore()
const router = useRouter()
const esCliente = computed(() => auth.rol === 'Cliente')

const carritoVisible = ref(false)
const carritoBusy = ref(false)
const error = ref<string | null>(null)
const pagoVisible = ref(false)
const pagoPedido = ref<Pedido | null>(null)
const pagoCompletado = ref(false)
const tipoOptions = [
  { label: 'Local', value: 'Local' as PedidoTipo },
  { label: 'Para llevar', value: 'ParaLlevar' as PedidoTipo },
]

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function apiError(e: unknown, fallback: string) {
  return (
    (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
  )
}

function abrir() {
  error.value = null
  carritoVisible.value = true
}

function buildPedidoPayload() {
  if (carrito.vacio) {
    error.value = 'Agregá al menos un producto al carrito.'
    return null
  }
  if (carrito.tipo === 'Local') {
    if (carrito.personas < 1 || carrito.personas > 100) {
      error.value = 'Personas debe estar entre 1 y 100.'
      return null
    }
    return {
      tipo: carrito.tipo,
      personas: carrito.personas,
      detalles: carrito.lineas.map((l) => ({ productoId: l.productoId, cantidad: l.cantidad })),
    }
  }
  return {
    tipo: carrito.tipo,
    detalles: carrito.lineas.map((l) => ({ productoId: l.productoId, cantidad: l.cantidad })),
  }
}

async function confirmarCarrito() {
  if (!esCliente.value) return
  const payload = buildPedidoPayload()
  if (!payload) return
  carritoBusy.value = true
  error.value = null
  try {
    await pedidoService.create(payload)
    carrito.vaciar()
    carritoVisible.value = false
    await router.push({ path: '/pedidos', query: { aviso: 'confirmado' } })
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo confirmar el pedido.')
  } finally {
    carritoBusy.value = false
  }
}

async function pagarCarrito() {
  if (!esCliente.value) return
  const payload = buildPedidoPayload()
  if (!payload) return
  carritoBusy.value = true
  error.value = null
  try {
    const { data: pedido } = await pedidoService.create(payload)
    carrito.vaciar()
    carritoVisible.value = false
    pagoPedido.value = pedido
    pagoCompletado.value = false
    pagoVisible.value = true
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo crear el pedido.')
  } finally {
    carritoBusy.value = false
  }
}

async function onPagoCompleto() {
  pagoCompletado.value = true
  pagoPedido.value = null
  await router.push({ path: '/pedidos', query: { aviso: 'cobrado' } })
}

function onPagoVisible(visible: boolean) {
  pagoVisible.value = visible
  if (visible) return
  if (pagoCompletado.value) {
    pagoPedido.value = null
    return
  }
  if (pagoPedido.value) {
    pagoPedido.value = null
    void router.push('/pedidos')
  }
}
</script>

<template>
  <template v-if="esCliente">
    <button
      type="button"
      class="carrito-btn"
      aria-label="Abrir carrito"
      @click="abrir"
    >
      <i class="pi pi-shopping-cart" />
      <span v-if="carrito.cantidadItems" class="carrito-badge">{{ carrito.cantidadItems }}</span>
    </button>

    <Dialog
      v-model:visible="carritoVisible"
      header="Carrito"
      modal
      class="carrito-dialog"
      :style="{ width: 'min(560px, 95vw)' }"
    >
      <div class="carrito-panel">
        <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
        <p v-if="carrito.vacio" class="hint">El carrito está vacío.</p>
        <ul v-else class="carrito-lineas">
          <li v-for="linea in carrito.lineas" :key="linea.productoId">
            <div>
              <strong>{{ linea.nombre }}</strong>
              <p class="desc">{{ money(linea.precio) }} · {{ linea.cantidad }} ×</p>
            </div>
            <div class="pedir-contador">
              <InputNumber
                :model-value="linea.cantidad"
                :min="1"
                show-buttons
                class="qty"
                @update:model-value="(v: number | null) => carrito.setCantidad(linea.productoId, v)"
              />
              <Button
                icon="pi pi-trash"
                text
                rounded
                severity="danger"
                aria-label="Quitar"
                @click="carrito.quitar(linea.productoId)"
              />
            </div>
          </li>
        </ul>

        <label for="tipoCarrito">Tipo</label>
        <Select
          id="tipoCarrito"
          :model-value="carrito.tipo"
          :options="tipoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
          @update:model-value="(v: PedidoTipo) => carrito.setTipo(v)"
        />

        <template v-if="carrito.tipo === 'Local'">
          <label for="personasCarrito">Personas</label>
          <InputNumber
            id="personasCarrito"
            :model-value="carrito.personas"
            :min="1"
            :max="100"
            show-buttons
            class="w-full"
            @update:model-value="(v: number | null) => carrito.setPersonas(v)"
          />
        </template>

        <p class="subtotal-preview"><strong>Subtotal estimado:</strong> {{ money(carrito.subtotal) }}</p>

        <div class="form-actions carrito-form-actions">
          <Button
            type="button"
            label="Confirmar"
            class="btn-carrito-accion"
            :disabled="carrito.vacio || carritoBusy"
            :loading="carritoBusy"
            @click="confirmarCarrito"
          />
          <Button
            type="button"
            label="Pagar"
            class="btn-carrito-accion"
            :disabled="carrito.vacio || carritoBusy"
            :loading="carritoBusy"
            @click="pagarCarrito"
          />
        </div>
      </div>
    </Dialog>

    <PagoClienteDialog
      :visible="pagoVisible"
      :pedido="pagoPedido"
      @update:visible="onPagoVisible"
      @paid="onPagoCompleto"
    />
  </template>
</template>
