<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { clienteService } from '../services/clienteService'
import type { Cliente, HistorialConsumoItem } from '../types/cliente'
import { formatFechaHora } from '../utils/fechaHora'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const perfil = ref<Cliente | null>(null)
const items = ref<HistorialConsumoItem[]>([])
const loading = ref(false)
const error = ref<string | null>(null)

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

async function load() {
  loading.value = true
  error.value = null
  try {
    const [me, hist] = await Promise.all([
      clienteService.getMe(),
      clienteService.meHistorial(),
    ])
    perfil.value = me.data
    items.value = hist.data
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number; data?: { message?: string } } })?.response
      ?.status
    const msg = (e as { response?: { data?: { message?: string } } })?.response?.data?.message
    if (status === 404) {
      error.value =
        msg ??
        'No hay perfil de cliente vinculado a tu usuario. Pedile al staff que te registre.'
    } else {
      error.value = msg ?? 'No se pudo cargar tu historial.'
    }
  } finally {
    loading.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Mi historial">
      <template #descripcion>
        <p>Consumos y fidelización</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>

    <section v-if="perfil" class="perfil-card">
      <p><strong>{{ perfil.nombre }}</strong> · {{ perfil.telefono }}</p>
      <div class="visitas-destacadas">
        <span class="visitas-label">Visitas acumuladas</span>
        <strong class="visitas-valor">{{ perfil.visitas }}</strong>
      </div>
      <p v-if="perfil.visitas % 5 === 4" class="hint-rn">
        ¡Tu próximo pedido completo tiene 10% de descuento!
      </p>
    </section>

    <TablaListado :value="items" :loading="loading" data-key="pedidoId">
      <Column header="Fecha">
        <template #body="{ data }">
          {{ formatFechaHora(data.fechaCreacion) }}
        </template>
      </Column>
      <Column field="tipo" header="Tipo" />
      <Column field="estado" header="Estado" />
      <Column header="Total">
        <template #body="{ data }">{{ money(data.total) }}</template>
      </Column>
      <Column header="Descuento">
        <template #body="{ data }">
          {{ data.descuentoMonto > 0 ? money(data.descuentoMonto) : '—' }}
        </template>
      </Column>
      <template #empty>Todavía no tenés pedidos en el historial.</template>
    </TablaListado>
  </div>
</template>

<style scoped>
.perfil-card {
  margin-bottom: 1.25rem;
  padding: 0.75rem 1rem;
  background: color-mix(in srgb, var(--p-surface-100, #f4f4f5) 80%, transparent);
  border-radius: 8px;
}
.visitas-destacadas {
  display: flex;
  align-items: baseline;
  gap: 0.75rem;
  margin: 0.85rem 0 0.35rem;
  padding: 0.85rem 1rem;
  border-radius: 10px;
  background: #fff7ed;
  border: 1px solid #fdba74;
}
.visitas-label {
  font-size: 0.95rem;
  font-weight: 700;
  color: #9a3412;
}
.visitas-valor {
  font-size: 1.85rem;
  line-height: 1;
  color: #c2410c;
}
.hint-rn {
  margin: 0.35rem 0 0;
  font-size: 0.9rem;
  opacity: 0.85;
}
</style>
