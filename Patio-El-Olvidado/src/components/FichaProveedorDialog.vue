<script setup lang="ts">
import { computed, reactive, ref, watch } from 'vue'
import { proveedorService } from '../services/proveedorService'
import { usuarioService } from '../services/usuarioService'
import { clienteService } from '../services/clienteService'
import { empleadoService } from '../services/empleadoService'
import type { Proveedor, ProveedorFicha } from '../types/proveedor'
import { emailNormalizado, emailOcupado, telefonoClave, telefonoOcupado } from '../utils/unicidadContacto'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Checkbox from 'primevue/checkbox'
import Dialog from 'primevue/dialog'
import Message from 'primevue/message'
import Tag from 'primevue/tag'

const props = defineProps<{
  visible: boolean
  proveedor: Proveedor | null
}>()

const emit = defineEmits<{
  'update:visible': [value: boolean]
  saved: [proveedor: Proveedor]
}>()

const saving = ref(false)
const loading = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
const actual = ref<Proveedor | null>(null)
const ficha = ref<ProveedorFicha | null>(null)

const form = reactive({
  nombre: '',
  contacto: '',
  telefono: '',
  email: '',
  notas: '',
  activo: true,
})

const dialogVisible = computed({
  get: () => props.visible,
  set: (value: boolean) => emit('update:visible', value),
})

const title = computed(() => (actual.value ? `Ficha — ${actual.value.nombre}` : 'Ficha'))
const productos = computed(() => ficha.value?.items ?? [])

function apiError(e: unknown, fallback: string) {
  const data = (e as { response?: { data?: { message?: string; errors?: { errorMessage?: string }[] } } })
    ?.response?.data
  return data?.errors?.[0]?.errorMessage ?? data?.message ?? fallback
}

function catalogoDesdeFicha(data: ProveedorFicha): Proveedor {
  return {
    id: data.id,
    nombre: data.nombre,
    contacto: data.contacto,
    telefono: data.telefono,
    email: data.email,
    notas: data.notas,
    activo: data.activo,
  }
}

function fillForm(p: Proveedor) {
  form.nombre = p.nombre
  form.contacto = p.contacto ?? ''
  form.telefono = p.telefono ?? ''
  form.email = p.email ?? ''
  form.notas = p.notas ?? ''
  form.activo = p.activo
}

async function loadFicha(id: number) {
  loading.value = true
  try {
    const { data } = await proveedorService.getFicha(id)
    ficha.value = data
    actual.value = catalogoDesdeFicha(data)
    fillForm(actual.value)
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo cargar la ficha del proveedor.')
  } finally {
    loading.value = false
  }
}

async function save() {
  if (!actual.value || saving.value) return
  error.value = null
  success.value = null
  if (!form.nombre.trim()) {
    error.value = 'El nombre es obligatorio.'
    return
  }
  saving.value = true
  try {
    const email = form.email.trim()
    const mismoEmail = emailNormalizado(email) === emailNormalizado(actual.value.email)
    if (email && !mismoEmail) {
      try {
        const [{ data: cuentas }, { data: catalogo }] = await Promise.all([
          usuarioService.list(),
          proveedorService.list(),
        ])
        const ocupados = [
          ...cuentas.map((u) => u.email),
          ...catalogo.filter((p) => p.id !== actual.value!.id).map((p) => p.email),
        ]
        if (emailOcupado(email, ocupados)) {
          error.value = 'Ese email ya está cargado en el sistema.'
          return
        }
      } catch {
        // La API sigue siendo la fuente de verdad si no se puede consultar el listado.
      }
    }
    const telefono = form.telefono.trim()
    const mismoTelefono = telefonoClave(telefono) === telefonoClave(actual.value.telefono)
    if (telefonoClave(telefono) && !mismoTelefono) {
      try {
        const [{ data: fichas }, { data: catalogo }, { data: personal }] = await Promise.all([
          clienteService.list(),
          proveedorService.list(),
          empleadoService.list(),
        ])
        const ocupados = [
          ...fichas.map((c) => c.telefono),
          ...catalogo.filter((p) => p.id !== actual.value!.id).map((p) => p.telefono),
          ...personal.map((e) => e.telefono),
        ]
        if (telefonoOcupado(telefono, ocupados)) {
          error.value = 'Ese teléfono ya está registrado en la plataforma.'
          return
        }
      } catch {
        // La API sigue siendo la fuente de verdad si no se puede consultar el listado.
      }
    }
    const { data } = await proveedorService.update(actual.value.id, {
      nombre: form.nombre.trim(),
      contacto: form.contacto.trim() || null,
      telefono: form.telefono.trim() || null,
      email: form.email.trim() || null,
      notas: form.notas.trim() || null,
      activo: form.activo,
    })
    actual.value = data
    fillForm(data)
    if (ficha.value) {
      ficha.value = {
        ...ficha.value,
        nombre: data.nombre,
        contacto: data.contacto,
        telefono: data.telefono,
        email: data.email,
        notas: data.notas,
        activo: data.activo,
      }
    }
    success.value = 'Proveedor actualizado.'
    emit('saved', data)
  } catch (e: unknown) {
    error.value = apiError(e, 'No se pudo guardar el proveedor.')
  } finally {
    saving.value = false
  }
}

