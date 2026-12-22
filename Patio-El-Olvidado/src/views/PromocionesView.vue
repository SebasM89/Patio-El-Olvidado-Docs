<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useAuthStore } from '../stores/auth'
import { promocionService } from '../services/promocionService'
import { productoService } from '../services/productoService'
import type { CreatePromocionPayload, Promocion, UpdatePromocionPayload } from '../types/promocion'
import type { Producto } from '../types/producto'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Select from 'primevue/select'
import MultiSelect from 'primevue/multiselect'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import TablaListado from '../components/TablaListado.vue'
import LeyendaAcciones from '../components/LeyendaAcciones.vue'
import Column from 'primevue/column'
import Tag from 'primevue/tag'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'

const auth = useAuthStore()
const isAdmin = computed(() => auth.rol === 'Admin')
const leyendaAcciones = [
  { icon: 'pi pi-pencil', label: 'Editar' },
  { icon: 'pi pi-trash', label: 'Dar de baja' },
]

const items = ref<Promocion[]>([])
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

const filters = reactive({
  q: '',
  activo: 'todos' as 'todos' | 'activos' | 'inactivos',
  vigente: 'todos' as 'todos' | 'vigentes' | 'no-vigentes',
})

const activoOptions = [
  { label: 'Todos', value: 'todos' },
  { label: 'Activos', value: 'activos' },
  { label: 'Inactivos', value: 'inactivos' },
]

const vigenteOptions = [
  { label: 'Todas', value: 'todos' },
  { label: 'Vigentes hoy', value: 'vigentes' },
  { label: 'Fuera de vigencia', value: 'no-vigentes' },
]

const tipoOptions = [
  { label: 'Comida', value: 'Comida' },
  { label: 'Bebida', value: 'Bebida' },
  { label: 'Picada', value: 'Picada' },
  { label: 'Comida y bebida', value: 'Comida y bebida' },
]

const dialogVisible = ref(false)
const editingId = ref<number | null>(null)
const comidas = ref<Producto[]>([])
const comidasLoading = ref(false)
const alcanceOptions = [
  { label: 'Según compras del cliente', value: 'Cliente' },
  { label: 'General, para todos', value: 'General' },
]

const form = reactive({
  nombre: '',
  descripcion: '',
  tipo: 'Comida',
  alcance: 'Cliente' as 'Cliente' | 'General',
  productoIds: [] as number[],
  comprasCada: 5,
  vigenteDesde: '',
  vigenteHasta: '',
  activo: true,
})

const dialogTitle = computed(() => (editingId.value ? 'Editar promoción' : 'Nueva promoción'))

