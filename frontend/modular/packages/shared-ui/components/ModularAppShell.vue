<template>
  <UApp>
    <UDashboardGroup unit="rem" class="garmetix-dashboard-group">
      <UDashboardSidebar
        id="garmetix-modular-sidebar"
        v-model:open="sidebarOpen"
        collapsible
        resizable
        :default-size="18"
        :min-size="14"
        :max-size="24"
        :collapsed-size="4"
        class="garmetix-dashboard-sidebar bg-elevated/25"
        :ui="{ footer: 'lg:border-t lg:border-default' }"
      >
        <template #header="{ collapsed }">
          <UDropdownMenu
            :items="appSwitcherItems"
            :content="{ align: 'center', collisionPadding: 12 }"
            :ui="{ content: collapsed ? 'w-52' : 'w-(--reka-dropdown-menu-trigger-width)' }"
          >
            <UButton
              color="neutral"
              variant="ghost"
              block
              :square="collapsed"
              class="garmetix-shell-brand data-[state=open]:bg-elevated"
              :avatar="{ src: '/garmetix-icon-512.png', alt: 'Garmetix' }"
              :label="collapsed ? undefined : 'Garmetix'"
              :trailing-icon="collapsed ? undefined : 'i-lucide-chevrons-up-down'"
              :ui="{ trailingIcon: 'text-dimmed' }"
            >
              <template v-if="!collapsed" #default>
                <span class="min-w-0 text-left">
                  <span class="block truncate text-sm font-bold text-highlighted">Garmetix</span>
                  <span class="block truncate text-xs text-muted">{{ appCopy.badge }} | v{{ version.version }}</span>
                </span>
              </template>
            </UButton>
          </UDropdownMenu>
        </template>

        <template #default="{ collapsed }">
          <UDashboardSearchButton :collapsed="collapsed" class="bg-transparent ring-default" />

          <div v-if="!collapsed" class="garmetix-shell-context">
            <div class="flex items-center justify-between gap-2">
              <span class="truncate text-xs font-semibold text-highlighted">{{ appCopy.badge }}</span>
              <UBadge color="primary" variant="subtle" size="xs">{{ ownedRouteCount }}</UBadge>
            </div>
            <p>{{ appCopy.subtitle }}</p>
          </div>

          <UButton
            v-if="!authSnapshot.hasToken"
            to="/login"
            icon="i-lucide-log-in"
            color="primary"
            variant="soft"
            block
            :square="collapsed"
            class="justify-start"
          >
            <span v-if="!collapsed">Login</span>
          </UButton>

          <UNavigationMenu
            v-if="authSnapshot.hasToken"
            :collapsed="collapsed"
            :items="navigationItems"
            orientation="vertical"
            tooltip
            popover
            class="garmetix-shell-navigation"
          />
        </template>

        <template #footer="{ collapsed }">
          <div class="garmetix-shell-footer">
            <UNavigationMenu
              :collapsed="collapsed"
              :items="supportItems"
              orientation="vertical"
              tooltip
              popover
              class="garmetix-shell-footer-nav"
            />

            <UDropdownMenu
              :items="userMenuItems"
              :content="{ align: 'center', collisionPadding: 12 }"
              :ui="{ content: collapsed ? 'w-64' : 'w-(--reka-dropdown-menu-trigger-width)' }"
            >
              <UButton
                color="neutral"
                variant="ghost"
                block
                :square="collapsed"
                class="data-[state=open]:bg-elevated"
                :avatar="{ icon: authSnapshot.hasToken ? 'i-lucide-user-round-check' : 'i-lucide-user-round' }"
                :label="collapsed ? undefined : userMenuLabel"
                :trailing-icon="collapsed ? undefined : 'i-lucide-chevrons-up-down'"
                :ui="{ trailingIcon: 'text-dimmed' }"
              />
            </UDropdownMenu>
          </div>
        </template>
      </UDashboardSidebar>

      <UDashboardSearch :groups="searchGroups" />

      <UDashboardPanel :id="`${effectiveAppId}-workspace`" class="garmetix-dashboard-panel">
        <template #header>
          <UDashboardNavbar :title="appCopy.title" :ui="{ right: 'gap-2' }">
            <template #leading>
              <UDashboardSidebarCollapse title="Collapse sidebar" />
            </template>

            <template #trailing>
              <UBadge color="primary" variant="subtle">{{ appCopy.badge }}</UBadge>
            </template>

            <template #right>
              <UBadge color="neutral" variant="subtle" class="hidden xl:inline-flex">
                <UIcon name="i-lucide-store" class="size-3" />
                {{ workspaceLabel }}
              </UBadge>
              <UBadge color="neutral" variant="subtle" class="hidden xl:inline-flex">
                <UIcon name="i-lucide-clock-3" class="size-3" />
                {{ currentClock }}
              </UBadge>
              <UBadge :color="apiHealth.state === 'live' ? 'success' : apiHealth.state === 'checking' ? 'warning' : 'error'" variant="subtle" class="hidden lg:inline-flex">
                <UIcon :name="apiHealth.state === 'live' ? 'i-lucide-wifi' : 'i-lucide-wifi-off'" class="size-3" />
                {{ apiHealth.label }}
              </UBadge>
              <UTooltip text="Notifications" :shortcuts="['N']">
                <UButton color="neutral" variant="ghost" square @click="notificationsOpen = true">
                  <UChip color="error" inset>
                    <UIcon name="i-lucide-bell" class="size-5 shrink-0" />
                  </UChip>
                </UButton>
              </UTooltip>
              <UTooltip v-if="assistantEnabled && authSnapshot.hasToken" text="Garmetix Assistant" :shortcuts="['A']">
                <UButton color="neutral" variant="ghost" square @click="assistantOpen = true">
                  <UIcon name="i-lucide-sparkles" class="size-5 shrink-0" />
                </UButton>
              </UTooltip>
              <UColorModeButton color="neutral" variant="ghost" />
            </template>
          </UDashboardNavbar>
        </template>

        <template #body>
          <div class="garmetix-dashboard-content">
            <slot />
          </div>
        </template>
      </UDashboardPanel>

      <USlideover v-model:open="notificationsOpen" title="Notifications">
        <template #body>
          <div class="grid gap-3">
            <UAlert
              icon="i-lucide-activity"
              :color="apiHealth.state === 'live' ? 'success' : 'warning'"
              variant="subtle"
              :title="apiHealth.label"
              :description="apiHealth.message"
            />
            <UAlert
              icon="i-lucide-info"
              color="neutral"
              variant="subtle"
              title="No new notifications"
              description="Operational alerts and message-log items will appear here."
            />
          </div>
        </template>
      </USlideover>

      <USlideover
        v-if="assistantEnabled"
        v-model:open="assistantOpen"
        title="Garmetix Assistant"
        description="Ask about sales, stock and dues using your current access scope."
        :ui="{ content: 'sm:max-w-md' }"
      >
        <template #body>
          <GarmetixAssistantPanel :api-base-url="apiBaseUrl" :app-id="effectiveAppId" />
        </template>
      </USlideover>
    </UDashboardGroup>
  </UApp>