function cancelar() {
  if (actual.value) fillForm(actual.value)
  else if (props.proveedor) fillForm(props.proveedor)
  error.value = null
  success.value = null
  dialogVisible.value = false
}

watch(
  [() => props.visible, () => props.proveedor?.id],
  async ([visible, id]) => {
    if (!visible || !id || !props.proveedor) return
    error.value = null
    success.value = null
    actual.value = props.proveedor
    ficha.value = null
    fillForm(props.proveedor)
    await loadFicha(id)
  },
  { immediate: true },
)
</script>

<template>
  <Dialog
    v-model:visible="dialogVisible"
    :header="title"
    modal
    :style="{ width: 'min(560px, 95vw)' }"
  >
    <div class="ficha-dialog">
      <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
      <Message v-if="success" severity="success" :closable="true" @close="success = null">{{
        success
      }}</Message>

      <p v-if="actual" class="ficha-meta">
        <Tag value="Proveedor" />
        <Tag :value="actual.activo ? 'Activo' : 'Inactivo'" :severity="actual.activo ? 'success' : 'danger'" />
      </p>

      <form class="product-form" @submit.prevent="save">
        <label for="fichaProvNombre">Nombre</label>
        <InputText id="fichaProvNombre" v-model="form.nombre" class="w-full" required maxlength="100" />

        <label for="fichaProvContacto">Contacto</label>
        <InputText id="fichaProvContacto" v-model="form.contacto" class="w-full" maxlength="100" />

        <label for="fichaProvTelefono">Teléfono</label>
        <InputText id="fichaProvTelefono" v-model="form.telefono" class="w-full" maxlength="30" />

        <label for="fichaProvEmail">Email</label>
        <InputText id="fichaProvEmail" v-model="form.email" type="email" class="w-full" maxlength="150" />

        <label for="fichaProvNotas">Notas</label>
        <Textarea
          id="fichaProvNotas"
          v-model="form.notas"
          rows="2"
          class="w-full"
          auto-resize
          maxlength="300"
        />

        <div class="check-row">
          <Checkbox id="fichaProvActivo" v-model="form.activo" binary />
          <label for="fichaProvActivo">Activo</label>
        </div>

        <div class="form-actions ficha-prov-actions">
          <Button type="button" label="Cancelar" severity="secondary" class="btn-cancelar" @click="cancelar" />
          <Button type="submit" label="Guardar" :loading="saving" />
        </div>
      </form>

      <section class="ficha-readonly">
        <h3>Productos asociados</h3>
        <p v-if="loading" class="hint">Cargando productos…</p>
        <ul v-else-if="productos.length" class="productos-lista">
          <li v-for="item in productos" :key="item.stockItemId">{{ item.nombre }}</li>
        </ul>
        <p v-else class="hint">Sin productos asociados.</p>
      </section>
    </div>
  </Dialog>
</template>

<style scoped>
.ficha-dialog {
  display: flex;
  flex-direction: column;
  gap: 0.85rem;
}
.ficha-meta {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 0.4rem;
  margin: 0;
}
.ficha-readonly h3 {
  margin: 0.35rem 0 0.5rem;
  font-size: 1rem;
}
.productos-lista {
  margin: 0;
  padding-left: 1.2rem;
}
.hint {
  margin: 0;
  color: #57534e;
  font-size: 0.9rem;
}
.ficha-prov-actions {
  display: grid;
  grid-template-columns: 1fr 1fr;
  justify-content: stretch;
  gap: 0.65rem;
}
.ficha-prov-actions :deep(.p-button) {
  width: 100%;
  justify-content: center;
}
</style>