function hoyUtc() {
  const d = new Date()
  const y = d.getUTCFullYear()
  const m = String(d.getUTCMonth() + 1).padStart(2, '0')
  const day = String(d.getUTCDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

function formatFecha(iso: string) {
  const [y, m, d] = iso.slice(0, 10).split('-')
  if (!y || !m || !d) return iso
  return `${d}/${m}/${y}`
}

function nombresComida(item: Promocion) {
  return (item.productos ?? []).map((p) => p.nombre).filter(Boolean).join(', ')
}

function apiMessage(e: unknown, fallback: string) {
  const data = (e as { response?: { data?: { message?: string; errors?: { errorMessage?: string }[] } } })
    ?.response?.data
  const first = data?.errors?.find((x) => x.errorMessage)?.errorMessage
  return first ?? data?.message ?? fallback
}

async function loadComidas() {
  if (!isAdmin.value) return
  comidasLoading.value = true
  try {
    const { data } = await productoService.list({ soloActivos: true })
    comidas.value = data
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo cargar la comida del menú.')
  } finally {
    comidasLoading.value = false
  }
}

async function load() {
  loading.value = true
  error.value = null
  try {
    const { data } = await promocionService.list(
      isAdmin.value
        ? {
            q: filters.q || undefined,
            activo: filters.activo === 'todos' ? undefined : filters.activo === 'activos',
            vigente: filters.vigente === 'todos' ? undefined : filters.vigente === 'vigentes',
          }
        : {},
    )
    items.value = data
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudieron cargar las promociones.')
  } finally {
    loading.value = false
  }
}

function openCreate() {
  editingId.value = null
  const hoy = hoyUtc()
  Object.assign(form, {
    nombre: '',
    descripcion: '',
    tipo: 'Comida',
    alcance: 'Cliente',
    productoIds: [],
    comprasCada: 5,
    vigenteDesde: hoy,
    vigenteHasta: hoy,
    activo: true,
  })
  dialogVisible.value = true
}

function openEdit(item: Promocion) {
  editingId.value = item.id
  Object.assign(form, {
    nombre: item.nombre,
    descripcion: item.descripcion,
    tipo: item.tipo,
    alcance: item.alcance === 'General' ? 'General' : 'Cliente',
    productoIds: (item.productos ?? []).map((p) => p.productoId),
    comprasCada: item.comprasCada,
    vigenteDesde: item.vigenteDesde.slice(0, 10),
    vigenteHasta: item.vigenteHasta.slice(0, 10),
    activo: item.activo,
  })
  dialogVisible.value = true
}

function payloadBase(): CreatePromocionPayload {
  return {
    nombre: form.nombre.trim(),
    descripcion: form.descripcion.trim(),
    tipo: form.tipo,
    alcance: form.alcance,
    productoIds: [...form.productoIds],
    comprasCada: form.alcance === 'General' ? Math.max(1, Number(form.comprasCada) || 1) : Number(form.comprasCada),
    vigenteDesde: form.vigenteDesde,
    vigenteHasta: form.vigenteHasta,
  }
}

async function save() {
  if (!isAdmin.value) return
  error.value = null
  success.value = null
  const compras = Number(form.comprasCada)
  if (!form.nombre.trim() || !form.descripcion.trim() || !form.tipo || form.productoIds.length === 0 || !form.vigenteDesde || !form.vigenteHasta) {
    error.value = 'Completá nombre, descripción, tipo, al menos una comida y vigencia.'
    return
  }
  if (form.alcance === 'Cliente' && (!Number.isInteger(compras) || compras < 1)) {
    error.value = 'Las compras para activar deben ser un entero mayor o igual a 1.'
    return
  }
  if (form.vigenteHasta < form.vigenteDesde) {
    error.value = 'La vigencia hasta no puede ser anterior a la vigencia desde.'
    return
  }
  try {
    if (editingId.value) {
      const payload: UpdatePromocionPayload = { ...payloadBase(), activo: form.activo }
      await promocionService.update(editingId.value, payload)
      success.value = 'Promoción actualizada.'
    } else {
      await promocionService.create(payloadBase())
      success.value = 'Promoción creada.'
    }
    dialogVisible.value = false
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo guardar la promoción.')
  }
}

async function desactivar(item: Promocion) {
  if (!isAdmin.value || !item.activo) return
  if (!confirm(`¿Dar de baja "${item.nombre}"?`)) return
  error.value = null
  success.value = null
  try {
    await promocionService.remove(item.id)
    success.value = `"${item.nombre}" quedó inactiva.`
    await load()
  } catch (e: unknown) {
    error.value = apiMessage(e, 'No se pudo dar de baja la promoción.')
  }
}

onMounted(async () => {
  await Promise.all([load(), loadComidas()])
})
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Promociones">
      <template #descripcion>
        <p v-if="isAdmin">
          Cada promoción se activa para el cliente al cumplir múltiplos de compras cobradas. No modifica el total.
        </p>
        <p v-else>Las que se te activaron por tus pedidos cobrados, en el salón o para llevar.</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
      <Button v-if="isAdmin" label="Nueva promoción" icon="pi pi-plus" @click="openCreate" />
    </EncabezadoPagina>

    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
      success
    }}</Message>

    <section v-if="isAdmin" class="filters">
      <div class="filter-field">
        <label for="q">Buscar</label>
        <InputText id="q" v-model="filters.q" placeholder="Nombre o descripción" class="w-full" />
      </div>
      <div class="filter-field">
        <label for="activo">Estado</label>
        <Select
          id="activo"
          v-model="filters.activo"
          :options="activoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-field">
        <label for="vigente">Vigencia</label>
        <Select
          id="vigente"
          v-model="filters.vigente"
          :options="vigenteOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />
      </div>
      <div class="filter-actions">
        <Button label="Filtrar" icon="pi pi-search" :loading="loading" @click="load" />
      </div>
      <LeyendaAcciones :items="leyendaAcciones" />
    </section>

    <TablaListado
      v-if="isAdmin"
      :value="items"
      :loading="loading"
      data-key="id"
    >
      <Column field="nombre" header="Nombre" />
      <Column field="tipo" header="Tipo" />
      <Column header="Incluye">
        <template #body="{ data }">{{ nombresComida(data) || 'Sin comida' }}</template>
      </Column>
      <Column header="Alcance">
        <template #body="{ data }">
          {{ data.alcance === 'General' ? 'General' : `Cada ${data.comprasCada}` }}
        </template>
      </Column>
      <Column field="descripcion" header="Descripción" />
      <Column header="Desde">
        <template #body="{ data }">{{ formatFecha(data.vigenteDesde) }}</template>
      </Column>
      <Column header="Hasta">
        <template #body="{ data }">{{ formatFecha(data.vigenteHasta) }}</template>
      </Column>
      <Column header="Estado">
        <template #body="{ data }">
          <Tag :value="data.activo ? 'Activo' : 'Inactivo'" :severity="data.activo ? 'success' : 'danger'" />
        </template>
      </Column>
      <Column header="Acciones" style="width: 8rem">
        <template #body="{ data }">
          <div class="row-actions">
            <Button icon="pi pi-pencil" text rounded aria-label="Editar" @click="openEdit(data)" />
            <Button
              icon="pi pi-trash"
              text
              rounded
              severity="danger"
              aria-label="Dar de baja"
              :disabled="!data.activo"
              @click="desactivar(data)"
            />
          </div>
        </template>
      </Column>
      <template #empty>No hay promociones para mostrar.</template>
    </TablaListado>

    <section v-else>
      <p v-if="loading">Cargando promociones…</p>
      <p v-else-if="items.length === 0" class="hint">
        No tenés promociones activas. Se activan cuando tus pedidos cobrados, en el salón o para llevar,
        llegan justo a un múltiplo (por ejemplo 5, 10 o 15 si la promoción es cada 5). Un pedido en
        preparación, listo, entregado o cancelado no cuenta. No cambian el total.
      </p>
      <template v-else>
        <p v-if="items[0].comprasCompletadas != null" class="hint">
          Pedidos cobrados: {{ items[0].comprasCompletadas }}.
        </p>
        <ul class="promo-list">
          <li v-for="item in items" :key="item.id" class="nav-card">
            <span class="nav-title">{{ item.nombre }}</span>
            <p class="promo-desc">{{ item.descripcion }}</p>
            <span class="nav-desc">
              <template v-if="item.alcance === 'General'">Para cualquier cliente</template>
              <template v-else-if="item.comprasCada === 1">
                Llevás {{ item.comprasAlActivar }} pedidos cobrados
              </template>
              <template v-else>
                Cada {{ item.comprasCada }} compras · llevás {{ item.comprasAlActivar }} pedidos cobrados
              </template>
              · {{ formatFecha(item.vigenteDesde) }} a {{ formatFecha(item.vigenteHasta) }}
            </span>
          </li>
        </ul>
      </template>
    </section>

    <Dialog
      v-model:visible="dialogVisible"
      :header="dialogTitle"
      modal
      class="promo-dialog"
      :style="{ width: 'min(520px, 95vw)' }"
    >
      <form class="product-form" @submit.prevent="save">
        <label for="nombre">Nombre</label>
        <InputText id="nombre" v-model="form.nombre" class="w-full" maxlength="100" required />

        <label for="descripcion">Descripción</label>
        <Textarea id="descripcion" v-model="form.descripcion" rows="3" class="w-full" maxlength="500" required />

        <label for="tipo">Tipo</label>
        <Select
          id="tipo"
          v-model="form.tipo"
          :options="tipoOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <label for="producto">Comidas incluidas</label>
        <MultiSelect
          id="producto"
          v-model="form.productoIds"
          :options="comidas"
          option-label="nombre"
          option-value="id"
          filter
          display="chip"
          auto-filter-focus
          filter-placeholder="Buscar comida"
          placeholder="Elegí las comidas activas"
          empty-filter-message="No hay comida con ese nombre"
          empty-message="No hay comida activa cargada"
          :loading="comidasLoading"
          class="w-full"
        >
          <template #option="{ option }">
            <span>{{ option.nombre }}</span>
            <small class="comida-cat">{{ option.categoria }}</small>
          </template>
        </MultiSelect>
        <p class="hint">Podés elegir todas las que quieras. Solo comida activa, y la lista se filtra mientras escribís.</p>

        <label for="alcance">Alcance</label>
        <Select
          id="alcance"
          v-model="form.alcance"
          :options="alcanceOptions"
          option-label="label"
          option-value="value"
          class="w-full"
        />

        <template v-if="form.alcance === 'Cliente'">
          <label for="compras">Cada cuántas compras cobradas</label>
          <InputText
            id="compras"
            :model-value="String(form.comprasCada)"
            type="number"
            min="1"
            step="1"
            class="w-full"
            required
            @update:model-value="form.comprasCada = Number($event ?? 0)"
          />
        </template>
        <p v-else class="hint">Aplica a todos los pedidos, con o sin cliente. No usa el múltiplo de compras.</p>

        <label for="desde">Vigente desde</label>
        <InputText id="desde" v-model="form.vigenteDesde" type="date" class="w-full" required />

        <label for="hasta">Vigente hasta</label>
        <InputText id="hasta" v-model="form.vigenteHasta" type="date" class="w-full" required />

        <div v-if="editingId" class="check-row">
          <Checkbox id="activo" v-model="form.activo" binary />
          <label for="activo">Activo</label>
        </div>

        <div class="form-actions product-form-actions">
          <Button type="button" label="Cancelar" severity="secondary" text class="btn-cancelar" @click="dialogVisible = false" />
          <Button type="submit" label="Guardar" />
        </div>
      </form>
    </Dialog>
  </div>
</template>

<style scoped>
.promo-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.75rem;
}

.promo-desc {
  margin: 0.35rem 0;
}

.comida-cat {
  margin-left: 0.5rem;
  opacity: 0.7;
}

:deep(.promo-dialog .form-actions.product-form-actions) {
  display: grid;
  grid-template-columns: 1fr 1fr;
  justify-content: stretch;
  justify-items: stretch;
  gap: 0.65rem;
}

:deep(.promo-dialog .form-actions.product-form-actions .p-button) {
  width: 100%;
  min-height: 2.5rem;
  justify-content: center;
}
</style>
