<template>
  <section class="garmetix-page-stack">
    <div class="garmetix-dashboard-hero">
      <div class="flex flex-col gap-3 lg:flex-row lg:items-start lg:justify-between">
        <div>
          <p class="garmetix-kicker"><UIcon name="i-lucide-scan-barcode" class="size-4" /> Barcode printing</p>
          <h2 class="garmetix-dashboard-title">Barcodes And Labels</h2>
          <p class="garmetix-dashboard-subtitle">Search for stock and print price tag labels.</p>
        </div>
      </div>
    </div>

    <UAlert v-if="error" color="warning" variant="subtle" icon="i-lucide-triangle-alert" :description="error" />
    <UAlert v-if="message" color="success" variant="subtle" icon="i-lucide-circle-check" :description="message" />
    <UAlert v-if="warnings.length" color="warning" variant="subtle" icon="i-lucide-triangle-alert" :description="warnings.join(' ')" />

    <section class="grid gap-4 xl:grid-cols-[minmax(0,1.6fr)_minmax(320px,0.8fr)]">
      <div class="garmetix-section-card">
        <div class="mb-3 flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <h3 class="garmetix-panel-title">Search Stock</h3>
            <p class="garmetix-panel-subtitle">{{ products.length }} result(s)</p>
          </div>
          <div class="flex gap-2">
            <UInput v-model="search" icon="i-lucide-search" placeholder="Search by name or barcode..." class="sm:w-72" @keyup.enter="searchProducts" />
            <UButton icon="i-lucide-search" color="primary" :loading="loading" @click="searchProducts">Search</UButton>
          </div>
        </div>

        <AdminMasterTable :columns="searchColumns" :rows="searchRows" empty-text="Search for a product to begin.">
          <template #actions="{ row }">
            <UButton icon="i-lucide-plus" size="xs" color="neutral" variant="soft" @click="addToQueue(row)">Add</UButton>
          </template>
        </AdminMasterTable>
      </div>

      <aside class="garmetix-detail-panel">
        <div class="flex items-center justify-between gap-3">
          <h3 class="garmetix-panel-title">Print Queue</h3>
          <UBadge color="neutral" variant="subtle">{{ queue.length }} item(s)</UBadge>
        </div>

        <div v-if="queue.length === 0" class="mt-6 text-center text-sm text-muted">
          No products added to the print queue.
        </div>

        <div v-else class="mt-4 space-y-3">
          <div v-for="(item, index) in queue" :key="item.queueId" class="space-y-2 rounded-lg border border-default p-2">
            <div class="flex items-center justify-between gap-2">
              <div class="min-w-0 flex-1">
                <p class="truncate text-sm font-medium">{{ item.productName }}</p>
                <p class="truncate text-xs text-muted">{{ item.barcode }} - {{ formatIndianMoney(item.mrp) }}</p>
              </div>
              <div class="flex shrink-0 items-center gap-2">
                <UInput v-model.number="item.copies" aria-label="Copies" type="number" min="1" class="w-16" size="sm" />
                <UButton icon="i-lucide-trash-2" aria-label="Remove label" size="xs" color="error" variant="ghost" @click="removeFromQueue(index)" />
              </div>
            </div>
            <div v-if="tagLayout === 'royalwood'" class="grid grid-cols-2 gap-2">
              <UFormField label="Colour">
                <UInput v-model="item.colour" maxlength="14" size="sm" />
              </UFormField>
              <UFormField label="Size">
                <UInput v-model="item.size" maxlength="8" size="sm" />
              </UFormField>
              <UButton class="col-span-2 justify-self-start" icon="i-lucide-plus" size="xs" variant="ghost" @click="addVariant(item, index)">Add colour or size</UButton>
            </div>
          </div>

          <div class="space-y-3 border-t border-default pt-3">
            <label class="space-y-1 text-sm">
              <span class="text-muted">Tag layout</span>
              <USelect v-model="tagLayout" :items="tagLayoutItems" class="w-full" />
            </label>
            <label class="space-y-1 text-sm">
              <span class="text-muted">Label size</span>
              <USelect v-model="labelSize" :items="labelSizeItems" class="w-full" />
            </label>
            <label class="space-y-1 text-sm">
              <span class="text-muted">Print mode</span>
              <USelect v-model="printMode" :items="activePrintModes" class="w-full" />
            </label>
            <p v-if="printMode === 'weprint'" class="text-xs text-muted">Import the CSV into WePrint, then bind Barcode to a Code 128 barcode field.</p>
            <p v-if="printMode === 'browser'" class="text-xs text-muted">In the PDF print dialog, select LD0801 Label Printer, the matching roll size, and Actual size.</p>
            <UButton icon="i-lucide-printer" color="primary" block :loading="printing" :disabled="missingRoyalwoodVariant" @click="printLabels">
              {{ printMode === 'browser' ? 'Print' : 'Download' }} {{ totalCopies }} Label(s)
            </UButton>
          </div>
        </div>
      </aside>
    </section>
  </section>
