<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import DataTable from 'primevue/datatable'

const props = withDefaults(
  defineProps<{
    value: unknown[]
    loading?: boolean
    dataKey?: string
    tableClass?: string
  }>(),
  {
    loading: false,
    tableClass: 'menu-table',
  },
)

const first = ref(0)
const paginar = computed(() => props.value.length > 20)

watch(
  () => props.value,
  (rows) => {
    if (first.value >= rows.length) first.value = 0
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
    :rows="20"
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
