<script setup lang="ts">
withDefaults(
  defineProps<{
    variante?: 'marca' | 'nombre'
    tamano?: 'sm' | 'md' | 'lg'
  }>(),
  {
    variante: 'marca',
    tamano: 'md',
  },
)
</script>

<template>
  <img
    class="marca-local"
    :class="[`marca-${tamano}`, `marca-${variante}`]"
    :src="variante === 'nombre' ? '/fotos/Logo-Nombre-banner.jpg' : '/fotos/Logo.jpg'"
    alt="Patio El Olvidado"
  />
</template>
