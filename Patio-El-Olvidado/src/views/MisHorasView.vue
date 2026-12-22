<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { empleadoService } from '../services/empleadoService'
import type { Empleado, Fichaje, Liquidacion, LiquidacionPreview } from '../types/empleado'
import { formatFechaHora, hoyIso, inicioMesIso } from '../utils/fechaHora'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const perfil = ref<Empleado | null>(null)
const fichajes = ref<Fichaje[]>([])
const liquidaciones = ref<Liquidacion[]>([])
const preview = ref<LiquidacionPreview | null>(null)
const loading = ref(false)
const acting = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

const periodo = reactive({
  desde: inicioMesIso(),
  hasta: hoyIso(),
})

const abierto = computed(() => fichajes.value.some((f) => f.abierto || !f.salidaUtc))

function money(n: number) {
  return Number(n).toLocaleString('es-AR', { style: 'currency', currency: 'ARS' })
}

function hours(n: number | null | undefined) {
  if (n == null) return '—'
  return Number(n).toLocaleString('es-AR', { maximumFractionDigits: 4 })
}

function esManual(f: Fichaje) {
  return f.tipo === 'Manual'
}

function formatFechaHoraLocal(value: string | null) {
  return formatFechaHora(value)
}

function formatFechaCivil(value: string) {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  if (!y || !m || !d) return value
  return new Date(y, m - 1, d).toLocaleDateString('es-AR')
}

async function load() {
  loading.value = true
  error.value = null
  try {
    const [me, f, l, p] = await Promise.all([
      empleadoService.getMe(),
      empleadoService.listMeFichajes(),
      empleadoService.listMeLiquidaciones(),
      empleadoService.previewMeLiquidacion(periodo.desde, periodo.hasta),
    ])
    perfil.value = me.data
    fichajes.value = f.data
    liquidaciones.value = l.data
    preview.value = p.data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo cargar tu perfil de horas.'
  } finally {
    loading.value = false
  }
}

async function refreshPreview() {
  try {
    const { data } = await empleadoService.previewMeLiquidacion(periodo.desde, periodo.hasta)
    preview.value = data
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo calcular la liquidación.'
  }
}

async function entrada() {
  acting.value = true
  error.value = null
  success.value = null
  try {
    await empleadoService.entradaMe()
    success.value = 'Entrada registrada.'
    await load()
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo registrar la entrada.'
  } finally {
    acting.value = false
  }
}

