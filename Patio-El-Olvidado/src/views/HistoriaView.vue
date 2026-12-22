<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { useAuthStore } from '../stores/auth'
import { historiaService } from '../services/historiaService'
import type { Historia } from '../types/historia'
import Button from 'primevue/button'
import InputText from 'primevue/inputtext'
import Textarea from 'primevue/textarea'
import Message from 'primevue/message'
import EncabezadoPagina from '../components/EncabezadoPagina.vue'
import { parseHistoriaTexto, type BloqueHistoria } from '../utils/parseHistoriaTexto'

type SeccionHistoria = { titulo: string; bloques: BloqueHistoria[] }

const auth = useAuthStore()
const esAdmin = computed(() => auth.rol === 'Admin')

const historia = ref<Historia | null>(null)
const loading = ref(false)
const guardando = ref(false)
const error = ref<string | null>(null)
const noConfigurada = ref(false)
const validacion = ref<string[]>([])
const success = ref<string | null>(null)

const form = reactive({
  titulo: '',
  texto: '',
})

const bloquesHistoria = computed(() =>
  historia.value ? parseHistoriaTexto(historia.value.texto) : [],
)

const seccionesHistoria = computed((): SeccionHistoria[] => {
  const secciones: SeccionHistoria[] = []
  let titulo = ''
  let bloques: BloqueHistoria[] = []

  const cerrar = () => {
    if (!titulo && !bloques.length) return
    secciones.push({ titulo, bloques: [...bloques] })
    titulo = ''
    bloques = []
  }

  for (const bloque of bloquesHistoria.value) {
    if (bloque.tipo === 'titulo') {
      cerrar()
      titulo = bloque.texto
    } else {
      bloques.push(bloque)
    }
  }
  cerrar()
  return secciones
})

function apiMessage(e: unknown, fallback: string) {
  return (e as { response?: { data?: { message?: string } } })?.response?.data?.message ?? fallback
}

function mensajesValidacion(e: unknown): string[] {
  const errors = (e as { response?: { data?: { errors?: { errorMessage?: string }[] } } })
    ?.response?.data?.errors
  const mensajes = (errors ?? [])
    .map((item) => item.errorMessage)
    .filter((item): item is string => Boolean(item))
  return mensajes.length ? mensajes : [apiMessage(e, 'Revisá título y texto.')]
}

function aplicarFormulario(data: Historia) {
  form.titulo = data.titulo
  form.texto = data.texto
}

async function load() {
  loading.value = true
  error.value = null
  noConfigurada.value = false
  validacion.value = []
  try {
    const { data } = await historiaService.get()
    historia.value = data
    aplicarFormulario(data)
  } catch (e: unknown) {
    historia.value = null
    const status = (e as { response?: { status?: number } })?.response?.status
    if (status === 404) {
      noConfigurada.value = true
      return
    }
    error.value = apiMessage(e, 'No se pudo cargar la historia.')
  } finally {
    loading.value = false
  }
}

async function guardar() {
  if (!esAdmin.value || !historia.value) return
  guardando.value = true
  error.value = null
  validacion.value = []
  success.value = null
  try {
    const { data } = await historiaService.update({
      titulo: form.titulo,
      texto: form.texto,
    })
    historia.value = data
    aplicarFormulario(data)
    success.value = 'Historia actualizada.'
  } catch (e: unknown) {
    const status = (e as { response?: { status?: number } })?.response?.status
    if (status === 400) {
      validacion.value = mensajesValidacion(e)
      return
    }
    if (status === 404) {
      historia.value = null
      noConfigurada.value = true
      return
    }
    error.value = apiMessage(e, 'No se pudo guardar la historia.')
  } finally {
    guardando.value = false
  }
}

onMounted(load)
</script>

