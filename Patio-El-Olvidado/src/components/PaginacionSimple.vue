<script setup lang="ts">
import { computed, watch } from 'vue'

const props = withDefaults(
  defineProps<{
    total: number
    first: number
    rows?: number
  }>(),
  {
    rows: 20,
  },
)

const emit = defineEmits<{
  'update:first': [value: number]
}>()

const paginar = computed(() => props.total > props.rows)
const totalPaginas = computed(() => Math.max(1, Math.ceil(props.total / props.rows)))
const paginaActual = computed(() => Math.floor(props.first / props.rows) + 1)

watch(
  () => props.total,
  (total) => {
    if (props.first >= total) emit('update:first', 0)
  },
)

function ir(pagina: number) {
  const destino = Math.min(Math.max(1, pagina), totalPaginas.value)
  emit('update:first', (destino - 1) * props.rows)
}
</script>

<template>
  <nav v-if="paginar" class="paginacion-simple" aria-label="Paginación">
    <button type="button" :disabled="paginaActual <= 1" @click="ir(paginaActual - 1)">
      Anterior
    </button>
    <button
      v-for="pagina in totalPaginas"
      :key="pagina"
      type="button"
      :class="{ activa: pagina === paginaActual }"
      :aria-current="pagina === paginaActual ? 'page' : undefined"
      @click="ir(pagina)"
    >
      {{ pagina }}
    </button>
    <button type="button" :disabled="paginaActual >= totalPaginas" @click="ir(paginaActual + 1)">
      Siguiente
    </button>
  </nav>
</template>
