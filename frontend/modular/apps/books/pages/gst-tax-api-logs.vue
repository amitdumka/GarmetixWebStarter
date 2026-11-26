<template>
  <section class="garmetix-page-stack">
    <div class="garmetix-dashboard-hero">
      <div class="flex flex-col gap-3 xl:flex-row xl:items-start xl:justify-between">
        <div>
          <p class="garmetix-dashboard-kicker">
            <UIcon name="i-lucide-list-checks" class="size-4" />
            GST & Taxes
          </p>
          <h2 class="garmetix-dashboard-title">GST API Logs</h2>
          <p class="garmetix-dashboard-subtitle">
            Every GSTIN lookup and provider test, with its result and duration. Secrets are never shown here. Visible to Admin and Owner only.
          </p>
        </div>
        <div class="flex flex-wrap items-end gap-2">
          <UFormField label="Delete logs older than">
            <USelect v-model="cleanupDays" :items="cleanupItems" class="w-36" />
          </UFormField>
          <UButton icon="i-lucide-trash-2" color="error" variant="soft" :loading="cleaning" @click="cleanup">Clean Up</UButton>
        </div>
      </div>
    </div>

    <UAlert v-if="error" color="warning" variant="subtle" icon="i-lucide-triangle-alert" :description="error" />
    <UAlert v-if="message" color="success" variant="subtle" icon="i-lucide-circle-check" :description="message" />

    <section class="garmetix-section-card">
      <h3 class="garmetix-panel-title mb-3">Filters</h3>
      <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <UFormField label="Provider"><USelect v-model="filters.providerId" :items="providerItems" class="w-full" /></UFormField>
        <UFormField label="Feature"><USelect v-model="filters.featureCode" :items="featureItems" class="w-full" /></UFormField>
        <UFormField label="Result"><USelect v-model="filters.result" :items="resultItems" class="w-full" /></UFormField>
        <UFormField label="From"><UInput v-model="filters.fromDate" type="date" class="w-full" /></UFormField>
        <UFormField label="To"><UInput v-model="filters.toDate" type="date" class="w-full" /></UFormField>
        <UFormField label="GSTIN"><UInput v-model="filters.gstin" class="w-full" @keyup.enter="refresh(true)" /></UFormField>
        <UFormField label="HSN"><UInput v-model="filters.hsnCode" class="w-full" @keyup.enter="refresh(true)" /></UFormField>
        <UFormField label="Invoice number"><UInput v-model="filters.invoice" class="w-full" @keyup.enter="refresh(true)" /></UFormField>
        <UFormField label="Error code"><UInput v-model="filters.errorCode" class="w-full" @keyup.enter="refresh(true)" /></UFormField>
        <div class="flex items-end">
          <UButton icon="i-lucide-search" :loading="loading" label="Apply" @click="refresh(true)" />
        </div>
      </div>
    </section>

    <section class="garmetix-section-card">
      <p class="mb-3 text-sm text-muted">{{ report?.total ?? 0 }} entries, {{ report?.failedCount ?? 0 }} failed</p>
      <div class="overflow-x-auto rounded-lg border border-default">
        <table class="w-full min-w-[1100px] text-left text-sm">
          <thead class="bg-muted/30 text-xs uppercase text-muted">
            <tr>
              <th v-for="heading in headings" :key="heading" class="whitespace-nowrap px-3 py-2 font-medium">{{ heading }}</th>
            </tr>
          </thead>
          <tbody class="divide-y divide-default">
            <tr v-for="row in report?.items ?? []" :key="row.id">
              <td class="whitespace-nowrap px-3 py-2">{{ formatDateTime(row.createdAt) }}</td>
              <td class="px-3 py-2">{{ row.providerName }}</td>
              <td class="whitespace-nowrap px-3 py-2">{{ row.featureCode }}</td>
              <td class="whitespace-nowrap px-3 py-2"><UBadge :color="row.isSuccess ? 'success' : 'error'" variant="subtle">{{ row.isSuccess ? 'Yes' : 'No' }}</UBadge></td>
              <td class="whitespace-nowrap px-3 py-2">{{ row.durationMs ?? '-' }} ms</td>
              <td class="whitespace-nowrap px-3 py-2">{{ reference(row) }}</td>
              <td class="whitespace-nowrap px-3 py-2">{{ row.errorCode || '-' }}</td>
              <td class="max-w-72 truncate px-3 py-2" :title="row.errorMessage || ''">{{ row.errorMessage || '-' }}</td>
              <td class="whitespace-nowrap px-3 py-2"><UButton size="xs" color="neutral" variant="soft" icon="i-lucide-eye" label="View Details" @click="openDetail(row.id)" /></td>
            </tr>
            <tr v-if="!report?.items.length">
              <td :colspan="headings.length" class="px-3 py-8 text-center text-muted">No log entries matched the selected filters.</td>
            </tr>
          </tbody>
        </table>
      </div>
      <div class="mt-3 flex items-center justify-between">
        <UButton icon="i-lucide-chevron-left" size="sm" variant="subtle" label="Previous" :disabled="filters.page <= 1" @click="changePage(filters.page - 1)" />
        <span class="text-sm text-muted">Page {{ filters.page }} / {{ totalPages }}</span>
        <UButton trailing-icon="i-lucide-chevron-right" size="sm" variant="subtle" label="Next" :disabled="filters.page >= totalPages" @click="changePage(filters.page + 1)" />
      </div>
    </section>

    <UModal v-model:open="detailOpen" title="Log Entry">
      <template #body>
        <dl v-if="detail" class="grid gap-2 text-sm sm:grid-cols-[140px_1fr]">
          <template v-for="field in detailFields" :key="field.label">
            <dt class="text-muted">{{ field.label }}</dt>
            <dd class="whitespace-pre-wrap break-words">{{ field.value }}</dd>
          </template>
        </dl>
      </template>
    </UModal>
  </section>