</template>

<script setup lang="ts">
import type { DropdownMenuItem, NavigationMenuItem } from '@nuxt/ui'
import type { FrontendAppId } from '@garmetix/shared-types'
import { checkApiHealth, type ApiHealthResult } from '@garmetix/shared-api'
import { clearStoredSession, getAuthSessionSnapshot, type AuthSessionSnapshot } from '@garmetix/shared-auth'
import { buildAppShellModel, normalizeFrontendAppId } from '../src'
import { buildAppTargetLinks, garmetixRoutes } from '../../../config/routes'
import { garmetixModularVersion } from '../../../config/version'
import GarmetixAssistantPanel from './GarmetixAssistantPanel.vue'

type MenuItem = {
  id: string
  label: string
  href: string
  icon: string
}

type MenuGroup = {
  key: string
  label: string
  items: MenuItem[]
}

// Runtime props on purpose: type-only defineProps<{...}>() compiles to zero props in this production build.
const props = defineProps({
  appId: { type: String as () => FrontendAppId, default: undefined }
})

const route = useRoute()
const runtimeConfig = useRuntimeConfig()
const colorMode = useColorMode()
const apiBaseUrl = computed(() => String(runtimeConfig.public.apiBaseUrl || ''))
const assistantEnabled = computed(() => String(runtimeConfig.public.assistantEnabled || '').toLowerCase() === 'true')
const appUrls = computed(() => (runtimeConfig.public.appUrls ?? {}) as Record<string, string | undefined>)
// Swalekha (Personal & Personal Finance) is a deliberately isolated module - not part of
// appUrls/the app switcher above. This is the one small exception: a single Owner-only link
// into the user menu, gated on the same userType claim the backend's SwalekhaOwner policy
// checks. swalekhaUrl is empty unless the current app declared NUXT_PUBLIC_SWALEKHA_URL.
const swalekhaUrl = computed(() => String(runtimeConfig.public.swalekhaUrl || ''))
const isOwner = computed(() => String(authSnapshot.value.user?.userType || '').toLowerCase() === 'owner')
const effectiveAppId = computed<FrontendAppId>(() => normalizeFrontendAppId(props.appId || runtimeConfig.public.appId))
const version = garmetixModularVersion
const sidebarOpen = ref(false)
const notificationsOpen = ref(false)
const assistantOpen = ref(false)
const now = ref<Date | null>(null)
const apiHealth = ref<ApiHealthResult>({
  state: 'checking',
  label: 'Checking',
  message: 'Waiting for the health endpoint.'
})
const authSnapshot = ref<AuthSessionSnapshot>({
  state: 'anonymous',
  hasToken: false,
  label: 'Checking auth',
  message: 'Reading browser token storage.'
})
let clockTimer: ReturnType<typeof setInterval> | undefined

const shell = computed(() => buildAppShellModel({
  appId: effectiveAppId.value,
  routes: garmetixRoutes,
  env: appUrls.value,
  appLinks: buildAppTargetLinks(appUrls.value, effectiveAppId.value)
}))

const appCopy = computed(() => ({
  title: shell.value.title,
  subtitle: shell.value.subtitle,
  badge: shell.value.badge
}))

const appLinks = computed(() => shell.value.appLinks.map(link => ({
  ...link,
  href: normalizeShellHref(link.href || appDefaultBase(link.id))
})))
const ownedRouteCount = computed(() => shell.value.routeCount)
const currentClock = computed(() => now.value?.toLocaleTimeString('en-IN', { hour: '2-digit', minute: '2-digit', hour12: true }) || '--:--')
const workspaceLabel = computed(() => {
  const user = authSnapshot.value.user
  return user?.storeId ? 'Store assigned' : 'All permitted stores'
})
const activeUserLabel = computed(() => {
  if (!authSnapshot.value.hasToken) return `${appCopy.value.badge} access - sign in to continue.`
  const user = authSnapshot.value.user
  const role = user?.role || user?.userType || (user?.isSuperAdmin ? 'SuperAdmin' : user?.admin ? 'Admin' : 'User')
  return `${user?.name || user?.userName || 'Signed in'} | ${role}`
})
const userMenuLabel = computed(() => authSnapshot.value.hasToken ? (authSnapshot.value.user?.name || authSnapshot.value.user?.userName || 'Signed in') : 'Not signed in')