<template>
  <div class="menu-page">
    <EncabezadoPagina titulo="Historia">
      <template #descripcion>
        <p>Texto único del restaurante</p>
      </template>
      <RouterLink to="/dashboard" class="back-link">← Menú principal</RouterLink>
    </EncabezadoPagina>

    <p v-if="loading">Cargando…</p>
    <Message v-if="error" severity="error" :closable="true" @close="error = null">{{ error }}</Message>
    <Message v-if="noConfigurada" severity="warn">Historia no configurada</Message>
    <Message v-if="success" severity="success" :closable="true" @close="success = null">{{ success }}</Message>
    <Message
      v-for="(mensaje, indice) in validacion"
      :key="indice"
      severity="error"
    >
      {{ mensaje }}
    </Message>

    <article v-if="historia" class="historia-contenido">
      <header class="historia-encabezado">
        <h2 class="historia-titulo-principal">{{ historia.titulo }}</h2>
      </header>
      <section
        v-for="(seccion, indiceSeccion) in seccionesHistoria"
        :key="indiceSeccion"
        class="historia-seccion-panel"
      >
        <h3 v-if="seccion.titulo" class="historia-seccion">{{ seccion.titulo }}</h3>
        <template v-for="(bloque, indice) in seccion.bloques" :key="indice">
          <figure v-if="bloque.tipo === 'imagen'" class="historia-figura">
            <img :src="bloque.src" :alt="bloque.alt || 'Patio El Olvidado'" loading="lazy" />
            <figcaption v-if="bloque.alt">{{ bloque.alt }}</figcaption>
          </figure>
          <p v-else class="historia-texto">{{ bloque.texto }}</p>
        </template>
      </section>
    </article>

    <form v-if="esAdmin && historia" class="product-form historia-form" @submit.prevent="guardar">
      <label for="historia-titulo">Título</label>
      <InputText id="historia-titulo" v-model="form.titulo" class="w-full" />

      <label for="historia-texto">Texto</label>
      <p class="historia-formato-hint">
        Secciones con <code># título</code>, párrafos separados por línea vacía e imágenes con
        <code>[img:/fotos/archivo.jpg|leyenda]</code>.
      </p>
      <Textarea id="historia-texto" v-model="form.texto" class="w-full" rows="8" auto-resize />

      <div class="form-actions">
        <Button type="submit" label="Guardar" icon="pi pi-save" :loading="guardando" />
      </div>
    </form>
  </div>
</template>

<style scoped>
.historia-contenido {
  max-width: 46rem;
  margin: 0 auto 1.5rem;
  text-align: center;
}

.historia-encabezado {
  margin-bottom: 1.25rem;
  padding: 1.35rem 1.5rem;
  background: var(--patio-panel-strong);
  border: 1px solid var(--patio-line);
  border-radius: 14px;
  box-shadow: 0 2px 12px color-mix(in srgb, var(--patio-ink) 8%, transparent);
}

.historia-titulo-principal {
  margin: 0;
  font-family: var(--patio-font-display);
  font-size: clamp(1.35rem, 3.5vw, 1.75rem);
  font-weight: 600;
  letter-spacing: 0.06em;
  line-height: 1.35;
  color: var(--patio-contrast);
}

.historia-seccion-panel {
  margin-bottom: 1rem;
  padding: 1.15rem 1.35rem 1.25rem;
  background: color-mix(in srgb, var(--patio-panel) 94%, var(--patio-panel-strong));
  border: 1px solid var(--patio-line);
  border-radius: 12px;
}

.historia-seccion-panel:last-child {
  margin-bottom: 0;
}

.historia-seccion {
  margin: 0 0 0.85rem;
  padding-bottom: 0.5rem;
  font-family: var(--patio-font-display);
  font-size: 1.15rem;
  font-weight: 600;
  letter-spacing: 0.05em;
  color: var(--patio-primary);
  border-bottom: 1px solid color-mix(in srgb, var(--patio-gold) 45%, var(--patio-line));
}

.historia-texto {
  margin: 0 auto 0.85rem;
  max-width: 38rem;
  font-size: 1.05rem;
  line-height: 1.65;
  color: var(--patio-text);
}

.historia-texto:last-child {
  margin-bottom: 0;
}

.historia-figura {
  margin: 1rem auto 0.85rem;
  text-align: center;
}

.historia-figura img {
  display: block;
  width: 100%;
  max-width: 40rem;
  margin: 0 auto;
  border-radius: 10px;
  border: 1px solid var(--patio-line);
  object-fit: cover;
  max-height: 24rem;
  box-shadow: 0 4px 16px color-mix(in srgb, var(--patio-ink) 12%, transparent);
}

.historia-figura figcaption {
  margin-top: 0.45rem;
  font-size: 0.92rem;
  font-style: italic;
  color: var(--patio-muted);
}

.historia-formato-hint {
  margin: 0 0 0.5rem;
  font-size: 0.88rem;
  color: var(--patio-muted, #6b7280);
  line-height: 1.4;
}

.historia-form {
  background: var(--patio-panel);
  border: 1px solid var(--patio-line);
  border-radius: 12px;
  padding: 1.25rem 1.5rem;
}
</style>
