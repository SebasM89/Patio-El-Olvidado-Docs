<script setup lang="ts">
import { nextTick, onMounted, onUnmounted, reactive, ref, watch } from 'vue'
import { clienteService } from '../services/clienteService'
import type { Cliente } from '../types/cliente'
import { telefonoOcupado } from '../utils/unicidadContacto'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const clientes = ref<Cliente[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const busqueda = ref('')
const dialogVisible = ref(false)
const guardando = ref(false)
const formError = ref<string | null>(null)

const form = reactive({
  nombre: '',
  telefono: '',
  email: '',
})

let loadSeq = 0
let searchTimer: ReturnType<typeof setTimeout> | null = null
let skipFilterWatch = false

function apiMessage(e: unknown, fallback: string) {
  return (
    (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
  )
}

async function load() {
  const seq = ++loadSeq
  loading.value = true
  error.value = null
  try {
    const q = busqueda.value.trim()
    const { data } = await clienteService.list(q ? { q } : {})
    if (seq !== loadSeq) return
    clientes.value = data
  } catch (e: unknown) {
    if (seq !== loadSeq) return
    error.value = apiMessage(e, 'No se pudieron cargar los clientes.')
    clientes.value = []
  } finally {
    if (seq === loadSeq) loading.value = false
  }
}

function scheduleSearch() {
  if (searchTimer) clearTimeout(searchTimer)
  searchTimer = setTimeout(() => {
    void load()
  }, 300)
}

async function limpiarFiltros() {
  skipFilterWatch = true
  if (searchTimer) {
    clearTimeout(searchTimer)
    searchTimer = null
  }
  busqueda.value = ''
  await nextTick()
  skipFilterWatch = false
  await load()
}

function openCreate() {
  form.nombre = ''
  form.telefono = ''
  form.email = ''
  formError.value = null
  dialogVisible.value = true
}

async function save() {
  formError.value = null
  const nombre = form.nombre.trim()
  const telefono = form.telefono.trim()
  const email = form.email.trim()
  if (!nombre) {
    formError.value = 'El nombre es obligatorio.'
    return
  }
  if (!telefono) {
    formError.value = 'El teléfono es obligatorio.'
    return
  }
  guardando.value = true
  try {
    try {
      const { data: existentes } = await clienteService.list()
      if (telefonoOcupado(telefono, existentes.map((c) => c.telefono))) {
        formError.value = 'Ese teléfono ya está registrado en la plataforma.'
        return
      }
    } catch {
      // La API sigue siendo la fuente de verdad si no se puede consultar el listado.
    }
    await clienteService.create({
      nombre,
      telefono,
      email: email || null,
      activo: true,
    })
    dialogVisible.value = false
    success.value = 'Cliente registrado.'
    await load()
  } catch (e: unknown) {
    formError.value = apiMessage(e, 'No se pudo registrar el cliente.')
  } finally {
    guardando.value = false
  }
}

watch(busqueda, () => {
  if (skipFilterWatch) return
  scheduleSearch()
})

onMounted(() => {
  void load()
})

onUnmounted(() => {
  if (searchTimer) clearTimeout(searchTimer)
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Clientes">
      <template #descripcion>
        <p>Registrá clientes para asociarlos a pedidos y reservas.</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button label="Nuevo cliente" icon="pi pi-plus" @click="openCreate" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section class="filters">
      <div class="filter-field">
        <label for="qCliente">Buscar</label>
        <InputText
          id="qCliente"
          v-model="busqueda"
          placeholder="Nombre, teléfono o email"
          class="w-full"
        />
      </div>
      <div class="filter-actions">
        <Button
          label="Limpiar filtros"
          icon="pi pi-filter-slash"
          severity="secondary"
          outlined
          :disabled="loading"
          @click="limpiarFiltros"
        />
      </div>
    </section>

    <TablaListado :value="clientes" :loading="loading" data-key="id" :rows="15">
      <Column field="nombre" header="Nombre" />
      <Column field="telefono" header="Teléfono" />
      <Column header="Email">
        <template #body="{ data }">{{ data.email || '—' }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
        </template>
      </Column>
      <template #empty>No hay clientes para mostrar.</template>
    </TablaListado>

    <Dialog
      v-model:visible="dialogVisible"
      header="Nuevo cliente"
      modal
      :style="{ width: 'min(420px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <Message v-if="formError" severity="error" :closable="true" @close="formError = null">{{
          formError
        }}</Message>
        <label for="nombreCliente">Nombre</label>
        <InputText id="nombreCliente" v-model="form.nombre" class="w-full" maxlength="100" />
        <label for="telefonoCliente">Teléfono</label>
        <InputText id="telefonoCliente" v-model="form.telefono" class="w-full" maxlength="30" />
        <label for="emailCliente">Email</label>
        <InputText id="emailCliente" v-model="form.email" class="w-full" maxlength="150" />
        <div class="form-actions product-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="dialogVisible = false" />
          <Button type="submit" label="Registrar" :loading="guardando" />
        </div>
      </form>
    </Dialog>
  </div>
</template>