</template>

<script setup lang="ts">
import { formatIndianMoney } from '@garmetix/shared-utils'
import { readNumber, readText, toRows, type ApiRecord, useAdminApiClient } from '../utils/admin-api'

useHead({ title: 'Barcodes - Garmetix Inventory' })

interface QueueItem {
  queueId: number
  stockId: string
  productId: string
  productName: string
  barcode: string
  hsnCode: string
  brand: string
  category: string
  colour: string
  size: string
  mrp: number
  copies: number
}

const { get, post, postFile } = useAdminApiClient()
const search = ref('')
const loading = ref(false)
const printing = ref(false)
const error = ref('')
const message = ref('')
const warnings = ref<string[]>([])
const products = ref<ApiRecord[]>([])
const queue = ref<QueueItem[]>([])
let nextQueueId = 0
const labelSize = ref('50x30')
const printMode = ref('browser')
const tagLayout = ref('standard')

const tagLayoutItems = [
  { label: 'Standard', value: 'standard' },
  { label: 'Royalwood Colour and Size', value: 'royalwood' }
]

const labelSizeItems = [
  { label: '50x30 mm', value: '50x30' },
  { label: '50x25 mm', value: '50x25' },
  { label: '50x50 mm', value: '50x50' }
]
const printModeItems = [
  { label: 'Print via Windows (USB)', value: 'browser' },
  { label: 'Download PDF', value: 'pdf' },
  { label: 'TSPL Download', value: 'tspl' }
]
const royalwoodPrintModes = [
  ...printModeItems,
  { label: 'WePrint / Seznik (CSV)', value: 'weprint' }
]
const activePrintModes = computed(() => tagLayout.value === 'royalwood' ? royalwoodPrintModes : printModeItems)
watch(tagLayout, () => { if (!activePrintModes.value.some(mode => mode.value === printMode.value)) printMode.value = 'browser' })

const searchRows = computed(() => products.value.map(item => ({
  id: readText(item, ['stockId'], ''),
  name: readText(item, ['productName']),
  barcode: readText(item, ['barcode']),
  mrp: formatIndianMoney(readNumber(item, ['mrp']))
})))
const searchColumns = [
  { key: 'name', label: 'Product Name' },
  { key: 'barcode', label: 'Barcode' },
  { key: 'mrp', label: 'MRP' }
]

const totalCopies = computed(() => queue.value.reduce((sum, item) => sum + (Number(item.copies) || 1), 0))
const missingRoyalwoodVariant = computed(() => tagLayout.value === 'royalwood' && queue.value.some(item => !item.colour.trim() || !item.size.trim()))

async function searchProducts() {
  if (!search.value.trim()) return
  loading.value = true
  error.value = ''
  try {
    products.value = toRows(await get<unknown>('price-tags/search', { query: search.value.trim(), take: 50 }))
  } catch (caught) {
    error.value = caught instanceof Error ? caught.message : 'Search failed.'
  } finally {
    loading.value = false
  }
}