</template>

<script setup lang="ts">
import { toRows, useBooksApiClient, type ApiRecord } from '../utils/books-api'

useHead({ title: 'GST API Logs - Garmetix Books' })

const ALL = 'all'

interface LogRow {
  id: string
  createdAt: string
  providerName: string
  featureCode: string
  isSuccess: boolean
  durationMs: number | null
  gstin: string | null
  hsnCode: string | null
  invoiceNumber: string | null
  errorCode: string | null
  errorMessage: string | null
  requestMethod: string | null
  responseStatusCode: number | null
  requestUrl: string | null
  requestPayloadJson: string | null
  responsePayloadJson: string | null
}

interface LogPage {
  total: number
  failedCount: number
  items: LogRow[]
}

const { get, del } = useBooksApiClient()

const headings = ['Date/Time', 'Provider', 'Feature', 'Success', 'Duration', 'GSTIN / HSN / Invoice', 'Error Code', 'Error Message', 'Actions']
const loading = ref(false)
const cleaning = ref(false)
const error = ref('')
const message = ref('')
const report = ref<LogPage | null>(null)
const providers = ref<ApiRecord[]>([])
const featureCodes = ref<string[]>([])
const detail = ref<LogRow | null>(null)
const detailOpen = ref(false)
const cleanupDays = ref(90)
const cleanupItems = [
  { label: '30 days', value: 30 },
  { label: '90 days', value: 90 },
  { label: '180 days', value: 180 },
  { label: '1 year', value: 365 }
]
const resultItems = [
  { label: 'All results', value: ALL },
  { label: 'Success', value: 'true' },
  { label: 'Failed', value: 'false' }
]

const filters = reactive({ providerId: ALL, featureCode: ALL, result: ALL, fromDate: '', toDate: '', gstin: '', hsnCode: '', invoice: '', errorCode: '', page: 1, pageSize: 50 })

