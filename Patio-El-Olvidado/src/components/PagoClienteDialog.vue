<script setup lang="ts">
import { ref, watch } from 'vue'
import { pagoService } from '../services/pagoService'
import type { Pedido } from '../types/pedido'
import type { PagoMetodo } from '../types/pago'
import Button from 'primevue/button'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import Select from 'primevue/select'

const props = defineProps<{
  visible: boolean
  pedido: Pedido | null
}>()

const emit = defineEmits<{
  'update:visible': [value: boolean]
  paid: [pedido: Pedido]
}>()

const metodo = ref<PagoMetodo>('Efectivo')
const busy = ref(false)
const error = ref<string | null>(null)
const metodoOptions = [
  { label: 'Efectivo', value: 'Efectivo' as PagoMetodo },
  { label: 'Tarjeta', value: 'Tarjeta' as PagoMetodo },
  { label: 'Transferencia', value: 'Transferencia' as PagoMetodo },
]

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function cerrar() {
  if (busy.value) return
  emit('update:visible', false)
}

watch(
  () => props.visible,
  (open) => {
    if (!open) return
    metodo.value = 'Efectivo'
    error.value = null
    busy.value = false
  },
)

async function pagarSaldo() {
  if (!props.pedido) return
  const saldo = Number(props.pedido.saldo > 0 ? props.pedido.saldo : props.pedido.total)
  if (!(saldo > 0.01)) {
    error.value = 'El pedido no tiene saldo pendiente.'
    return
  }
  busy.value = true
  error.value = null
  try {
    await pagoService.create({
      pedidoId: props.pedido.id,
      metodo: metodo.value,
      monto: Number(saldo.toFixed(2)),
    })
    emit('paid', props.pedido)
    emit('update:visible', false)
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo registrar el pago.'
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <Dialog
    :visible="visible"
    :header="pedido ? `Pagar pedido #${pedido.id}` : 'Pagar'"
    modal
    class="pago-cliente-dialog"
    :style="{ width: 'min(480px, 95vw)' }"
    @update:visible="(v: boolean) => emit('update:visible', v)"
  >
    <form v-if="pedido" class="pago-cliente-panel" @submit.prevent="pagarSaldo">
      <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
      <p class="pago-cliente-saldo">
        Saldo a pagar: <strong>{{ money(pedido.saldo > 0 ? pedido.saldo : pedido.total) }}</strong>
      </p>
      <label for="metodoPagoCliente">Método</label>
      <Select
        id="metodoPagoCliente"
        v-model="metodo"
        :options="metodoOptions"
        option-label="label"
        option-value="value"
        class="w-full"
      />
      <div class="form-actions pago-cliente-actions">
        <Button
          type="button"
          label="Cerrar"
          class="btn-pago-cliente"
          :disabled="busy"
          @click="cerrar"
        />
        <Button
          type="submit"
          label="Pagar saldo completo"
          class="btn-pago-cliente"
          :loading="busy"
        />
      </div>
    </form>
  </Dialog>
</template>
