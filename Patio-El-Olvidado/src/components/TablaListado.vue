<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import DataTable from 'primevue/datatable'

const props = withDefaults(
  defineProps<{
    value: unknown[]
    loading?: boolean
    dataKey?: string
    tableClass?: string
    rows?: number
    siemprePaginar?: boolean
  }>(),
  {
    loading: false,
    tableClass: 'menu-table',
    rows: 20,
    siemprePaginar: false,
  },
)

const first = ref(0)
const paginar = computed(() => props.siemprePaginar || props.value.length > props.rows)

watch(
  () => props.value,
  (rows) => {
    if (first.value >= rows.length) first.value = 0
  },
)

watch(
  () => [props.rows, props.siemprePaginar] as const,
  () => {
    first.value = 0
  },
)

function onPage(event: { first: number }) {
  first.value = event.first
}
</script>

<template>
  <DataTable
    :value="value"
    :loading="loading"
    :data-key="dataKey"
    striped-rows
    :class="tableClass"
    :paginator="paginar"
    :rows="rows"
    :first="first"
    paginator-template="PrevPageLink PageLinks NextPageLink"
    @page="onPage"
  >
    <slot />
    <template v-if="$slots.empty" #empty>
      <slot name="empty" />
    </template>
  </DataTable>
</template>
