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

const propias = computed(() => items.value.filter((item) => item.alcance !== 'General'))
const itemsCliente = computed(() => [
  ...propias.value,
  ...items.value.filter((item) => item.alcance === 'General'),
])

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

function esPorCompras(item: Promocion) {
  return item.alcance !== 'General'
}

function pedidosComprados(item: Promocion) {
  return item.comprasAlActivar ?? item.comprasCompletadas ?? 0
}

function tipoEnFrase(tipo: string) {
  if (tipo === 'Comida y bebida') return 'comida y bebida'
  return tipo.trim().toLowerCase()
}

function beneficioCliente(item: Promocion) {
  const comidas = nombresComida(item)
  const tipo = tipoEnFrase(item.tipo || '')
  if (comidas) return `Recibís ${comidas}.`
  if (tipo) return `Es una cortesía de ${tipo} que el local anota en tu pedido.`
  return 'Es una cortesía que el local anota en tu pedido.'
}

function activacionCliente(item: Promocion) {
  if (!esPorCompras(item)) return ''
  if (item.comprasCada > 1) return `Se activa cada ${item.comprasCada} pedidos comprados.`
  return 'Se activa con tus pedidos comprados.'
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
        <p v-else>Las que se te activaron por tus pedidos comprados, en el salón o para llevar.</p>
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

    <section v-else class="promo-cliente">
      <p v-if="loading" class="promo-estado">Cargando promociones…</p>
      <p v-else-if="items.length === 0" class="promo-estado">
        No tenés promociones activas. Se activan cuando tus pedidos comprados, en el salón o para llevar,
        llegan justo a un múltiplo (por ejemplo 5, 10 o 15 si la promoción es cada 5). Un pedido en
        preparación, listo, entregado o cancelado no cuenta. No cambian el total.
      </p>
      <ul v-else class="promo-list">
        <li
          v-for="item in itemsCliente"
          :key="item.id"
          class="promo-card"
          :class="esPorCompras(item) ? 'promo-card-compras' : 'promo-card-general'"
        >
          <header class="promo-card-head">
            <h2 class="promo-card-title">{{ item.nombre }}</h2>
            <div class="promo-card-tags">
              <span v-if="item.tipo" class="promo-tag">{{ item.tipo }}</span>
              <span
                class="promo-tag"
                :class="esPorCompras(item) ? 'promo-tag-compras' : 'promo-tag-general'"
              >
                {{ esPorCompras(item) ? 'Tu promo' : 'De la casa' }}
              </span>
            </div>
          </header>
          <div class="promo-card-body">
            <div class="promo-beneficio">
              <p class="promo-beneficio-titulo">Qué recibís</p>
              <p class="promo-beneficio-texto">{{ beneficioCliente(item) }}</p>
            </div>
            <div v-if="esPorCompras(item)" class="promo-card-compras-box">
              <p class="promo-card-activacion">{{ activacionCliente(item) }}</p>
              <div class="promo-resumen-compras">
                <span class="promo-compras-numero">{{ pedidosComprados(item) }}</span>
                <span class="promo-compras-etiqueta">pedidos comprados</span>
              </div>
            </div>
          </div>
          <footer class="promo-card-meta">
            <span>Vigente del {{ formatFecha(item.vigenteDesde) }} al {{ formatFecha(item.vigenteHasta) }}</span>
          </footer>
        </li>
      </ul>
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
.promo-cliente {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}

.promo-estado {
  margin: 0;
  padding: 0.9rem 1.1rem;
  background: #f5efe2;
  border: 1px solid #a99b72;
  border-radius: 12px;
  color: #27382d;
  font-weight: 600;
  line-height: 1.45;
}

.promo-card-body {
  display: flex;
  flex-wrap: wrap;
  align-items: stretch;
  gap: 0.75rem 1rem;
}

.promo-card-body .promo-beneficio {
  flex: 1 1 16rem;
}

.promo-card-compras-box {
  display: flex;
  flex-direction: column;
  align-items: stretch;
  justify-content: center;
  gap: 0.45rem;
  min-width: 10rem;
}

.promo-card-activacion {
  margin: 0;
  color: #9a4e22;
  font-size: 0.92rem;
  font-weight: 800;
  line-height: 1.35;
}

.promo-resumen-compras {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-width: 8.5rem;
  padding: 0.55rem 0.9rem 0.65rem;
  background: #27382d;
  border-radius: 12px;
  color: #f5efe2;
}

.promo-compras-numero {
  color: #e0b14a;
  font-family: var(--patio-font-display);
  font-size: 2.55rem;
  font-weight: 700;
  letter-spacing: 0.02em;
  line-height: 1;
}

.promo-compras-etiqueta {
  color: #f5efe2;
  font-size: 0.92rem;
  font-weight: 800;
  letter-spacing: 0.02em;
}

.promo-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  gap: 0.85rem;
}