async function salida() {
  acting.value = true
  error.value = null
  success.value = null
  try {
    await empleadoService.salidaMe()
    success.value = 'Salida registrada.'
    await load()
  } catch (e: unknown) {
    error.value =
      (e as { response?: { data?: { message?: string } } })?.response?.data?.message ??
      'No se pudo registrar la salida.'
  } finally {
    acting.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Mis horas">
      <template #descripcion>
        <p>Fichaje propio, saldo y liquidaciones</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section v-if="perfil" class="horas-card saldo-card">
      <div class="saldo-card-main">
        <div class="identidad">
          <h2>{{ perfil.nombre }}</h2>
          <p class="identidad-meta">
            {{ perfil.puesto || 'Sin puesto' }} · Tarifa {{ money(perfil.tarifaHora) }}
          </p>
        </div>
        <div class="saldo">
          <span class="saldo-label">Saldo de horas</span>
          <strong class="saldo-valor">{{ hours(perfil.horasTrabajadas) }}</strong>
          <Tag
            :value="abierto ? 'Fichaje abierto' : 'Sin fichaje abierto'"
            :severity="abierto ? 'warn' : 'success'"
          />
        </div>
      </div>
      <div class="detalle-actions">
        <Button
          class="btn-fichaje"
          label="Registrar entrada"
          icon="pi pi-sign-in"
          :disabled="abierto"
          :loading="acting"
          @click="entrada"
        />
        <Button
          class="btn-fichaje"
          label="Registrar salida"
          icon="pi pi-sign-out"
          :disabled="!abierto"
          :loading="acting"
          @click="salida"
        />
      </div>
    </section>

    <section class="horas-card liq-box">
      <h3>Liquidación</h3>
      <div class="filters">
        <div class="filter-field">
          <label for="desde">Desde</label>
          <InputText id="desde" v-model="periodo.desde" type="date" class="w-full" />
        </div>
        <div class="filter-field">
          <label for="hasta">Hasta</label>
          <InputText id="hasta" v-model="periodo.hasta" type="date" class="w-full" />
        </div>
        <div class="filter-actions">
          <Button label="Calcular" :loading="loading" @click="refreshPreview" />
        </div>
      </div>
      <div v-if="preview" class="liq-preview">
        <div class="liq-preview-item">
          <span>Horas</span>
          <strong>{{ hours(preview.horas) }}</strong>
        </div>
        <div class="liq-preview-item">
          <span>Monto estimado</span>
          <strong>{{ money(preview.monto) }}</strong>
        </div>
      </div>
    </section>

    <section class="horas-card lista-card">
      <h3>Mis fichajes</h3>
      <TablaListado :value="fichajes" :loading="loading" data-key="id" :rows="10">
        <Column field="id" header="#" style="width: 4rem" />
        <Column header="Entrada">
          <template #body="{ data }">
            {{ esManual(data) ? 'Carga manual' : formatFechaHoraLocal(data.entradaUtc) }}
          </template>
        </Column>
        <Column header="Salida">
          <template #body="{ data }">
            <template v-if="esManual(data)">{{ formatFechaCivil(data.entradaUtc) }} · {{ hours(data.horas) }} h</template>
            <template v-else>
              {{ data.salidaUtc ? formatFechaHoraLocal(data.salidaUtc) : 'Abierto' }}
            </template>
          </template>
        </Column>
        <Column header="Horas">
          <template #body="{ data }">{{ hours(data.horas) }}</template>
        </Column>
        <template #empty>Todavía no registraste horas.</template>
      </TablaListado>
    </section>

    <section class="horas-card lista-card">
      <h3>Mis liquidaciones</h3>
      <TablaListado :value="liquidaciones" :loading="loading" data-key="id" :rows="10">
        <Column field="id" header="#" style="width: 4rem" />
        <Column header="Período">
          <template #body="{ data }">{{ data.periodoDesde }} → {{ data.periodoHasta }}</template>
        </Column>
        <Column header="Horas">
          <template #body="{ data }">{{ hours(data.horas) }}</template>
        </Column>
        <Column header="Monto">
          <template #body="{ data }">{{ money(data.monto) }}</template>
        </Column>
        <Column header="Generada">
          <template #body="{ data }">{{ formatFechaHoraLocal(data.generadaEnUtc) }}</template>
        </Column>
        <template #empty>Sin liquidaciones generadas por administración.</template>
      </TablaListado>
    </section>
  </div>
</template>

<style scoped>
.horas-card {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
  margin-bottom: 1.25rem;
  padding: 1.05rem 1.15rem 1.15rem;
  background: #f5efe2;
  border: 1px solid #27382d;
  border-left: 7px solid #65704b;
  border-radius: 12px;
  color: #27382d;
}
.horas-card.saldo-card {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  align-items: center;
  gap: 1rem 1.25rem;
  border-left-color: #c6a16a;
}
.saldo-card-main {
  display: flex;
  flex-direction: column;
  gap: 0.75rem;
  min-width: 0;
}
.liq-box {
  border-left-color: #27382d;
}
.identidad h2 {
  margin: 0 0 0.2rem;
  color: #1c2820;
  font-size: 1.35rem;
}
.identidad-meta {
  margin: 0;
  color: #27382d;
  font-weight: 600;
}
.saldo {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.75rem;
}
.saldo-label {
  color: #27382d;
  font-weight: 700;
}
.saldo-valor {
  color: #1c2820;
  font-size: 1.45rem;
  line-height: 1;
}
.detalle-actions {
  display: flex;
  flex-wrap: nowrap;
  justify-content: flex-end;
  align-items: center;
  gap: 0.75rem;
  justify-self: end;
}
.detalle-actions :deep(.p-button),
.detalle-actions :deep(.btn-fichaje) {
  box-sizing: border-box;
  width: 12.5rem;
  min-width: 12.5rem;
  height: 2.75rem;
  min-height: 2.75rem;
  padding: 0.6rem 1.05rem;
  font-size: 0.98rem;
  line-height: 1.2;
  background: #27382d !important;
  border-color: #27382d !important;
  color: #f5efe2 !important;
}
.detalle-actions :deep(.p-button .p-button-label),
.detalle-actions :deep(.p-button .p-button-icon),
.detalle-actions :deep(.btn-fichaje .p-button-label),
.detalle-actions :deep(.btn-fichaje .p-button-icon) {
  color: #f5efe2 !important;
  opacity: 1 !important;
  visibility: visible !important;
}
.detalle-actions :deep(.p-button:not(:disabled):hover),
.detalle-actions :deep(.p-button:not(:disabled):focus),
.detalle-actions :deep(.p-button:not(:disabled):active) {
  background: #1c2820 !important;
  border-color: #1c2820 !important;
  color: #f5efe2 !important;
}
.detalle-actions :deep(.p-button:disabled),
.detalle-actions :deep(.p-button.p-disabled),
.detalle-actions :deep(.btn-fichaje:disabled) {
  background: #efe3d1 !important;
  border-color: #8a7a62 !important;
  color: #27382d !important;
  opacity: 1 !important;
}
.detalle-actions :deep(.p-button:disabled .p-button-label),
.detalle-actions :deep(.p-button:disabled .p-button-icon),
.detalle-actions :deep(.p-button.p-disabled .p-button-label),
.detalle-actions :deep(.p-button.p-disabled .p-button-icon),
.detalle-actions :deep(.btn-fichaje:disabled .p-button-label),
.detalle-actions :deep(.btn-fichaje:disabled .p-button-icon) {
  color: #27382d !important;
  opacity: 1 !important;
  visibility: visible !important;
}
.liq-box .filters {
  margin: 0;
  padding: 0.85rem;
  background: #fff8ef;
  border: 1px solid #d8c0a0;
}
.liq-preview {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 0.75rem;
  margin: 0;
}
.liq-preview-item {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 0.75rem;
  padding: 0.65rem 0.85rem;
  background: #fff8ef;
  border: 1px solid #d8c0a0;
  border-radius: 10px;
  color: #27382d;
  font-weight: 600;
}
.liq-preview-item strong {
  color: #1c2820;
  font-size: 1.05rem;
}
@media (max-width: 700px) {
  .horas-card.saldo-card {
    grid-template-columns: 1fr;
  }
  .detalle-actions {
    width: 100%;
    justify-content: flex-end;
  }
  .detalle-actions :deep(.p-button),
  .detalle-actions :deep(.btn-fichaje) {
    flex: 1 1 12.5rem;
    width: auto;
    min-width: 0;
  }
  .liq-preview {
    grid-template-columns: 1fr;
  }
}
h3 {
  margin: 0;
  font-size: 1.1rem;
  font-weight: 700;
  color: #1c2820;
  letter-spacing: 0.03em;
}
.lista-card :deep(.menu-table) {
  background: #fff8ef;
  border: 1px solid #d8c0a0;
}
</style>
