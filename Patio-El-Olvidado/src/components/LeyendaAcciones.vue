<script setup lang="ts">
defineProps<{
  items: { icon: string; label: string }[]
}>()
</script>

<template>
  <ul v-if="items.length" class="leyenda-acciones" aria-label="Acciones de la tabla">
    <li v-for="item in items" :key="`${item.icon}-${item.label}`">
      <i :class="item.icon" aria-hidden="true" />
      <span>{{ item.label }}</span>
    </li>
  </ul>
</template>