const providerItems = computed(() => [
  { label: 'All providers', value: ALL },
  ...providers.value.map(item => ({ label: String(item.providerName || 'Provider'), value: String(item.id) }))
])
const featureItems = computed(() => [
  { label: 'All features', value: ALL },
  ...[...new Set(['HEALTH_CHECK', ...featureCodes.value])].map(code => ({ label: code, value: code }))
])
const totalPages = computed(() => Math.max(1, Math.ceil((report.value?.total || 0) / filters.pageSize)))

const detailFields = computed(() => {
  const row = detail.value
  if (!row) return []
  return [
    { label: 'Date/Time', value: formatDateTime(row.createdAt) },
    { label: 'Provider', value: row.providerName },
    { label: 'Feature', value: row.featureCode },
    { label: 'Success', value: row.isSuccess ? 'Yes' : 'No' },
    { label: 'Duration', value: `${row.durationMs ?? '-'} ms` },
    { label: 'Reference', value: reference(row) },
    { label: 'Request', value: [row.requestMethod, row.requestUrl].filter(Boolean).join(' ') || '-' },
    { label: 'Response status', value: String(row.responseStatusCode ?? '-') },
    { label: 'Error code', value: row.errorCode || '-' },
    { label: 'Error message', value: row.errorMessage || '-' },
    { label: 'Request payload', value: row.requestPayloadJson || 'Not recorded' },
    { label: 'Response payload', value: row.responsePayloadJson || 'Not recorded' }
  ]
})

function reference(row: LogRow) {
  return [row.gstin, row.hsnCode, row.invoiceNumber].filter(Boolean).join(' / ') || '-'
}

function formatDateTime(value: string) {
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? '-' : date.toLocaleString('en-IN', { dateStyle: 'medium', timeStyle: 'medium' })
}

function queryString() {
  const query = new URLSearchParams({ page: String(filters.page), pageSize: String(filters.pageSize) })
  if (filters.providerId !== ALL) query.set('providerId', filters.providerId)
  if (filters.featureCode !== ALL) query.set('featureCode', filters.featureCode)
  if (filters.result !== ALL) query.set('success', filters.result)
  for (const key of ['fromDate', 'toDate', 'gstin', 'hsnCode', 'invoice', 'errorCode'] as const) {
    if (filters[key]) query.set(key, filters[key])
  }
  return query.toString()
}

async function refresh(resetPage = false) {
  if (resetPage) filters.page = 1
  loading.value = true
  error.value = ''
  try {
    report.value = await get<LogPage>(`/gst/api-logs?${queryString()}`)
  } catch (err) {
    error.value = err instanceof Error ? err.message : 'Failed to load the API logs.'
  } finally {
    loading.value = false
  }
}

function changePage(page: number) {
  filters.page = page
  refresh()
}

async function openDetail(id: string) {
  error.value = ''
  try {
    detail.value = await get<LogRow>(`/gst/api-logs/${id}`)
    detailOpen.value = true
  } catch (err) {
    error.value = err instanceof Error ? err.message : 'Failed to load the log entry.'
  }
}

async function cleanup() {
  if (!window.confirm(`Permanently delete GST API log entries older than ${cleanupDays.value} days? This cannot be undone.`)) return
  cleaning.value = true
  error.value = ''
  message.value = ''
  try {
    const result = await del<{ message: string }>(`/gst/api-logs/cleanup?olderThanDays=${cleanupDays.value}`)
    message.value = result.message
    await refresh(true)
  } catch (err) {
    error.value = err instanceof Error ? err.message : 'Failed to clean up the logs.'
  } finally {
    cleaning.value = false
  }
}

onMounted(async () => {
  try {
    providers.value = toRows(await get('/gst/providers'))
    const catalog = await get<{ featureCodes: string[] }>('/gst/providers/catalog')
    featureCodes.value = catalog.featureCodes || []
  } catch {
    // The filters still work without the pick lists.
  }
  await refresh()
})
</script>
