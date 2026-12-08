<template>
  <section class="garmetix-page-stack">
    <div class="garmetix-dashboard-hero">
      <div class="flex flex-col gap-3 lg:flex-row lg:items-start lg:justify-between">
        <div>
          <p class="garmetix-kicker"><UIcon name="i-lucide-history" class="size-4" /> Inventory intelligence</p>
          <h2 class="garmetix-dashboard-title">Stock / Product History</h2>
          <p class="garmetix-dashboard-subtitle">
            What was purchased, what was sold and what is in stock, product by product. Purchase and sold values are the invoice amounts
            (net of returns and cancelled bills); profit or loss is the sold value less the stock cost of what was sold.
            Click a product for its dated transactions.
          </p>
        </div>
        <div class="flex flex-wrap items-center gap-2">
          <UButton icon="i-lucide-refresh-cw" color="neutral" variant="soft" :loading="loading" @click="load">Refresh</UButton>
          <UButton icon="i-lucide-download" color="primary" variant="soft" :disabled="!rows.length" @click="exportListCsv">Export CSV</UButton>
        </div>
      </div>
    </div>

    <UAlert v-if="error" color="error" variant="subtle" icon="i-lucide-triangle-alert" :description="error" />

    <section class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
      <UCard :ui="{ body: 'p-4' }">
        <p class="text-xs font-medium uppercase text-muted">Purchased</p>
        <p class="mt-1 text-xl font-semibold">{{ qty(readNumber(data, ['purchasedQuantity'])) }}</p>
        <p class="mt-1 text-xs text-muted">{{ money(readNumber(data, ['purchaseValue'])) }}</p>
      </UCard>
      <UCard :ui="{ body: 'p-4' }">
        <p class="text-xs font-medium uppercase text-muted">Sold</p>
        <p class="mt-1 text-xl font-semibold">{{ qty(readNumber(data, ['soldQuantity'])) }}</p>
        <p class="mt-1 text-xs text-muted">{{ money(readNumber(data, ['soldValue'])) }}</p>
      </UCard>
      <UCard :ui="{ body: 'p-4' }">
        <p class="text-xs font-medium uppercase text-muted">Current Stock</p>
        <p class="mt-1 text-xl font-semibold">{{ qty(readNumber(data, ['currentQuantity'])) }}</p>
        <p class="mt-1 text-xs text-muted">{{ money(readNumber(data, ['stockValue'])) }} at cost</p>
      </UCard>
      <UCard :ui="{ body: 'p-4' }">
        <p class="text-xs font-medium uppercase text-muted">Profit / Loss</p>
        <p class="mt-1 text-xl font-semibold" :class="profitClass(readNumber(data, ['profitOrLoss']))">{{ money(readNumber(data, ['profitOrLoss'])) }}</p>
        <p class="mt-1 text-xs text-muted">{{ readNumber(data, ['total']) }} product(s)</p>
      </UCard>
    </section>

    <section class="garmetix-section-card space-y-3">
      <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
        <label class="space-y-1 text-sm">
          <span class="text-muted">Store</span>
          <USelect v-model="storeId" :items="storeItems" class="w-full" />
        </label>
        <label class="space-y-1 text-sm">
          <span class="text-muted">Category</span>
          <USelect v-model="categoryId" :items="categoryItems" class="w-full" />
        </label>
        <label class="space-y-1 text-sm">
          <span class="text-muted">Brand</span>
          <USelect v-model="brandName" :items="brandItems" class="w-full" />
        </label>
        <label class="space-y-1 text-sm">
          <span class="text-muted">From</span>
          <UInput v-model="fromDate" type="date" class="w-full" />
        </label>
        <label class="space-y-1 text-sm">
          <span class="text-muted">To</span>
          <UInput v-model="toDate" type="date" class="w-full" />
        </label>
      </div>
      <div class="flex flex-col gap-3 sm:flex-row sm:items-end">
        <label class="min-w-0 flex-1 space-y-1 text-sm">
          <span class="text-muted">Search <span class="text-xs">(type at least {{ MIN_SEARCH_CHARACTERS }} characters)</span></span>
          <UInput v-model="search" icon="i-lucide-search" placeholder="Product name or barcode" class="w-full" @keyup.enter="searchNow" />
        </label>
        <div class="flex gap-2">
          <UButton icon="i-lucide-filter" color="primary" variant="soft" :loading="loading" @click="applyFilters">Apply</UButton>
          <UButton icon="i-lucide-x" color="neutral" variant="ghost" @click="clearFilters">Clear</UButton>
        </div>
      </div>
      <p class="text-xs text-muted">
        With no dates this is the whole history. With dates, "Opening" is the stock already held on the From date.
      </p>
    </section>

    <section class="garmetix-section-card">
      <div class="overflow-x-auto">
        <table class="min-w-full text-sm">
          <thead>
            <tr class="border-b border-default text-left text-xs uppercase text-muted">
              <th v-for="column in columns" :key="column.key" class="whitespace-nowrap px-3 py-2" :class="column.numeric ? 'text-right' : ''">
                <button v-if="column.sort" type="button" class="inline-flex items-center gap-1 uppercase hover:text-highlighted" @click="sortBy(column.sort)">
                  {{ column.label }}
                  <UIcon v-if="sort === column.sort" :name="descending ? 'i-lucide-arrow-down' : 'i-lucide-arrow-up'" class="size-3" />
                </button>
                <span v-else>{{ column.label }}</span>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr v-if="!rows.length">
              <td :colspan="columns.length" class="px-3 py-8 text-center text-muted">{{ loading ? 'Loading...' : 'No products match these filters.' }}</td>
            </tr>
            <tr
              v-for="row in rows"
              :key="row.productId"
              class="cursor-pointer border-b border-default/60 hover:bg-muted/30"
              tabindex="0"
              @click="openDetail(row)"
              @keyup.enter="openDetail(row)"
            >
              <td class="px-3 py-2 font-medium">{{ row.productName }}</td>
              <td class="whitespace-nowrap px-3 py-2 text-muted">{{ row.barcode }}</td>
              <td class="px-3 py-2 text-right">{{ qty(row.openingQuantity) }}</td>
              <td class="px-3 py-2 text-right">{{ qty(row.purchasedQuantity) }}</td>
              <td class="px-3 py-2 text-right">{{ qty(row.soldQuantity) }}</td>
              <td class="px-3 py-2 text-right text-muted">{{ qty(row.otherQuantity) }}</td>
              <td class="px-3 py-2 text-right font-semibold">{{ qty(row.currentQuantity) }}</td>
              <td class="whitespace-nowrap px-3 py-2 text-right">{{ money(row.purchaseValue) }}</td>
              <td class="whitespace-nowrap px-3 py-2 text-right">{{ money(row.soldValue) }}</td>
              <td class="whitespace-nowrap px-3 py-2 text-right">{{ money(row.stockValue) }}</td>
              <td class="whitespace-nowrap px-3 py-2 text-right font-semibold" :class="profitClass(row.profitOrLoss)">{{ money(row.profitOrLoss) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="total" class="mt-3 flex flex-col gap-2 text-sm text-muted sm:flex-row sm:items-center sm:justify-between">
        <p>Showing {{ rows.length }} of {{ total }} product(s)</p>
        <div class="flex items-center gap-2">
          <USelect v-model="pageSize" :items="pageSizeItems" class="w-28" />
          <UButton size="xs" color="neutral" variant="soft" icon="i-lucide-chevron-left" :disabled="page <= 1" @click="page--">Prev</UButton>
          <span>{{ page }} / {{ totalPages }}</span>
          <UButton size="xs" color="neutral" variant="soft" icon="i-lucide-chevron-right" :disabled="page >= totalPages" @click="page++">Next</UButton>
        </div>
      </div>
    </section>

    <USlideover v-model:open="detailOpen" :title="detailTitle" :ui="{ content: 'w-full max-w-7xl' }">
      <template #body>
        <UAlert v-if="detailError" color="error" variant="subtle" icon="i-lucide-triangle-alert" :description="detailError" class="mb-3" />
        <p v-if="detailLoading" class="text-sm text-muted">Loading transactions...</p>
        <div v-else-if="detail" class="space-y-4">
          <div v-if="detailProduct" class="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <UCard :ui="{ body: 'p-3' }"><p class="text-xs text-muted">Purchased</p><p class="text-lg font-semibold">{{ qty(detailProduct.purchasedQuantity) }}</p><p class="text-xs text-muted">{{ money(detailProduct.purchaseValue) }}</p></UCard>
            <UCard :ui="{ body: 'p-3' }"><p class="text-xs text-muted">Sold</p><p class="text-lg font-semibold">{{ qty(detailProduct.soldQuantity) }}</p><p class="text-xs text-muted">{{ money(detailProduct.soldValue) }}</p></UCard>
            <UCard :ui="{ body: 'p-3' }"><p class="text-xs text-muted">Current Stock</p><p class="text-lg font-semibold">{{ qty(detailProduct.currentQuantity) }}</p><p class="text-xs text-muted">{{ money(detailProduct.stockValue) }} at cost</p></UCard>
            <UCard :ui="{ body: 'p-3' }"><p class="text-xs text-muted">Profit / Loss</p><p class="text-lg font-semibold" :class="profitClass(detailProduct.profitOrLoss)">{{ money(detailProduct.profitOrLoss) }}</p><p class="text-xs text-muted">sold value less stock cost</p></UCard>
          </div>

          <details class="rounded-lg border border-default bg-muted/20 p-3 text-sm">
            <summary class="cursor-pointer font-medium">How to read these columns (why Value and Stock Value differ)</summary>
            <ul class="mt-2 list-disc space-y-1 pl-5 text-muted">
              <li><b>Value</b> is what the invoice says for this line: quantity x rate after the line discount, GST included. It is a per-transaction figure.</li>
              <li><b>Stock Change</b> is how much the stock value moved because of this transaction. <b>Stock Value</b> is the whole stock on hand after it (balance x average cost), so it keeps adding up row after row; it is not the value of this row.</li>
              <li><b>Purchase:</b> stock is valued at the entered cost price x quantity <i>before</i> the line discount, so Stock Change can be higher than Value by the discount. Freight is never part of the stock cost.</li>
              <li><b>Sale:</b> stock leaves at the average cost, the invoice is at the selling price. Value less Stock Change is the profit shown in Profit / Loss. Profit is worked on GST-inclusive amounts on both sides (stock cost and sale value both include GST).</li>
              <li><b>Sale return, cancelled sale, purchase return:</b> stock moves back or out at cost, and Profit / Loss reverses the original sale.</li>
              <li><b>Rate</b> is Value divided by quantity (after discount). <b>Cost/unit</b> is the rate the stock ledger used. <b>MRP</b> is the printed price on the line.</li>
            </ul>
          </details>

          <div class="flex flex-wrap items-center justify-between gap-2">
            <p class="text-sm text-muted">{{ detailRows.length }} transaction(s), {{ newestFirst ? 'newest' : 'oldest' }} first. Balance is the stock after each transaction. Click a document number to open it.</p>
            <div class="flex gap-2">
              <UButton size="xs" :color="detailView === 'blocks' ? 'primary' : 'neutral'" variant="soft" icon="i-lucide-layout-list" @click="detailView = 'blocks'">Blocks</UButton>
              <UButton size="xs" :color="detailView === 'table' ? 'primary' : 'neutral'" variant="soft" icon="i-lucide-table" @click="detailView = 'table'">Table</UButton>
              <UButton size="xs" color="neutral" variant="soft" icon="i-lucide-arrow-down-up" @click="newestFirst = !newestFirst">Reverse order</UButton>
              <UButton size="xs" color="neutral" variant="soft" icon="i-lucide-download" :disabled="!detailRows.length" @click="exportDetailCsv">Export CSV</UButton>
            </div>
          </div>

          <div v-if="detailView === 'blocks'" class="space-y-3">
            <p v-if="!detailRows.length" class="rounded-lg border border-default px-3 py-6 text-center text-sm text-muted">No transactions found.</p>
            <article v-for="row in detailRows" :key="row.id" class="overflow-hidden rounded-lg border border-default">
              <header class="flex flex-wrap items-center justify-between gap-2 border-b border-default bg-muted/30 px-3 py-2">
                <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
                  <UBadge :color="row.color" variant="soft" size="sm">{{ row.label }}</UBadge>
                  <span class="text-sm font-medium">{{ row.date }}</span>
                  <button v-if="row.documentKind" type="button" class="inline-flex items-center gap-1 text-sm font-medium text-primary underline-offset-2 hover:underline" :title="`Open ${row.document}`" @click="openDocument(row)">
                    <UIcon name="i-lucide-file-text" class="size-4" />{{ row.document }}
                  </button>
                  <span v-else class="text-sm text-muted">{{ row.document || 'No document' }}</span>
                </div>
                <div class="flex items-center gap-4 text-sm">
                  <span v-if="row.qtyIn" class="text-success">In <b>{{ qty(row.qtyIn) }}</b></span>
                  <span v-if="row.qtyOut" class="text-warning">Out <b>{{ qty(row.qtyOut) }}</b></span>
                  <span>Balance <b>{{ qty(row.balance) }}</b></span>
                </div>
              </header>
              <dl class="grid grid-cols-2 gap-x-4 gap-y-3 px-3 py-3 sm:grid-cols-4 lg:grid-cols-7">
                <div><dt class="text-xs text-muted">MRP</dt><dd class="text-sm font-medium">{{ row.mrp ? money(row.mrp) : '-' }}</dd></div>
                <div><dt class="text-xs text-muted">Rate</dt><dd class="text-sm font-medium">{{ row.rate === null ? '-' : money(row.rate) }}</dd></div>
                <div><dt class="text-xs text-muted">Value</dt><dd class="text-sm font-semibold">{{ money(row.value) }}</dd></div>
                <div><dt class="text-xs text-muted">Cost / unit</dt><dd class="text-sm font-medium">{{ money(row.stockCost) }}</dd></div>
                <div><dt class="text-xs text-muted">Stock change</dt><dd class="text-sm font-medium" :class="row.stockChange < 0 ? 'text-error' : ''">{{ money(row.stockChange) }}</dd></div>
                <div><dt class="text-xs text-muted">Stock value</dt><dd class="text-sm font-medium">{{ money(row.stockValue) }}</dd></div>
                <div><dt class="text-xs text-muted">Profit / Loss</dt><dd class="text-sm font-semibold" :class="profitClass(row.profit)">{{ row.profit ? money(row.profit) : '-' }}</dd></div>
              </dl>
              <p v-if="row.note" class="flex items-start gap-2 border-t border-default bg-warning/10 px-3 py-2 text-xs text-warning">
                <UIcon name="i-lucide-info" class="mt-0.5 size-4 shrink-0" />{{ row.note }}
              </p>
            </article>
          </div>

          <div v-else class="overflow-x-auto">
            <table class="min-w-full text-sm">
              <thead>
                <tr class="border-b border-default text-left text-xs uppercase text-muted">
                  <th class="px-2 py-2">Date</th>
                  <th class="px-2 py-2">Transaction</th>
                  <th class="px-2 py-2">Document</th>
                  <th class="px-2 py-2 text-right">In</th>
                  <th class="px-2 py-2 text-right">Out</th>
                  <th class="px-2 py-2 text-right">Balance</th>
                  <th class="px-2 py-2 text-right">MRP</th>
                  <th class="px-2 py-2 text-right">Rate</th>
                  <th class="px-2 py-2 text-right">Value</th>
                  <th class="px-2 py-2 text-right">Cost/unit</th>
                  <th class="px-2 py-2 text-right">Stock Change</th>
                  <th class="px-2 py-2 text-right">Stock Value</th>
                  <th class="px-2 py-2 text-right">Profit / Loss</th>
                </tr>
              </thead>
              <tbody>
                <tr v-if="!detailRows.length"><td colspan="13" class="px-2 py-6 text-center text-muted">No transactions found.</td></tr>
                <tr v-for="row in detailRows" :key="row.id" class="border-b border-default/60 align-top">
                  <td class="whitespace-nowrap px-2 py-2">{{ row.date }}</td>
                  <td class="px-2 py-2"><UBadge :color="row.color" variant="soft" size="xs">{{ row.label }}</UBadge></td>
                  <td class="whitespace-nowrap px-2 py-2">
                    <button v-if="row.documentKind" type="button" class="font-medium text-primary underline-offset-2 hover:underline" :title="`Open ${row.document}`" @click="openDocument(row)">{{ row.document }}</button>
                    <span v-else class="text-muted">{{ row.document || '-' }}</span>
                  </td>
                  <td class="px-2 py-2 text-right">{{ row.qtyIn ? qty(row.qtyIn) : '' }}</td>
                  <td class="px-2 py-2 text-right">{{ row.qtyOut ? qty(row.qtyOut) : '' }}</td>
                  <td class="px-2 py-2 text-right font-semibold">{{ qty(row.balance) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right text-muted">{{ row.mrp ? money(row.mrp) : '' }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ row.rate === null ? '' : money(row.rate) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(row.value) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right text-muted">{{ money(row.stockCost) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">
                    <span :class="row.stockChange < 0 ? 'text-error' : ''">{{ money(row.stockChange) }}</span>
                    <p v-if="row.note" class="mt-0.5 w-44 whitespace-normal text-right text-xs text-warning" :title="row.note">{{ row.note }}</p>
                  </td>
                  <td class="whitespace-nowrap px-2 py-2 text-right text-muted">{{ money(row.stockValue) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right" :class="profitClass(row.profit)">{{ row.profit ? money(row.profit) : '' }}</td>
                </tr>
              </tbody>
            </table>
          </div>
          <p class="text-xs text-muted">
            Profit / Loss shows on sale, sale-return and cancelled-sale rows only. All amounts include GST, the way the invoices and the stock ledger carry them.
          </p>
        </div>
      </template>
    </USlideover>

    <UModal v-model:open="docOpen" :title="docTitle" :ui="{ content: 'w-[calc(100vw-2rem)] sm:max-w-5xl' }">
      <template #body>
        <UAlert v-if="docError" color="error" variant="subtle" icon="i-lucide-triangle-alert" :description="docError" class="mb-3" />
        <p v-if="docLoading" class="text-sm text-muted">Loading document...</p>
        <div v-else-if="doc" class="space-y-3">
          <div class="grid gap-2 text-sm sm:grid-cols-3">
            <div v-for="field in docHeader" :key="field.label"><p class="text-xs text-muted">{{ field.label }}</p><p class="font-medium">{{ field.value }}</p></div>
          </div>
          <div class="overflow-x-auto">
            <table class="min-w-full text-sm">
              <thead>
                <tr class="border-b border-default text-left text-xs uppercase text-muted">
                  <th class="px-2 py-2">Product</th>
                  <th class="px-2 py-2">Barcode</th>
                  <th class="px-2 py-2 text-right">Qty</th>
                  <th class="px-2 py-2 text-right">MRP</th>
                  <th class="px-2 py-2 text-right">Rate</th>
                  <th class="px-2 py-2 text-right">Discount</th>
                  <th class="px-2 py-2 text-right">GST %</th>
                  <th class="px-2 py-2 text-right">GST</th>
                  <th class="px-2 py-2 text-right">Amount</th>
                </tr>
              </thead>
              <tbody>
                <tr v-for="(line, index) in docLines" :key="index" class="border-b border-default/60" :class="line.current ? 'bg-primary/10 font-medium' : ''">
                  <td class="px-2 py-2">{{ line.name }}</td>
                  <td class="px-2 py-2 text-muted">{{ line.barcode }}</td>
                  <td class="px-2 py-2 text-right">{{ qty(line.quantity) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(line.mrp) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(line.rate) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(line.discount) }}</td>
                  <td class="px-2 py-2 text-right">{{ line.taxPercentage }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(line.tax) }}</td>
                  <td class="whitespace-nowrap px-2 py-2 text-right">{{ money(line.amount) }}</td>
                </tr>
              </tbody>
            </table>
          </div>
          <div class="flex flex-wrap justify-end gap-x-6 gap-y-1 text-sm">
            <span v-for="total in docTotals" :key="total.label"><span class="text-muted">{{ total.label }}</span> <b>{{ money(total.value) }}</b></span>
          </div>
          <p class="text-xs text-muted">The highlighted line is the product you are viewing.</p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton color="neutral" variant="outline" @click="docOpen = false">Close</UButton>
          <UButton icon="i-lucide-printer" color="primary" variant="soft" :disabled="!docPdfPath" :loading="docPdfLoading" @click="openDocumentPdf">Open PDF</UButton>
        </div>
      </template>
    </UModal>
  </section>
</template>

<script setup lang="ts">
import { formatIndianMoney } from '@garmetix/shared-utils'
import { readNumber, readText, toRows, type ApiRecord, useAdminApiClient } from '../utils/admin-api'

useHead({ title: 'Stock / Product History - Garmetix Inventory' })

const { get, openBlob } = useAdminApiClient()

interface ListRow {
  productId: string
  productName: string
  barcode: string
  openingQuantity: number
  purchasedQuantity: number
  soldQuantity: number
  otherQuantity: number
  currentQuantity: number
  purchaseValue: number
  soldValue: number
  stockValue: number
  profitOrLoss: number
}

const columns = [
  { key: 'product', label: 'Product', sort: 'name' },
  { key: 'barcode', label: 'Barcode' },
  { key: 'opening', label: 'Opening', numeric: true },
  { key: 'purchased', label: 'Purchased', numeric: true, sort: 'purchased' },
  { key: 'sold', label: 'Sold', numeric: true, sort: 'sold' },
  { key: 'other', label: 'Other', numeric: true },
  { key: 'current', label: 'Current Stock', numeric: true, sort: 'current' },
  { key: 'purchaseValue', label: 'Purchase Value', numeric: true, sort: 'purchasevalue' },
  { key: 'soldValue', label: 'Sold Value', numeric: true, sort: 'soldvalue' },
  { key: 'stockValue', label: 'Stock Value', numeric: true, sort: 'stockvalue' },
  { key: 'profit', label: 'Profit / Loss', numeric: true, sort: 'profit' }
]
const pageSizeItems = [{ label: '10 rows', value: 10 }, { label: '25 rows', value: 25 }, { label: '50 rows', value: 50 }, { label: '100 rows', value: 100 }, { label: '200 rows', value: 200 }]

const loading = ref(true)
const error = ref('')
const data = ref<ApiRecord | null>(null)
const stores = ref<ApiRecord[]>([])
const storeId = ref('all')
const categoryId = ref('all')
const brandName = ref('all')
const categories = ref<ApiRecord[]>([])
const brands = ref<string[]>([])
const fromDate = ref('')
const toDate = ref('')
const search = ref('')
const sort = ref('name')
const descending = ref(false)
const page = ref(1)
const pageSize = ref(50)

const categoryItems = computed(() => [{ label: 'All Categories', value: 'all' }, ...categories.value.map(item => ({ label: readText(item, ['name']), value: readText(item, ['id'], '') }))])
const brandItems = computed(() => [{ label: 'All Brands', value: 'all' }, ...brands.value.map(name => ({ label: name, value: name }))])
const storeItems = computed(() => [{ label: 'All Stores', value: 'all' }, ...stores.value.map(item => ({ label: readText(item, ['name']), value: readText(item, ['id'], '') }))])

const rows = computed<ListRow[]>(() => toRows(data.value?.rows).map(item => ({
  productId: readText(item, ['productId'], ''),
  productName: readText(item, ['productName']),
  barcode: readText(item, ['barcode']),
  openingQuantity: readNumber(item, ['openingQuantity']),
  purchasedQuantity: readNumber(item, ['purchasedQuantity']),
  soldQuantity: readNumber(item, ['soldQuantity']),
  otherQuantity: readNumber(item, ['otherQuantity']),
  currentQuantity: readNumber(item, ['currentQuantity']),
  purchaseValue: readNumber(item, ['purchaseValue']),
  soldValue: readNumber(item, ['soldValue']),
  stockValue: readNumber(item, ['stockValue']),
  profitOrLoss: readNumber(item, ['profitOrLoss'])
})))
const total = computed(() => readNumber(data.value, ['total']))
const totalPages = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))

function money(value: number) {
  return formatIndianMoney(value)
}

function qty(value: number) {
  return Number.isInteger(value) ? String(value) : String(Math.round(value * 100) / 100)
}

function profitClass(value: number) {
  if (value > 0) return 'text-success'
  if (value < 0) return 'text-error'
  return ''
}

function formatDate(value: unknown) {
  const date = new Date(String(value ?? ''))
  if (Number.isNaN(date.getTime())) return '-'
  return date.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' })
}

function query() {
  return {
    storeId: storeId.value === 'all' ? undefined : storeId.value,
    categoryId: categoryId.value === 'all' ? undefined : categoryId.value,
    brand: brandName.value === 'all' ? undefined : brandName.value,
    from: fromDate.value || undefined,
    to: toDate.value || undefined,
    search: searchReady(search.value) ? search.value.trim() || undefined : undefined,
    sort: sort.value,
    descending: descending.value,
    page: page.value,
    pageSize: pageSize.value
  }
}

async function load() {
  loading.value = true
  error.value = ''
  try {
    data.value = await get<ApiRecord>('inventory/stock-reports/product-history', query())
  } catch (caught) {
    error.value = caught instanceof Error ? caught.message : 'Unable to load product history.'
  } finally {
    loading.value = false
  }
}

function applyFilters() {
  if (fromDate.value && toDate.value && fromDate.value > toDate.value) {
    error.value = 'The From date is after the To date.'
    return
  }

  if (page.value !== 1) page.value = 1
  else void load()
}

function clearFilters() {
  storeId.value = 'all'
  categoryId.value = 'all'
  brandName.value = 'all'
  fromDate.value = ''
  toDate.value = ''
  search.value = ''
  sort.value = 'name'
  descending.value = false
  applyFilters()
}

function sortBy(key: string) {
  if (sort.value === key) descending.value = !descending.value
  else {
    sort.value = key
    descending.value = key !== 'name'
  }
  applyFilters()
}

watch([page, pageSize], () => { void load() })

// Store, category and brand apply as soon as they change.
watch([storeId, categoryId, brandName], () => applyFilters())

// The search waits for MIN_SEARCH_CHARACTERS characters (or an empty box, which clears it) and the text stays in the box.
const MIN_SEARCH_CHARACTERS = 3
let searchTimer: ReturnType<typeof setTimeout> | null = null
let searchedText = ''
function searchReady(text: string) {
  const trimmed = text.trim()
  return trimmed.length === 0 || trimmed.length >= MIN_SEARCH_CHARACTERS
}

function searchNow() {
  if (searchTimer) clearTimeout(searchTimer)
  if (!searchReady(search.value)) return
  searchedText = search.value.trim()
  applyFilters()
}

watch(search, (value) => {
  if (searchTimer) clearTimeout(searchTimer)
  if (!searchReady(value) || value.trim() === searchedText) return
  searchTimer = setTimeout(searchNow, 400)
})
watch(pageSize, () => { page.value = 1 })

// ---- one product's dated transactions
const detailOpen = ref(false)
const detailLoading = ref(false)
const detailError = ref('')
const detail = ref<ApiRecord | null>(null)
const detailProduct = ref<ListRow | null>(null)
const newestFirst = ref(false)
const detailView = ref<'blocks' | 'table'>('blocks')
const detailTitle = computed(() => detailProduct.value ? `${detailProduct.value.productName} - transactions` : 'Transactions')

const detailRows = computed(() => {
  const list = toRows(detail.value?.rows).map(item => {
    const label = readText(item, ['movementLabel', 'movementType'])
    const quantityIn = readNumber(item, ['quantityIn'])
    const quantityOut = readNumber(item, ['quantityOut'])
    const sales = item.salesAmount === null || item.salesAmount === undefined ? null : readNumber(item, ['salesAmount'])
    const isPurchase = label === 'Purchase inward'
    const quantity = quantityIn || quantityOut
    const invoiceRate = item.invoiceRate === null || item.invoiceRate === undefined ? null : readNumber(item, ['invoiceRate'])
    const stockCost = readNumber(item, ['stockCost'])
    const stockChange = readNumber(item, ['stockValueChange'])
    // Value is the invoice line (purchases and sales) and the stock cost for every other movement.
    const value = sales ?? (isPurchase ? Math.round(((invoiceRate ?? stockCost) * quantityIn) * 100) / 100 : readNumber(item, ['costAmount']))
    const discount = readNumber(item, ['invoiceDiscountAmount'])
    const gap = Math.round((value - Math.abs(stockChange)) * 100) / 100
    let note = ''
    if (isPurchase && Math.abs(gap) >= 0.5) {
      const remarks = readText(item, ['remarks'], '')
      const direction = gap < 0 ? 'more' : 'less'
      if (/support|freight|transport/i.test(remarks)) {
        note = `Stock cost is ${money(Math.abs(gap))} ${direction} than the invoice line: an extra support/freight amount was added to the stock cost when this purchase was loaded.`
      } else if (discount > 0.5 && Math.abs(Math.abs(gap) - discount * quantityIn) < 1) {
        note = `Stock cost is ${money(Math.abs(gap))} ${direction} than the invoice line because stock is costed before the ${money(discount)} per-unit discount.`
      } else {
        note = `Stock cost is ${money(Math.abs(gap))} ${direction} than the invoice line: the stock ledger holds a different cost per unit (${money(stockCost)}) than the invoice rate.`
      }
    } else if (sales !== null && label === 'Sale') {
      note = `Leaves at cost; ${money(sales - Math.abs(stockChange))} is profit.`
    }

    return {
      id: readText(item, ['movementId'], ''),
      sourceId: readText(item, ['sourceId'], ''),
      documentKind: readText(item, ['documentKind'], ''),
      barcode: readText(item, ['barcode'], ''),
      date: formatDate(item.onDate),
      label,
      color: (label === 'Sale' ? 'warning' : label === 'Purchase inward' ? 'success' : label.includes('return') || label.includes('cancelled') ? 'error' : 'neutral') as 'warning' | 'success' | 'error' | 'neutral',
      document: readText(item, ['sourceNumber'], ''),
      qtyIn: quantityIn,
      qtyOut: quantityOut,
      balance: readNumber(item, ['quantityAfter']),
      mrp: readNumber(item, ['mrp']),
      rate: invoiceRate ?? (quantity ? Math.round((value / quantity) * 100) / 100 : null),
      value,
      stockCost,
      stockChange,
      note,
      stockValue: readNumber(item, ['inventoryValueAfter']),
      profit: readNumber(item, ['profitOrLoss'])
    }
  })
  // The server returns newest first; keep ties in ledger order.
  const oldestFirst = [...list].reverse()
  return newestFirst.value ? list : oldestFirst
})

// ---- the document behind a transaction (invoice, credit note, purchase return), shown in a popup
const docOpen = ref(false)
const docLoading = ref(false)
const docError = ref('')
const doc = ref<ApiRecord | null>(null)
const docKind = ref('')
const docNumber = ref('')
const docBarcode = ref('')
const docPdfPath = ref('')
const docPdfLoading = ref(false)
const docTitle = computed(() => {
  const kind = docKind.value === 'PurchaseInvoice' ? 'Purchase invoice' : docKind.value === 'PurchaseReturn' ? 'Purchase return' : 'Sale document'
  return `${kind} ${docNumber.value}`.trim()
})

async function openDocument(row: { sourceId: string, documentKind: string, document: string, barcode: string }) {
  if (!row.sourceId || !row.documentKind) return
  docKind.value = row.documentKind
  docNumber.value = row.document
  docBarcode.value = row.barcode
  docOpen.value = true
  docLoading.value = true
  docError.value = ''
  doc.value = null
  const paths = row.documentKind === 'PurchaseInvoice'
    ? { data: `purchase/invoices/${row.sourceId}/receipt`, pdf: `purchase/invoices/${row.sourceId}/pdf` }
    : row.documentKind === 'PurchaseReturn'
      ? { data: `purchase/returns/${row.sourceId}`, pdf: `purchase/returns/${row.sourceId}/pdf` }
      : { data: `billing/sales/${row.sourceId}/receipt`, pdf: `billing/sales/${row.sourceId}/pdf` }
  docPdfPath.value = paths.pdf
  try {
    doc.value = await get<ApiRecord>(paths.data)
  } catch (caught) {
    docError.value = caught instanceof Error ? caught.message : 'Unable to load the document.'
  } finally {
    docLoading.value = false
  }
}

async function openDocumentPdf() {
  if (!docPdfPath.value) return
  docPdfLoading.value = true
  try {
    await openBlob(docPdfPath.value)
  } catch (caught) {
    docError.value = caught instanceof Error ? caught.message : 'Unable to open the PDF.'
  } finally {
    docPdfLoading.value = false
  }
}

const docHeader = computed(() => {
  const source = doc.value
  if (!source) return []
  const party = readText(source, ['vendorName', 'customerName'], '')
  const fields = [
    { label: 'Number', value: readText(source, ['invoiceNumber', 'returnNumber'], docNumber.value) },
    { label: 'Date', value: formatDate(source.onDate) },
    { label: 'Store', value: readText(source, ['storeName'], '-') },
    { label: docKind.value === 'SalesInvoice' ? 'Customer' : 'Vendor', value: party || '-' }
  ]
  if (docKind.value === 'PurchaseInvoice') {
    fields.push({ label: 'Inward number', value: readText(source, ['inwardNumber'], '-') }, { label: 'Status', value: readText(source, ['invoiceStatus'], '-') })
  } else if (docKind.value === 'PurchaseReturn') {
    fields.push({ label: 'Against invoice', value: readText(source, ['originalInvoiceNumber'], '-') }, { label: 'Reason', value: readText(source, ['reason'], '-') })
  } else {
    fields.push({ label: 'Mobile', value: readText(source, ['customerMobileNumber'], '-') }, { label: 'Remarks', value: readText(source, ['remarks'], '-') })
  }

  return fields
})

const docLines = computed(() => toRows(doc.value?.items).map(item => {
  const quantity = readNumber(item, ['quantity', 'returnedQuantity'])
  const amount = readNumber(item, ['amount', 'returnAmount'])
  return {
    name: readText(item, ['productName']),
    barcode: readText(item, ['barcode']),
    quantity,
    mrp: readNumber(item, ['mrp']),
    rate: quantity ? Math.round((amount / quantity) * 100) / 100 : 0,
    // Sale lines keep the discount per unit; purchases and purchase returns keep it as a line total.
    discount: readNumber(item, ['discountAmount']) * (docKind.value === 'SalesInvoice' ? quantity : 1),
    taxPercentage: readNumber(item, ['taxPercentage', 'taxRate']),
    tax: readNumber(item, ['taxAmount']),
    amount,
    current: !!docBarcode.value && readText(item, ['barcode'], '') === docBarcode.value
  }
}))

const docTotals = computed(() => {
  const source = doc.value
  if (!source) return []
  if (docKind.value === 'PurchaseReturn') {
    return [
      { label: 'Taxable', value: readNumber(source, ['taxableAmount']) },
      { label: 'GST', value: readNumber(source, ['taxAmount']) },
      { label: 'Return amount', value: readNumber(source, ['returnAmount']) }
    ]
  }

  return [
    { label: 'Net', value: readNumber(source, ['netAmount']) },
    { label: 'GST', value: readNumber(source, ['taxAmount']) },
    ...(readNumber(source, ['freightAmount']) ? [{ label: 'Freight', value: readNumber(source, ['freightAmount']) }] : []),
    { label: 'Bill amount', value: readNumber(source, ['billAmount']) },
    { label: 'Paid', value: readNumber(source, ['paidAmount']) }
  ]
})

async function openDetail(row: ListRow) {
  detailProduct.value = row
  detailOpen.value = true
  detailLoading.value = true
  detailError.value = ''
  detail.value = null
  try {
    detail.value = await get<ApiRecord>('inventory/stock-reports/movement-history', {
      productId: row.productId,
      storeId: storeId.value === 'all' ? undefined : storeId.value,
      take: 2000
    })
  } catch (caught) {
    detailError.value = caught instanceof Error ? caught.message : 'Unable to load the transactions.'
  } finally {
    detailLoading.value = false
  }
}

function downloadCsv(fileName: string, header: string[], lines: string[][]) {
  const escape = (value: string) => (/[",\n]/.test(value) ? `"${value.replace(/"/g, '""')}"` : value)
  const text = [header, ...lines].map(line => line.map(escape).join(',')).join('\n')
  const url = URL.createObjectURL(new Blob([text], { type: 'text/csv;charset=utf-8;' }))
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = fileName
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  URL.revokeObjectURL(url)
}

function exportListCsv() {
  downloadCsv(
    `Garmetix-Product-History-${new Date().toISOString().slice(0, 10)}.csv`,
    ['Product', 'Barcode', 'Opening', 'Purchased', 'Sold', 'Other', 'Current Stock', 'Purchase Value', 'Sold Value', 'Stock Value', 'Profit / Loss'],
    rows.value.map(row => [row.productName, row.barcode, String(row.openingQuantity), String(row.purchasedQuantity), String(row.soldQuantity), String(row.otherQuantity),
      String(row.currentQuantity), String(row.purchaseValue), String(row.soldValue), String(row.stockValue), String(row.profitOrLoss)])
  )
}

function exportDetailCsv() {
  downloadCsv(
    `Garmetix-Product-Transactions-${detailProduct.value?.barcode ?? 'export'}.csv`,
    ['Date', 'Transaction', 'Document', 'In', 'Out', 'Balance', 'MRP', 'Rate', 'Value', 'Cost/unit', 'Stock Change', 'Stock Value', 'Profit / Loss'],
    detailRows.value.map(row => [row.date, row.label, row.document, String(row.qtyIn), String(row.qtyOut), String(row.balance), String(row.mrp),
      row.rate === null ? '' : String(row.rate), String(row.value), String(row.stockCost), String(row.stockChange), String(row.stockValue), String(row.profit)])
  )
}

onMounted(async () => {
  try {
    const options = await get<ApiRecord>('inventory/stock-operations/options')
    stores.value = toRows(options?.stores)
  } catch {
    // The store filter is optional; the list still works without it.
  }

  try {
    const productOptions = await get<ApiRecord>('inventory/product-master/options')
    categories.value = toRows(productOptions?.categories)
    brands.value = Array.isArray(productOptions?.brands) ? productOptions.brands as string[] : []
  } catch {
    // Category and brand filters are optional too.
  }
  await load()
})
</script>
