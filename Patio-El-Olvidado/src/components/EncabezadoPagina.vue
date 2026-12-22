<script setup lang="ts">
import NotificacionCampana from './NotificacionCampana.vue'
import CarritoCliente from './CarritoCliente.vue'
import AvisoPromocionCliente from './AvisoPromocionCliente.vue'

defineProps<{
  titulo: string
}>()
</script>

<template>
  <header class="menu-header">
    <div class="menu-header-copy">
      <h1>{{ titulo }}</h1>
      <slot name="descripcion" />
    </div>
    <div class="header-actions">
      <slot />
      <AvisoPromocionCliente />
      <CarritoCliente />
      <NotificacionCampana inline />
    </div>
  </header>
</template>