const localMenus: Record<FrontendAppId, MenuGroup[]> = {
  main: [
    { key: 'dashboard', label: 'Dashboards', items: [
      { id: 'dashboard', label: 'Dashboard', href: '/', icon: 'i-lucide-gauge' },
      { id: 'today', label: "Today's", href: '/dashboard/todays', icon: 'i-lucide-sun' },
      { id: 'store', label: 'Store', href: '/dashboard/store-manager', icon: 'i-lucide-store' },
      { id: 'store-day', label: 'Store Operations', href: '/store-day', icon: 'i-lucide-sun-medium' }
    ] },
    { key: 'sales', label: 'Sales', items: [
      { id: 'billing', label: 'Sale Invoices', href: '/billing', icon: 'i-lucide-receipt-indian-rupee' },
      { id: 'sale-returns-register', label: 'Sale Return / Exchange Register', href: '/billing/sale-returns', icon: 'i-lucide-undo-2' },
      { id: 'tailoring', label: 'Tailoring', href: '/tailoring', icon: 'i-lucide-scissors' },
      { id: 'vyapar-import', label: 'Vyapar Sale Import', href: '/billing/vyapar-import', icon: 'i-lucide-file-spreadsheet' },
      { id: 'vyapar-imported', label: 'Vyapar Imported Invoices', href: '/billing/vyapar-imported', icon: 'i-lucide-list' },
      { id: 'vyapar-import-batches', label: 'Vyapar Import Batches', href: '/billing/vyapar-import-batches', icon: 'i-lucide-layers' },
      { id: 'sales-calendar', label: 'Sales & Expense Calendar', href: '/billing/sales-calendar', icon: 'i-lucide-calendar-range' },
      { id: 'posted-invoice', label: 'Posted Invoice Entry', href: '/billing/posted-invoice', icon: 'i-lucide-calendar-plus' },
      { id: 'invoice-book-adjustment', label: 'Invoice Books Adjustment', href: '/billing/invoice-book-adjustment', icon: 'i-lucide-calendar-cog' }
    ] },
    { key: 'purchase', label: 'Purchase', items: [
      { id: 'purchase', label: 'Purchase', href: '/purchase', icon: 'i-lucide-package-plus' },
      { id: 'purchase-new', label: 'New Inward', href: '/purchase/new', icon: 'i-lucide-file-plus-2' },
      { id: 'purchase-import', label: 'Import Supplier Invoice', href: '/purchase/import', icon: 'i-lucide-file-scan' },
      { id: 'purchase-import-acceptance', label: 'Import Acceptance', href: '/purchase/import-acceptance', icon: 'i-lucide-clipboard-check' },
      { id: 'purchase-import-profiles', label: 'Import Learning', href: '/purchase/import-profiles', icon: 'i-lucide-brain-circuit' },
      { id: 'vendors', label: 'Vendors', href: '/vendors', icon: 'i-lucide-truck' },
      { id: 'purchase-return', label: 'Purchase Return', href: '/purchase-return', icon: 'i-lucide-undo-2' },
      { id: 'purchase-goods-return-new', label: 'New Goods Return', href: '/purchase-return/goods-return', icon: 'i-lucide-package-minus' },
      { id: 'purchase-vendor-payable-reconciliation', label: 'Vendor Payable Reco', href: '/purchase/vendor-payable-reconciliation', icon: 'i-lucide-shield-check' },
      { id: 'purchase-return-advanced-settlement', label: 'Return Settlement QA', href: '/purchase-return/advanced-settlement', icon: 'i-lucide-shield-check' }
    ] },
    { key: 'inventory', label: 'Inventory', items: [
      { id: 'inventory', label: 'Product Master', href: '/inventory', icon: 'i-lucide-boxes' },
      { id: 'stock-operations', label: 'Stock Operations', href: '/stock-operations', icon: 'i-lucide-arrow-left-right' }
    ] },
    { key: 'crm', label: 'Customers', items: [
      { id: 'customers', label: 'Customers', href: '/customers', icon: 'i-lucide-user-round' },
      { id: 'customer-new', label: 'New Customer', href: '/customers/new', icon: 'i-lucide-user-plus' }
    ] },
    { key: 'reports', label: 'Reports', items: [
      { id: 'reports', label: 'Reports Center', href: '/reports', icon: 'i-lucide-file-text' },
      { id: 'document-scan', label: 'Document Scanner', href: '/document-scan', icon: 'i-lucide-scan-qr-code' },
      { id: 'profile', label: 'Profile', href: '/profile', icon: 'i-lucide-circle-user-round' }
    ] }
  ],
  pos: [
    { key: 'counter', label: 'Counter', items: [
      { id: 'counter', label: 'Counter Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'day-open', label: 'Day Open', href: '/day-open', icon: 'i-lucide-sunrise' },
      { id: 'sale', label: 'Sale', href: '/sale', icon: 'i-lucide-scan-barcode' },
      { id: 'history', label: 'Sales History', href: '/history', icon: 'i-lucide-history' },
      { id: 'hold-bills', label: 'Hold Bills', href: '/hold-bills', icon: 'i-lucide-pause-circle' },
      { id: 'returns', label: 'Returns', href: '/returns', icon: 'i-lucide-rotate-ccw' },
      { id: 'exchange', label: 'Exchange', href: '/exchange', icon: 'i-lucide-repeat-2' },
      { id: 'returns-register', label: 'Return / Exchange Register', href: '/returns-register', icon: 'i-lucide-list-checks' },
      { id: 'print', label: 'Print Queue', href: '/print', icon: 'i-lucide-printer' },
      { id: 'day-close', label: 'Day Close', href: '/day-close', icon: 'i-lucide-sunset' }
    ] }
  ],
  hr: [
    { key: 'people', label: 'People', items: [
      { id: 'home', label: 'HR Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'employees', label: 'Employees', href: '/employees', icon: 'i-lucide-users-round' },
      { id: 'benefits', label: 'Benefits', href: '/hr-benefits', icon: 'i-lucide-heart-handshake' }
    ] },
    { key: 'attendance', label: 'Attendance', items: [
      { id: 'attendance', label: 'Attendance', href: '/attendance', icon: 'i-lucide-calendar-check' },
      { id: 'attendance-dash', label: 'Attendance Dashboard', href: '/attendance-dash', icon: 'i-lucide-calendar-check' },
      { id: 'today', label: 'Today', href: '/attendance/today', icon: 'i-lucide-calendar-check-2' },
      { id: 'employee-calendar', label: 'Employee Calendar', href: '/attendance/employee-calendar', icon: 'i-lucide-calendar-days' },
      { id: 'monthly', label: 'Monthly', href: '/attendance/monthly', icon: 'i-lucide-calendar-range' },
      { id: 'manual-punch', label: 'Manual Punch', href: '/attendance/manual-punch', icon: 'i-lucide-hand' },
      { id: 'regularization', label: 'Regularization', href: '/attendance/regularization', icon: 'i-lucide-calendar-clock' },
      { id: 'shifts', label: 'Shifts', href: '/attendance/shifts', icon: 'i-lucide-clock-3' },
      { id: 'shift-rules', label: 'Shift Rules', href: '/attendance/shift-rules', icon: 'i-lucide-route' },
      { id: 'policies', label: 'Policies', href: '/attendance/policies', icon: 'i-lucide-sliders-horizontal' },
      { id: 'devices', label: 'Devices', href: '/attendance/devices', icon: 'i-lucide-fingerprint' }
    ] },
    { key: 'payroll', label: 'Payroll', items: [
      { id: 'summary', label: 'Payroll Summary', href: '/attendance/payroll-summary', icon: 'i-lucide-file-spreadsheet' },
      { id: 'review', label: 'Payroll Review', href: '/attendance/payroll-review', icon: 'i-lucide-hand-coins' },
      { id: 'draft', label: 'Salary Draft', href: '/attendance/salary-draft', icon: 'i-lucide-receipt-indian-rupee' },
      { id: 'payment', label: 'Salary Payment', href: '/attendance/salary-payment', icon: 'i-lucide-wallet-cards' },
      { id: 'payroll', label: 'Payroll', href: '/payroll', icon: 'i-lucide-badge-indian-rupee' }
    ] }
  ],
  'ai-sense': [
    { key: 'analytics', label: 'Analytics', items: [
      { id: 'home', label: 'AI Home', href: '/', icon: 'i-lucide-brain-circuit' },
      { id: 'business', label: 'Business Dashboard', href: '/dashboard/business', icon: 'i-lucide-chart-no-axes-combined' },
      { id: 'sales', label: 'Sales Analysis', href: '/sales-analysis', icon: 'i-lucide-trending-up' },
      { id: 'purchase', label: 'Purchase Analysis', href: '/purchase-analysis', icon: 'i-lucide-chart-column-increasing' },
      { id: 'profit', label: 'Profit Analysis', href: '/profit-analysis', icon: 'i-lucide-chart-pie' },
      { id: 'stock-risk', label: 'Stock Risk', href: '/stock-risk', icon: 'i-lucide-package-search' },
      { id: 'stock-reports-preview', label: 'Stock Reports (Preview)', href: '/stock-reports-preview', icon: 'i-lucide-chart-column-stacked' },
      { id: 'daily', label: 'Daily Summary', href: '/daily-summary', icon: 'i-lucide-calendar-days' }
    ] }
  ],
  books: [
    { key: 'accounting', label: 'Accounting', items: [
      { id: 'home', label: 'Books Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'accounting', label: 'Accounting', href: '/accounting', icon: 'i-lucide-landmark' },
      { id: 'accountant-review', label: 'Accountant Review', href: '/accountant-review', icon: 'i-lucide-clipboard-check' },
      { id: 'day-book', label: 'Day Book', href: '/day-book', icon: 'i-lucide-book-open-check' },
      { id: 'ledgers', label: 'Ledgers', href: '/ledgers', icon: 'i-lucide-book-open' },
      { id: 'parties', label: 'Parties', href: '/parties', icon: 'i-lucide-users-round' },
      { id: 'ledger-statement', label: 'Ledger / Party Statement', href: '/ledger-statement', icon: 'i-lucide-file-search' },
      { id: 'banking', label: 'Banking', href: '/banking', icon: 'i-lucide-piggy-bank' },
      { id: 'edc-settlement', label: 'EDC / POS Settlement', href: '/edc-settlement', icon: 'i-lucide-credit-card' },
      { id: 'vouchers', label: 'Vouchers', href: '/vouchers', icon: 'i-lucide-banknote' },
      { id: 'petty-cash', label: 'Petty Cash', href: '/petty-cash', icon: 'i-lucide-circle-dollar-sign' },
      { id: 'cash-details', label: 'Cash Details', href: '/cash-details', icon: 'i-lucide-coins' },
      { id: 'vendor-payments', label: 'Vendor Payments', href: '/vendor-payments', icon: 'i-lucide-hand-coins' },
      { id: 'vendor-settlements', label: 'Vendor Settlements', href: '/vendor-settlements', icon: 'i-lucide-scale' }
    ] },
    { key: 'notes', label: 'Notes', items: [
      { id: 'debit-notes', label: 'Debit Notes', href: '/debit-notes', icon: 'i-lucide-file-minus-2' },
      { id: 'credit-notes', label: 'Credit Notes', href: '/credit-notes', icon: 'i-lucide-file-plus-2' },
      { id: 'commercial-notes', label: 'Commercial Summary', href: '/commercial-notes', icon: 'i-lucide-files' }
    ] },
    { key: 'gst', label: 'GST & Taxes', items: [
      { id: 'gst-tax-dashboard', label: 'GST & Taxes Dashboard', href: '/gst-tax-dashboard', icon: 'i-lucide-layout-dashboard' },
      { id: 'gst-tax-setup', label: 'GST API Setup', href: '/gst-tax-setup', icon: 'i-lucide-plug-zap' },
      { id: 'gst-tax-gstin-verify', label: 'GSTIN Verification', href: '/gst-tax-gstin-verify', icon: 'i-lucide-badge-check' },
      { id: 'gst-tax-hsn', label: 'HSN / SAC Master', href: '/gst-tax-hsn', icon: 'i-lucide-table-properties' },
      { id: 'gst-tax-rates', label: 'GST Rate Master', href: '/gst-tax-rates', icon: 'i-lucide-percent' },
      { id: 'gst-tax-audit', label: 'GST Audit', href: '/gst-tax-audit', icon: 'i-lucide-search-check' },
      { id: 'gst-tax-sale-review', label: 'Sale GST Review', href: '/gst-tax-sale-review', icon: 'i-lucide-receipt-text' },
      { id: 'gst-tax-purchase-review', label: 'Purchase GST Review', href: '/gst-tax-purchase-review', icon: 'i-lucide-truck' },
      { id: 'gst-tax-itc-register', label: 'ITC Register', href: '/gst-tax-itc-register', icon: 'i-lucide-scroll-text' },
      { id: 'gst-tax-einvoice-ewaybill', label: 'E-Invoice & E-Way Bill', href: '/gst-tax-einvoice-ewaybill', icon: 'i-lucide-qr-code' },
      { id: 'gst-tax-api-logs', label: 'GST API Logs', href: '/gst-tax-api-logs', icon: 'i-lucide-list-checks' },
      { id: 'gst-returns', label: 'GST Returns', href: '/gst-returns', icon: 'i-lucide-file-json-2' },
      { id: 'gst-reports', label: 'GST Reports', href: '/gst-reports', icon: 'i-lucide-table-properties' },
      { id: 'gst-production', label: 'GST Production', href: '/gst-production', icon: 'i-lucide-factory' },
      { id: 'accounting-gst-validation', label: 'Accounting/GST Validation', href: '/accounting-gst-validation', icon: 'i-lucide-shield-check' }
    ] },
    { key: 'audit', label: 'Audit', items: [
      { id: 'fy-locks', label: 'FY Locks', href: '/financial-year-locks', icon: 'i-lucide-lock-keyhole' },
      { id: 'audit', label: 'Audit', href: '/audit', icon: 'i-lucide-search-check' },
      { id: 'message-logs', label: 'Message Logs', href: '/message-logs', icon: 'i-lucide-message-square-warning' }
    ] }
  ],
  crm: [
    { key: 'customers', label: 'Customers', items: [
      { id: 'home', label: 'CRM Home', href: '/', icon: 'i-lucide-heart-handshake' },
      { id: 'customers', label: 'Customers', href: '/customers', icon: 'i-lucide-users-round' },
      { id: 'customer-new', label: 'New Customer', href: '/customers/new', icon: 'i-lucide-user-plus' },
      { id: 'dues', label: 'Dues Reconciliation', href: '/customers/dues-reconciliation', icon: 'i-lucide-wallet-cards' },
      { id: 'loyalty', label: 'Loyalty', href: '/loyalty', icon: 'i-lucide-gift' }
    ] },
    { key: 'digital-crm', label: 'Digital CRM', items: [
      { id: 'digital-bills', label: 'Digital Bills', href: '/marketing/digital-bills', icon: 'i-lucide-receipt-text' },
      { id: 'analytics', label: 'Analytics', href: '/marketing/digital-bill-analytics', icon: 'i-lucide-chart-no-axes-combined' },
      { id: 'audiences', label: 'Audiences', href: '/marketing/campaign-audiences', icon: 'i-lucide-users-round' },
      { id: 'campaigns', label: 'Campaigns', href: '/marketing/campaigns', icon: 'i-lucide-megaphone' },
      { id: 'feedback', label: 'Feedback', href: '/marketing/customer-feedback', icon: 'i-lucide-message-square-heart' }
    ] },
    { key: 'settings', label: 'Settings And Logs', items: [
      { id: 'review-settings', label: 'Review Settings', href: '/marketing/review-settings', icon: 'i-lucide-star' },
      { id: 'whatsapp-settings', label: 'WhatsApp Settings', href: '/marketing/whatsapp-settings', icon: 'i-lucide-message-circle' },
      { id: 'whatsapp-logs', label: 'WhatsApp Logs', href: '/marketing/whatsapp-logs', icon: 'i-lucide-message-square-text' },
      { id: 'ad-banners', label: 'Ad Banners', href: '/marketing/ad-banners', icon: 'i-lucide-badge-percent' },
      { id: 'acceptance', label: 'Acceptance', href: '/marketing/digital-bill-acceptance', icon: 'i-lucide-badge-check' }
    ] }
  ],
  admin: [
    { key: 'setup', label: 'Company', items: [
      { id: 'home', label: 'Admin Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'setup', label: 'Company Setup', href: '/setup', icon: 'i-lucide-building-2' },
      { id: 'onboarding', label: 'Onboarding', href: '/client-onboarding', icon: 'i-lucide-route' },
      { id: 'access', label: 'Roles And Users', href: '/access', icon: 'i-lucide-shield-check' },
      { id: 'configuration', label: 'Configuration', href: '/configuration', icon: 'i-lucide-server-cog' },
      { id: 'settings', label: 'Settings', href: '/settings', icon: 'i-lucide-sliders-horizontal' }
    ] },
    { key: 'saas-licensing', label: 'SaaS & Licensing', items: [
      { id: 'license', label: 'License Activation', href: '/license-activation', icon: 'i-lucide-key-round' },
      { id: 'subscription', label: 'Subscription', href: '/subscription', icon: 'i-lucide-badge-check' },
      { id: 'saas-manager', label: 'SaaS Manager', href: '/saas', icon: 'i-lucide-network' }
    ] },
    { key: 'data', label: 'Data And Audit', items: [
      { id: 'import-export', label: 'Import Export', href: '/import-export', icon: 'i-lucide-file-down' },
      { id: 'data-consistency', label: 'Data Consistency', href: '/data-consistency', icon: 'i-lucide-shield-alert' },
      { id: 'message-logs', label: 'Message Logs', href: '/message-logs', icon: 'i-lucide-list-collapse' }
    ] },
    { key: 'maintenance', label: 'Maintenance', items: [
      { id: 'system-health', label: 'System Health', href: '/system-health', icon: 'i-lucide-activity' },
      { id: 'dot-matrix-print', label: 'Dot Matrix Print', href: '/dot-matrix-print', icon: 'i-lucide-printer' },
      { id: 'runtime', label: 'Runtime Diagnostics', href: '/runtime-diagnostics', icon: 'i-lucide-stethoscope' },
      { id: 'backup', label: 'Backup Maintenance', href: '/backup-maintenance', icon: 'i-lucide-hard-drive-download' },
      { id: 'drive', label: 'Google Drive Backup', href: '/google-drive-backup', icon: 'i-lucide-cloud-upload' },
      { id: 'production', label: 'Production Readiness', href: '/production-readiness', icon: 'i-lucide-shield-check' },
      { id: 'support', label: 'Production Support', href: '/production-support', icon: 'i-lucide-life-buoy' }
    ] }
  ],
  inventory: [
    { key: 'catalog', label: 'Catalog', items: [
      { id: 'home', label: 'Inventory Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'products', label: 'Products', href: '/products', icon: 'i-lucide-boxes' },
      { id: 'categories', label: 'Categories', href: '/categories', icon: 'i-lucide-folder-tree' },
      { id: 'brands', label: 'Brands', href: '/brands', icon: 'i-lucide-tag' }
    ] },
    { key: 'operations', label: 'Operations', items: [
      { id: 'stock', label: 'Stock Operations', href: '/stock', icon: 'i-lucide-arrow-right-left' },
      { id: 'barcodes', label: 'Barcodes And Labels', href: '/barcodes', icon: 'i-lucide-scan-barcode' },
      { id: 'stock-audit', label: 'Stock Audit', href: '/stock-audit', icon: 'i-lucide-scan-line' },
      { id: 'stock-audit-reports', label: 'Stock Audit Reports', href: '/stock-audit-reports', icon: 'i-lucide-clipboard-list' },
      { id: 'stock-reports', label: 'Stock Reports', href: '/stock-reports', icon: 'i-lucide-clipboard-list' },
      { id: 'stock-history', label: 'Stock / Product History', href: '/stock-history', icon: 'i-lucide-history' },
      { id: 'stock-valuation-closure', label: 'Stock Valuation Closure', href: '/stock-valuation-closure', icon: 'i-lucide-shield-check' }
    ] }
  ],
  'final-accounts': [
    { key: 'statements', label: 'Statements', items: [
      { id: 'home', label: 'Final Accounts Home', href: '/', icon: 'i-lucide-layout-dashboard' },
        { id: 'chart-of-accounts', label: 'Chart Of Accounts', href: '/chart-of-accounts', icon: 'i-lucide-list-tree' },
        { id: 'fiscal-periods', label: 'Fiscal Periods', href: '/fiscal-periods', icon: 'i-lucide-calendar-range' },
        { id: 'general-ledger', label: 'General Ledger', href: '/general-ledger', icon: 'i-lucide-book-open-check' },
          { id: 'reports', label: 'Reports', href: '/reports', icon: 'i-lucide-scale' },
          { id: 'ca-workspace', label: 'CA Workspace', href: '/ca-workspace', icon: 'i-lucide-clipboard-check' },
          { id: 'closeout', label: 'Period Closeout', href: '/closeout', icon: 'i-lucide-lock-keyhole' },
          { id: 'projections', label: 'Projection Engine', href: '/projections', icon: 'i-lucide-trending-up' },
          { id: 'exchange', label: 'Tally Exchange', href: '/exchange', icon: 'i-lucide-package-check' },
          { id: 'posting-rules', label: 'Posting Rules', href: '/posting-rules', icon: 'i-lucide-route' },
        { id: 'setup', label: 'Setup', href: '/setup', icon: 'i-lucide-sliders-horizontal' }
      ] }
  ],
  communication: [
    { key: 'dashboard', label: 'Dashboard', items: [
      { id: 'home', label: 'Communication Home', href: '/', icon: 'i-lucide-layout-dashboard' },
      { id: 'mailbox', label: 'Mailbox', href: '/mailbox', icon: 'i-lucide-inbox' }
    ] },
    { key: 'admin', label: 'Providers & Setup', items: [
      { id: 'providers', label: 'Providers', href: '/providers', icon: 'i-lucide-server-cog' },
      { id: 'templates', label: 'Templates', href: '/templates', icon: 'i-lucide-file-text' },
      { id: 'queue', label: 'Queue & Log', href: '/queue', icon: 'i-lucide-list-checks' },
      { id: 'suppression', label: 'Suppression', href: '/suppression', icon: 'i-lucide-shield-off' }
    ] }
  ]
}

const menuGroups = computed(() => localMenus[effectiveAppId.value] ?? localMenus.main)

const navigationItems = computed<NavigationMenuItem[]>(() => menuGroups.value.map(group => ({
  label: group.label,
  icon: group.items[0]?.icon || 'i-lucide-folder',
  type: 'trigger',
  defaultOpen: group.items.some(item => isActive(item.href)),
  children: group.items.map(item => ({
    label: item.label,
    icon: item.icon,
    to: item.href,
    active: isActive(item.href),
    onSelect: () => {
      sidebarOpen.value = false
    }
  }))
})))

const statusMenuItems = computed<NavigationMenuItem[]>(() => [
  {
    label: workspaceLabel.value,
    icon: 'i-lucide-store',
    disabled: true
  },
  {
    label: currentClock.value,
    icon: 'i-lucide-clock-3',
    disabled: true
  },
  {
    label: `${apiHealth.value.label}: ${apiHealth.value.message}`,
    icon: apiHealth.value.state === 'live' ? 'i-lucide-wifi' : 'i-lucide-wifi-off',
    disabled: true
  },
  {
    label: `${version.stage} | v${version.version}`,
    icon: 'i-lucide-badge-info',
    disabled: true
  }
])

const supportItems = computed<NavigationMenuItem[]>(() => [{
  label: 'Status',
  icon: apiHealth.value.state === 'live' ? 'i-lucide-wifi' : 'i-lucide-wifi-off',
  badge: apiHealth.value.label,
  type: 'trigger',
  children: statusMenuItems.value
}, {
  label: 'Notifications',
  icon: 'i-lucide-bell',
  badge: '0',
  onSelect: () => {
    notificationsOpen.value = true
  }
}])

const footerToolItems = computed<DropdownMenuItem[]>(() => [
  dropdownRouteItem('Settings', 'i-lucide-sliders-horizontal', 'admin', '/settings'),
  dropdownRouteItem('System Health', 'i-lucide-activity', 'admin', '/system-health'),
  dropdownRouteItem('Dot Matrix Print', 'i-lucide-printer', 'admin', '/dot-matrix-print'),
  dropdownRouteItem('Runtime Diagnostics', 'i-lucide-stethoscope', 'admin', '/runtime-diagnostics'),
  dropdownRouteItem('Backup Maintenance', 'i-lucide-hard-drive-download', 'admin', '/backup-maintenance'),
  dropdownRouteItem('Google Drive Backup', 'i-lucide-cloud-upload', 'admin', '/google-drive-backup'),
  dropdownRouteItem('Production Readiness', 'i-lucide-shield-check', 'admin', '/production-readiness'),
  dropdownRouteItem('Production Support', 'i-lucide-life-buoy', 'admin', '/production-support'),
  dropdownRouteItem('Oracle Sync', 'i-lucide-database-zap', 'admin', '/oracle-sync'),
  dropdownRouteItem('Message Logs', 'i-lucide-list-collapse', 'admin', '/message-logs'),
  dropdownRouteItem('About Version', 'i-lucide-info', 'main', '/about-us')
])

const appSwitcherItems = computed<DropdownMenuItem[][]>(() => [appLinks.value.map(link => ({
  label: link.label,
  icon: link.current ? 'i-lucide-circle-check' : 'i-lucide-panels-top-left',
  disabled: link.current || !link.configured,
  onSelect: (event?: Event) => {
    event?.preventDefault()
    openShellHref(link.href)
  }
}))])

const userMenuItems = computed<DropdownMenuItem[][]>(() => [[{
  type: 'label',
  label: userMenuLabel.value,
  icon: authSnapshot.value.hasToken ? 'i-lucide-user-round-check' : 'i-lucide-user-round'
}], [{
  label: 'Back Office Profile',
  icon: 'i-lucide-user',
  disabled: !authSnapshot.value.hasToken,
  onSelect: (event?: Event) => {
    event?.preventDefault()
    openAppPath('main', '/profile')
  }
}, ...(isOwner.value && swalekhaUrl.value ? [{
  label: 'Swalekha (Personal)',
  icon: 'i-lucide-book-heart',
  onSelect: (event?: Event) => {
    event?.preventDefault()
    window.open(swalekhaUrl.value, '_blank', 'noopener')
  }
}] : []), {
  label: 'Theme',
  icon: 'i-lucide-palette',
  children: [{
    label: 'System',
    icon: 'i-lucide-monitor',
    type: 'checkbox',
    checked: colorMode.preference === 'system',
    onSelect: (event?: Event) => {
      event?.preventDefault()
      colorMode.preference = 'system'
    }
  }, {
    label: 'Dark',
    icon: 'i-lucide-moon',
    type: 'checkbox',
    checked: colorMode.preference === 'dark',
    onSelect: (event?: Event) => {
      event?.preventDefault()
      colorMode.preference = 'dark'
    }
  }, {
    label: 'Light',
    icon: 'i-lucide-sun',
    type: 'checkbox',
    checked: colorMode.preference === 'light',
    onSelect: (event?: Event) => {
      event?.preventDefault()
      colorMode.preference = 'light'
    }
  }]
}, {
  label: 'System Tools',
  icon: 'i-lucide-settings-2',
  children: footerToolItems.value
}], [{
  label: 'Log out',
  icon: 'i-lucide-log-out',
  disabled: !authSnapshot.value.hasToken,
  onSelect: logout
}]])

const searchGroups = computed(() => [{
  id: 'routes',
  label: `${appCopy.value.badge} routes`,
  items: menuGroups.value.flatMap(group => group.items.map(item => ({
    id: item.id,
    label: item.label,
    icon: item.icon,
    to: item.href
  })))
}, {
  id: 'apps',
  label: 'Garmetix apps',
  items: appLinks.value.filter(link => link.configured).map(link => ({
    id: link.id,
    label: link.label,
    icon: link.current ? 'i-lucide-circle-check' : 'i-lucide-panels-top-left',
    onSelect: () => openShellHref(link.href)
  }))
}])

function appDefaultBase(appId: FrontendAppId) {
  const bases: Record<FrontendAppId, string> = {
    main: '/',
    pos: '/pos/',
    hr: '/hr/',
    'ai-sense': '/ai-sense/',
    books: '/books/',
    crm: '/crm/',
    admin: '/admin/',
    inventory: '/inventory/',
    'final-accounts': '/final-accounts/',
    communication: '/communication/'
  }
  return bases[appId]
}

function normalizeShellHref(href?: string) {
  const raw = String(href || '/').trim()
  if (!raw) return '/'
  if (raw.startsWith('http://') || raw.startsWith('https://')) return raw
  const withLeadingSlash = raw.startsWith('/') ? raw : `/${raw}`
  return withLeadingSlash.endsWith('/') ? withLeadingSlash : `${withLeadingSlash}/`
}

function joinShellPath(baseHref: string | undefined, path: string) {
  const base = normalizeShellHref(baseHref)
  const child = path.startsWith('/') ? path : `/${path}`
  if (base.startsWith('http://') || base.startsWith('https://')) {
    return `${base.replace(/\/+$/, '')}${child}`
  }
  return base === '/' ? child : `${base.replace(/\/+$/, '')}${child}`
}

function openShellHref(href?: string) {
  const target = normalizeShellHref(href)
  if (!import.meta.client || !target) return
  window.location.assign(target)
}

function openAppPath(appId: FrontendAppId, path: string) {
  const link = appLinks.value.find(item => item.id === appId)
  const baseHref = link?.href || appDefaultBase(appId)
  openShellHref(joinShellPath(baseHref, path))
}

function dropdownRouteItem(label: string, icon: string, appId: FrontendAppId, path: string): DropdownMenuItem {
  return {
    label,
    icon,
    onSelect: (event?: Event) => {
      event?.preventDefault()
      openAppPath(appId, path)
    }
  }
}

function isActive(href: string) {
  return route.path === href || (href !== '/' && route.path.startsWith(`${href}/`))
}

function refreshAuthSnapshot() {
  authSnapshot.value = getAuthSessionSnapshot(window.localStorage)
}

function logout() {
  clearStoredSession(window.localStorage)
  refreshAuthSnapshot()
  navigateTo('/login')
}

defineShortcuts({
  n: () => {
    notificationsOpen.value = !notificationsOpen.value
  },
  a: () => {
    if (assistantEnabled.value && authSnapshot.value.hasToken) assistantOpen.value = !assistantOpen.value
  },
  'g-h': () => navigateTo('/'),
  'g-s': () => {
    const firstStoreRoute = menuGroups.value[0]?.items[0]?.href || '/'
    navigateTo(firstStoreRoute)
  }
})

onMounted(async () => {
  now.value = new Date()
  clockTimer = setInterval(() => { now.value = new Date() }, 1000)
  refreshAuthSnapshot()
  apiHealth.value = await checkApiHealth(apiBaseUrl.value)
})

onBeforeUnmount(() => {
  if (clockTimer) clearInterval(clockTimer)
})

watch(() => route.fullPath, () => {
  if (import.meta.client) refreshAuthSnapshot()
})

useHead(() => ({
  title: appCopy.value.title,
  bodyAttrs: {
    class: 'garmetix-dashboard-shell garmetix-modern-dashboard-shell'
  }
}))
</script>