.promo-card {
  display: flex;
  flex-direction: column;
  gap: 0.7rem;
  padding: 1.15rem 1.25rem 1.05rem;
  background: #f5efe2;
  border: 1px solid #a99b72;
  border-left: 7px solid #27382d;
  border-radius: 12px;
}

.promo-card-general {
  background: #f5efe2;
  border-color: #a99b72;
  border-left-color: #27382d;
}

.promo-card-compras {
  background: #fff4d8;
  border-color: #c4a15a;
  border-left-color: #b8612a;
  box-shadow: inset 0 0 0 1px rgba(184, 97, 42, 0.12);
}

.promo-card-compras .promo-card-meta {
  border-top-color: #c4a15a;
}

.promo-card-head {
  display: flex;
  flex-wrap: wrap;
  align-items: flex-start;
  justify-content: space-between;
  gap: 0.55rem 1rem;
}

.promo-card-title {
  margin: 0;
  flex: 1 1 14rem;
  min-width: 0;
  color: #27382d;
  font-size: 1.2rem;
  line-height: 1.3;
}

.promo-card-tags {
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 0.4rem;
  margin-left: auto;
}

.promo-tag {
  display: inline-flex;
  align-items: center;
  min-height: 1.7rem;
  padding: 0.15rem 0.65rem;
  border: 1px solid #27382d;
  border-radius: 999px;
  background: #27382d;
  color: #f5efe2;
  font-size: 0.82rem;
  font-weight: 700;
  letter-spacing: 0.02em;
  white-space: nowrap;
}

.promo-tag-general {
  background: #e0b14a;
  border-color: #c4a15a;
  color: #1c2820;
}

.promo-tag-compras {
  background: #b8612a;
  border-color: #9a4e22;
  color: #fff8ef;
}

.promo-beneficio {
  display: flex;
  flex-direction: column;
  gap: 0.35rem;
  padding: 0.75rem 0.85rem;
  background: #fff8ef;
  border: 1px solid #d8c0a0;
  border-radius: 10px;
}

.promo-card-compras .promo-beneficio {
  border-color: #c4a15a;
  background: #fffaf0;
}

.promo-beneficio-titulo {
  margin: 0;
  color: #27382d;
  font-size: 0.78rem;
  font-weight: 800;
  letter-spacing: 0.06em;
  text-transform: uppercase;
}

.promo-beneficio-texto {
  margin: 0;
  color: #24160f;
  font-size: 1.02rem;
  font-weight: 700;
  line-height: 1.4;
}

.promo-card-meta {
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  gap: 0.35rem 1.25rem;
  margin-top: 0.1rem;
  padding-top: 0.7rem;
  border-top: 1px solid #d8c0a0;
  color: #27382d;
  font-size: 0.95rem;
  font-weight: 700;
  line-height: 1.4;
}

.comida-cat {
  margin-left: 0.5rem;
  opacity: 0.7;
}

@media (max-width: 700px) {
  .promo-card-compras-box,
  .promo-resumen-compras {
    width: 100%;
  }

  .promo-card {
    padding: 1rem 1rem 0.95rem;
  }

  .promo-card-tags {
    justify-content: flex-start;
    margin-left: 0;
  }

  .promo-card-meta {
    flex-direction: column;
  }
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
