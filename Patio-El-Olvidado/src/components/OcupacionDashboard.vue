<script setup lang="ts">
import Tag from 'primevue/tag'
import type { DisponibilidadAmbiente } from '../types/reserva'
import {
  etiquetaOcupacion,
  fechaLabelOcupacion,
  horaCortaOcupacion,
  nivelOcupacion,
  porcentajeOcupacion,
  severidadOcupacion,
} from '../utils/ocupacionAmbiente'

defineProps<{
  items: DisponibilidadAmbiente[]
  fecha: string
  hora: string
}>()
</script>

<template>
  <section class="ocupacion-dashboard" aria-label="Ocupación por ambiente">
    <header class="ocupacion-dashboard__header">
      <h2 class="ocupacion-dashboard__title">Ocupación por ambiente</h2>
      <p class="ocupacion-dashboard__meta">
        <span>{{ fechaLabelOcupacion(fecha) }}</span>
        <span class="ocupacion-dashboard__sep" aria-hidden="true">·</span>
        <span>desde {{ horaCortaOcupacion(hora) }}</span>
        <span class="ocupacion-dashboard__nota">(pico concurrente)</span>
      </p>
    </header>
    <div class="ocupacion-cards">
      <article
        v-for="item in items"
        :key="item.ambienteId"
        class="ocupacion-card"
        :class="`ocupacion-card--${nivelOcupacion(item)}`"
      >
        <div class="ocupacion-card__head">
          <h3 class="ocupacion-card__nombre">{{ item.ambienteNombre }}</h3>
          <Tag :value="etiquetaOcupacion(item)" :severity="severidadOcupacion(item)" />
        </div>
        <div class="ocupacion-card__numeros">
          <div class="ocupacion-card__stat">
            <span class="ocupacion-card__stat-val">{{ item.personasOcupadas }}</span>
            <span class="ocupacion-card__stat-lbl">ocupadas</span>
          </div>
          <div class="ocupacion-card__stat ocupacion-card__stat--centro">
            <span class="ocupacion-card__stat-val">/ {{ item.capacidadMaxima }}</span>
            <span class="ocupacion-card__stat-lbl">tope</span>
          </div>
          <div class="ocupacion-card__stat ocupacion-card__stat--derecha">
            <span class="ocupacion-card__stat-val">{{ item.capacidadDisponible }}</span>
            <span class="ocupacion-card__stat-lbl">cupo libre</span>
          </div>
        </div>
        <div
          class="ocupacion-bar"
          role="progressbar"
          :aria-valuenow="porcentajeOcupacion(item)"
          aria-valuemin="0"
          aria-valuemax="100"
          :aria-label="`Ocupación ${item.ambienteNombre}`"
        >
          <div class="ocupacion-bar__fill" :style="{ width: `${porcentajeOcupacion(item)}%` }" />
        </div>
        <p class="ocupacion-card__pct">{{ porcentajeOcupacion(item) }}% del tope ocupado</p>
      </article>
    </div>
  </section>
</template>

<style scoped>
.ocupacion-dashboard {
  margin: 0 0 1.25rem;
  padding: 1rem 1.1rem;
  background: var(--patio-panel-strong);
  border: 1px solid var(--patio-line);
  border-radius: 12px;
}

.ocupacion-dashboard__header {
  margin-bottom: 0.85rem;
}

.ocupacion-dashboard__title {
  margin: 0 0 0.25rem;
  font-family: var(--patio-font-display);
  font-size: 1rem;
  font-weight: 600;
  color: var(--patio-contrast);
}

.ocupacion-dashboard__meta {
  margin: 0;
  font-size: 0.9rem;
  color: var(--patio-muted);
}

.ocupacion-dashboard__sep {
  margin: 0 0.35rem;
}

.ocupacion-dashboard__nota {
  margin-left: 0.35rem;
  font-size: 0.85rem;
  color: var(--patio-disabled);
}

.ocupacion-cards {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 15rem), 1fr));
  gap: 0.75rem;
}

.ocupacion-card {
  padding: 0.85rem 1rem;
  background: var(--patio-panel);
  border: 1px solid var(--patio-line);
  border-radius: 10px;
  border-left-width: 4px;
}

.ocupacion-card--ok {
  border-left-color: var(--patio-success);
}

.ocupacion-card--warn {
  border-left-color: var(--patio-warn);
}

.ocupacion-card--danger {
  border-left-color: var(--patio-danger);
}

.ocupacion-card__head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 0.5rem;
  margin-bottom: 0.65rem;
}

.ocupacion-card__nombre {
  margin: 0;
  font-size: 0.95rem;
  font-weight: 700;
  color: var(--patio-contrast);
}

.ocupacion-card__numeros {
  display: grid;
  grid-template-columns: 1fr auto 1fr;
  gap: 0.35rem;
  margin-bottom: 0.65rem;
  align-items: end;
}

.ocupacion-card__stat {
  display: flex;
  flex-direction: column;
  gap: 0.1rem;
}

.ocupacion-card__stat--centro {
  text-align: center;
  color: var(--patio-muted);
}

.ocupacion-card__stat--derecha {
  text-align: right;
}

.ocupacion-card__stat-val {
  font-size: 1.15rem;
  font-weight: 700;
  line-height: 1.2;
  color: var(--patio-contrast);
}

.ocupacion-card__stat--centro .ocupacion-card__stat-val {
  font-size: 0.95rem;
  font-weight: 600;
}

.ocupacion-card__stat-lbl {
  font-size: 0.72rem;
  font-weight: 600;
  text-transform: uppercase;
  letter-spacing: 0.03em;
  color: var(--patio-muted);
}

.ocupacion-bar {
  height: 0.55rem;
  border-radius: 999px;
  background: color-mix(in srgb, var(--patio-line) 55%, var(--patio-panel-strong));
  overflow: hidden;
}

.ocupacion-bar__fill {
  height: 100%;
  border-radius: inherit;
  transition: width 0.25s ease;
}

.ocupacion-card--ok .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-success), color-mix(in srgb, var(--patio-success) 75%, #fff));
}

.ocupacion-card--warn .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-warn), color-mix(in srgb, var(--patio-warn) 80%, #fff));
}

.ocupacion-card--danger .ocupacion-bar__fill {
  background: linear-gradient(90deg, var(--patio-danger), color-mix(in srgb, var(--patio-danger) 78%, #fff));
}

.ocupacion-card__pct {
  margin: 0.4rem 0 0;
  font-size: 0.78rem;
  color: var(--patio-muted);
  text-align: right;
}
</style>