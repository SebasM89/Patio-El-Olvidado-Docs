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
      <div
        v-if="$slots.nav || $slots.primary || $slots.default"
        class="header-actions-group header-actions-page"
      >
        <template v-if="$slots.nav || $slots.primary">
          <div v-if="$slots.nav" class="header-actions-subgroup header-actions-nav">
            <slot name="nav" />
          </div>
          <div v-if="$slots.primary" class="header-actions-subgroup header-actions-primary">
            <slot name="primary" />
          </div>
        </template>
        <slot v-else />
      </div>
      <div class="header-actions-group header-actions-cliente">
        <AvisoPromocionCliente />
        <CarritoCliente />
      </div>
      <div class="header-actions-group header-actions-staff">
        <NotificacionCampana inline />
      </div>
    </div>
  </header>
</template>
