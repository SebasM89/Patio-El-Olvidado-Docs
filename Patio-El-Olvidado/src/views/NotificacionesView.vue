<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { notificacionService } from '../services/notificacionService'
import { useNotificacionesStore } from '../stores/notificaciones'
import type { Notificacion } from '../types/notificacion'
import { formatFechaHora } from '../utils/fechaHora'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Select from 'primevue/select'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'
import Tag from 'primevue/tag'

const avisos = useNotificacionesStore()
const items = ref<Notificacion[]>([])
const loading = ref(false)
const markingId = ref<number | null>(null)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const q = ref('')
const filtro = ref<'todas' | 'no-leidas' | 'leidas'>('todas')

const filtroOptions = [
  { label: 'Todas', value: 'todas' },
  { label: 'No leídas', value: 'no-leidas' },
  { label: 'Leídas', value: 'leidas' },
]

function apiMessage(e: unknown, fallback: string) {
  return (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
}

function formatFecha(iso: string | null) {
  return formatFechaHora(iso)
}

function estadoLabel(item: Notificacion) {
  return item.leida ? 'Leída' : 'No leída'
}

function normalizar(texto: string) {
  return texto
    .trim()
    .toLowerCase()
    .normalize('NFD')
    .replace(/\p{M}/gu, '')
}

function coincideEstado(item: Notificacion, texto: string) {
  const estado = normalizar(estadoLabel(item))
  return estado === texto || estado.startsWith(texto) || texto === `${estado}s`
}

const visibles = computed(() => {
  const texto = normalizar(q.value)
  return items.value.filter((item) => {
    if (filtro.value === 'no-leidas' && item.leida) return false
    if (filtro.value === 'leidas' && !item.leida) return false
    if (!texto) return true
    const haystack = normalizar(
      [item.titulo, item.mensaje, item.tipo, formatFecha(item.fechaUtc)].join(' '),
    )
    return haystack.includes(texto) || coincideEstado(item, texto)
  })
})

async function load() {
  loading.value = true
  error.value = null
  try {
    const { data } = await notificacionService.list()
    items.value = data
    await avisos.refresh()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron cargar las notificaciones.')
  } finally {
    loading.value = false
  }
}

async function marcarLeida(item: Notificacion) {
  if (item.leida) return
  markingId.value = item.id
  error.value = null
  success.value = null
  try {
    const { data } = await notificacionService.marcarLeida(item.id)
    items.value = items.value.map((actual) => (actual.id === data.id ? data : actual))
    await avisos.refresh()
    success.value = 'Aviso marcado como leído.'
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo marcar el aviso.')
  } finally {
    markingId.value = null
  }
}

async function marcarNoLeida(item: Notificacion) {
  if (!item.leida) return
  markingId.value = item.id
  error.value = null
  success.value = null
  try {
    const { data } = await notificacionService.marcarNoLeida(item.id)
    items.value = items.value.map((actual) => (actual.id === data.id ? data : actual))
    await avisos.refresh()
    success.value = 'Aviso marcado como no leído.'
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo marcar el aviso.')
  } finally {
    markingId.value = null
  }
}

watch(filtro, () => {
  success.value = null
})

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Notificaciones">
      <template #descripcion>
        <p>Avisos de stock en alerta</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{ success }}</Message>

    <section class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText
          id="q"
          v-model="q"
          placeholder="Título, mensaje o estado"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="leida">Estado</label>
        <Select
          id="leida"
          v-model="filtro"
          :options="filtroOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
    </section>

    <TablaListado :value="visibles" :loading="loading" data-key="id">
      <Column header="Fecha">
        <template #body="{ data }">{{ formatFecha(data.fechaUtc) }}</template>
      </Column>
      <Column field="titulo" header="Título" />
      <Column field="mensaje" header="Mensaje" />
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="estadoLabel(data)" :severity="data.leida ? 'secondary' : 'warn'" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 12rem">
        <template #body="{ data }">
          <Button
            v-if="!data.leida"
            label="Marcar leída"
            size="small"
            :loading="markingId === data.id"
            @click="marcarLeida(data)"
          />
          <Button
            v-else
            label="Marcar no leída"
            size="small"
            severity="secondary"
            :loading="markingId === data.id"
            @click="marcarNoLeida(data)"
          />
        </template>
      </Column>
      <template #empty>No hay notificaciones para mostrar.</template>
    </TablaListado>
  </div>
</template>