function addToQueue(row: { id: string, name: string, barcode: string, mrp: string }) {
  const source = products.value.find(item => readText(item, ['stockId'], '') === row.id)
  if (!source) return

  const existing = queue.value.find(item => item.stockId === row.id)
  if (existing) {
    existing.copies += 1
    return
  }

  queue.value.push({
    queueId: nextQueueId++,
    stockId: readText(source, ['stockId'], ''),
    productId: readText(source, ['productId'], ''),
    productName: readText(source, ['productName']),
    barcode: readText(source, ['barcode']),
    hsnCode: readText(source, ['hsnCode'], ''),
    brand: readText(source, ['brand'], ''),
    category: readText(source, ['categoryName'], ''),
    colour: '',
    size: '',
    mrp: readNumber(source, ['mrp']),
    copies: 1
  })
  message.value = `${readText(source, ['productName'])} added to print queue.`
}

function addVariant(item: QueueItem, index: number) {
  queue.value.splice(index + 1, 0, { ...item, queueId: nextQueueId++, colour: '', size: '', copies: 1 })
}

function removeFromQueue(index: number) {
  queue.value.splice(index, 1)
}

async function printLabels() {
  if (queue.value.length === 0 || missingRoyalwoodVariant.value) return
  const printWindow = printMode.value === 'browser' ? window.open('', '_blank') : null
  printing.value = true
  error.value = ''
  message.value = ''
  warnings.value = []
  try {
    const printerLanguage = printMode.value === 'weprint' ? 'browser' : printMode.value
    const payload = {
      labelSize: labelSize.value,
      printerLanguage,
      layout: tagLayout.value,
      storeName: 'Garmetix',
      rows: queue.value.map(item => ({
        stockId: item.stockId || null,
        productId: item.productId || null,
        productName: item.productName,
        barcode: item.barcode,
        hsnCode: item.hsnCode || null,
        brand: item.brand || null,
        category: item.category || null,
        colour: item.colour || null,
        size: item.size || null,
        mrp: item.mrp,
        copies: Number(item.copies) || 1
      }))
    }

    if (printMode.value === 'browser' || printMode.value === 'pdf') {
      const pdf = await postFile('price-tags/pdf', payload)
      if (printWindow && !printWindow.closed) {
        const url = URL.createObjectURL(pdf)
        printWindow.opener = null
        printWindow.location.replace(url)
        const cleanup = window.setInterval(() => {
          if (!printWindow.closed) return
          window.clearInterval(cleanup)
          URL.revokeObjectURL(url)
        }, 2000)
        message.value = 'Labels opened in the PDF viewer. Select Print and choose LD0801 Label Printer.'
      } else {
        downloadFile(pdf, `price-tags-${labelSize.value}.pdf`)
        message.value = 'Label PDF downloaded.'
      }
      return
    }

    const res = await post<ApiRecord>('price-tags/prepare', payload)
    warnings.value = (res.warnings as string[] | undefined) ?? []
    message.value = `Prepared ${readNumber(res, ['labelCount'])} label(s).`

    if (printMode.value === 'weprint') {
      const labels = toRows(res.labels)
      if (labels.length) {
        const columns = ['Side Text', 'Heading', 'Item Name', 'Barcode', 'Colour', 'Size', 'Price']
        const records = labels.map(label => [
          'SAMRAT', `Royalwood ${readText(label, ['category'], '')}`.trim(),
          readText(label, ['productName'], '').replace(/^RW(?=\S)/i, 'RW '),
          readText(label, ['barcode'], ''), readText(label, ['colour'], ''),
          `SIZE ${readText(label, ['size'], '')}`, `Rs. ${readNumber(label, ['mrp'])} /-`
        ])
        const csv = [columns, ...records].map(row => row.map(value => {
          const safeValue = /^[=+\-@]/.test(value) ? `'${value}` : value
          return `"${safeValue.replaceAll('"', '""')}"`
        }).join(',')).join('\r\n')
        downloadLabels(csv, `royalwood-weprint-${labelSize.value}.csv`, 'text/csv;charset=utf-8')
      }
    } else if (printerLanguage === 'tspl') {
      const commands = readText(res, ['thermalCommands'], '')
      if (commands) downloadLabels(commands, 'tags.prn', 'text/plain')
    }
  } catch (caught) {
    printWindow?.close()
    error.value = caught instanceof Error ? caught.message : 'Print failed.'
  } finally {
    printing.value = false
  }
}

function downloadLabels(contents: string, filename: string, type: string) {
  downloadFile(new Blob([contents], { type }), filename)
}

function downloadFile(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  URL.revokeObjectURL(url)
}
</script>
