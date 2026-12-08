import { getFrontendEnvKeys, type GarmetixFrontendId } from './apps'

export type RouteMigrationStatus = 'legacy-only' | 'shell-ready' | 'planned' | 'migrating' | 'modular-ready'

export interface GarmetixRouteDefinition {
  id: string
  path: string
  label: string
  icon: string
  targetApp: GarmetixFrontendId
  moduleKey: string
  moduleLabel: string
  roles: string[]
  permissions?: string[]
  externalUrlEnvKey?: string
  externalUrlEnvAliases?: string[]
  legacyPath: string
  showInMenu: boolean
  status: RouteMigrationStatus
  notes?: string
}

export interface AppTargetLink {
  id: GarmetixFrontendId
  label: string
  href?: string
  configured: boolean
  current: boolean
}

type RouteInput = Omit<GarmetixRouteDefinition, 'externalUrlEnvKey' | 'externalUrlEnvAliases' | 'legacyPath' | 'showInMenu' | 'status'> &
  Partial<Pick<GarmetixRouteDefinition, 'externalUrlEnvKey' | 'externalUrlEnvAliases' | 'legacyPath' | 'showInMenu' | 'status'>>

export const routeRoles = {
  all: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant', 'CA', 'StoreManager', 'HrManager', 'Cashier', 'Salesman'],
  ownerAdmin: ['SuperAdmin', 'Owner', 'Admin'],
  superAdminOnly: ['SuperAdmin'],
  adminPower: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser'],
  storeOps: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'StoreManager'],
  pos: ['SuperAdmin', 'Owner', 'Admin', 'StoreManager', 'Cashier', 'Salesman'],
  hr: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'HrManager'],
  books: ['SuperAdmin', 'Owner', 'Admin', 'Accountant', 'CA'],
  finalAccounts: ['SuperAdmin', 'Owner', 'Admin', 'CA'],
  analytics: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant'],
  authenticated: ['Authenticated'],
  communication: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant', 'StoreManager', 'Salesman', 'HrManager'],
  communicationAdmin: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser']
} as const

export const routeModules = {
  dashboard: { label: 'Dashboards', icon: 'i-lucide-layout-dashboard', app: 'main' },
  sales: { label: 'Sales', icon: 'i-lucide-receipt', app: 'main' },
  pos: { label: 'POS', icon: 'i-lucide-scan-barcode', app: 'pos' },
  purchase: { label: 'Purchase', icon: 'i-lucide-shopping-bag', app: 'main' },
  inventory: { label: 'Inventory', icon: 'i-lucide-boxes', app: 'main' },
  accounting: { label: 'Accounting', icon: 'i-lucide-book-open-check', app: 'books' },
  gst: { label: 'GST & Taxes', icon: 'i-lucide-file-check-2', app: 'books' },
  crm: { label: 'CRM', icon: 'i-lucide-heart-handshake', app: 'crm' },
  reports: { label: 'Reports', icon: 'i-lucide-chart-column', app: 'main' },
  offBook: { label: 'Off Book', icon: 'i-lucide-wallet-cards', app: 'pos' },
  hr: { label: 'HR And Payroll', icon: 'i-lucide-user-round-check', app: 'hr' },
  admin: { label: 'Admin SaaS', icon: 'i-lucide-shield', app: 'admin' },
  data: { label: 'Data And Audit', icon: 'i-lucide-database', app: 'admin' },
  maintenance: { label: 'Maintenance', icon: 'i-lucide-wrench', app: 'admin' },
  aiSense: { label: 'AI Sense', icon: 'i-lucide-brain-circuit', app: 'ai-sense' },
  inventoryApp: { label: 'Inventory Management', icon: 'i-lucide-boxes', app: 'inventory' },
  finalAccounts: { label: 'Final Accounts', icon: 'i-lucide-landmark', app: 'final-accounts' },
  communication: { label: 'Communication & Mail', icon: 'i-lucide-mail', app: 'communication' },
  account: { label: 'Account', icon: 'i-lucide-circle-user-round', app: 'main' },
  help: { label: 'Help', icon: 'i-lucide-circle-help', app: 'main' },
  public: { label: 'Public', icon: 'i-lucide-info', app: 'main' }
} as const

function route(input: RouteInput): GarmetixRouteDefinition {
  const envKeys = input.targetApp === 'main' ? [] : getFrontendEnvKeys(input.targetApp)
  return {
    legacyPath: input.path,
    showInMenu: true,
    status: 'planned',
    externalUrlEnvKey: envKeys[0],
    externalUrlEnvAliases: envKeys.slice(1),
    ...input
  }
}

export const garmetixRoutes: GarmetixRouteDefinition[] = [
  route({ id: 'home', path: '/', label: 'Home', icon: 'i-lucide-house', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.authenticated], showInMenu: false, status: 'legacy-only' }),
  route({ id: 'module-fallback', path: '/:module', label: 'Module Fallback', icon: 'i-lucide-route', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.adminPower], showInMenu: false, status: 'legacy-only' }),

  route({ id: 'dashboard', path: '/dashboard', label: 'Dashboard', icon: 'i-lucide-layout-dashboard', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.all], status: 'shell-ready' }),
  route({ id: 'dashboard-todays', path: '/dashboard/todays', label: "Today's Dashboard", icon: 'i-lucide-calendar-days', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.all] }),
  route({ id: 'dashboard-store-manager', path: '/dashboard/store-manager', label: 'Store Manager Dashboard', icon: 'i-lucide-store', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.storeOps] }),
  route({ id: 'store-day', path: '/store-day', label: 'Store Day', icon: 'i-lucide-sun-medium', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.storeOps] }),
  route({ id: 'dashboard-business', path: '/dashboard/business', label: 'Business Dashboard', icon: 'i-lucide-chart-no-axes-combined', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics] }),
  route({ id: 'dashboard-map', path: '/dashboard/map', label: 'Store Map', icon: 'i-lucide-map', targetApp: 'main', moduleKey: 'dashboard', moduleLabel: 'Dashboards', roles: [...routeRoles.adminPower] }),

  route({ id: 'billing', path: '/billing', label: 'Sale Invoices', icon: 'i-lucide-receipt-text', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps] }),
  route({ id: 'vyapar-import', path: '/billing/vyapar-import', label: 'Vyapar Sale Import', icon: 'i-lucide-file-spreadsheet', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps] }),
  route({ id: 'vyapar-imported', path: '/billing/vyapar-imported', label: 'Vyapar Imported Invoices', icon: 'i-lucide-list', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps] }),
  route({ id: 'vyapar-import-batches', path: '/billing/vyapar-import-batches', label: 'Vyapar Import Batches', icon: 'i-lucide-layers', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps] }),
  route({ id: 'sales-calendar', path: '/billing/sales-calendar', label: 'Sales & Expense Calendar', icon: 'i-lucide-calendar-range', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant', 'StoreManager'] }),
  route({ id: 'posted-invoice', path: '/billing/posted-invoice', label: 'Posted Invoice Entry', icon: 'i-lucide-calendar-plus', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant'] }),
  route({ id: 'invoice-book-adjustment', path: '/billing/invoice-book-adjustment', label: 'Invoice Books Adjustment', icon: 'i-lucide-calendar-cog', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: ['SuperAdmin', 'Owner', 'Admin', 'Accountant'] }),
  route({ id: 'sale-returns-register', path: '/billing/sale-returns', label: 'Sale Return / Exchange Register', icon: 'i-lucide-undo-2', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps], notes: 'Lists completed sale returns and exchanges with original invoice and credit note linked.' }),
  route({ id: 'pos-home', path: '/', label: 'Home', icon: 'i-lucide-house', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], status: 'modular-ready' }),
  route({ id: 'pos-day-open', path: '/day-open', label: 'Day Open', icon: 'i-lucide-sunrise', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/store-day', status: 'modular-ready' }),
  route({ id: 'billing-new', path: '/sale', label: 'POS Sale Screen', icon: 'i-lucide-scan-barcode', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/billing/new', status: 'modular-ready', notes: 'Version6 POS first parity lane.' }),
  route({ id: 'pos-history', path: '/history', label: 'Sales History', icon: 'i-lucide-history', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/billing', status: 'modular-ready', notes: 'POS-facing sale listing with Digital Bill CRM visibility.' }),
  route({ id: 'pos-held-bills', path: '/hold-bills', label: 'Held Bills', icon: 'i-lucide-pause-circle', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/billing/new', status: 'modular-ready' }),
  route({ id: 'sales-return', path: '/returns', label: 'Sales Return', icon: 'i-lucide-undo-2', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/sales-return', status: 'modular-ready' }),
  route({ id: 'sales-return-new', path: '/return-new', label: 'New Sales Return', icon: 'i-lucide-undo-2', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], showInMenu: false, status: 'modular-ready', notes: 'Full-page sales return form opened from the Returns list or Sales History.' }),
  route({ id: 'sales-exchange-new', path: '/exchange-new', label: 'New Sales Exchange', icon: 'i-lucide-repeat-2', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], showInMenu: false, status: 'modular-ready', notes: 'Full-page sales exchange form opened from the Exchange list or Sales History.' }),
  route({ id: 'sales-exchange', path: '/exchange', label: 'Sales Exchange', icon: 'i-lucide-repeat-2', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/sales-return', status: 'modular-ready' }),
  route({ id: 'pos-returns-register', path: '/returns-register', label: 'Return / Exchange Register', icon: 'i-lucide-list-checks', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], status: 'modular-ready', notes: 'Lists completed sale returns and exchanges with original invoice and credit note linked.' }),
  route({ id: 'pos-print', path: '/print', label: 'Print Queue', icon: 'i-lucide-printer', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/billing', status: 'modular-ready' }),
  route({ id: 'pos-day-close', path: '/day-close', label: 'Day Close', icon: 'i-lucide-sunset', targetApp: 'pos', moduleKey: 'pos', moduleLabel: 'POS', roles: [...routeRoles.pos], legacyPath: '/store-day', status: 'modular-ready' }),
  route({ id: 'tailoring', path: '/tailoring', label: 'Tailoring', icon: 'i-lucide-scissors', targetApp: 'main', moduleKey: 'sales', moduleLabel: 'Sales', roles: [...routeRoles.storeOps] }),

  route({ id: 'purchase', path: '/purchase', label: 'Purchase', icon: 'i-lucide-shopping-bag', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-new', path: '/purchase/new', label: 'New Purchase', icon: 'i-lucide-plus', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-import', path: '/purchase/import', label: 'Import Supplier Invoice', icon: 'i-lucide-file-scan', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-import-acceptance', path: '/purchase/import-acceptance', label: 'Import Acceptance', icon: 'i-lucide-clipboard-check', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-import-profiles', path: '/purchase/import-profiles', label: 'Import Learning', icon: 'i-lucide-brain-circuit', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-return', path: '/purchase-return', label: 'Purchase Return', icon: 'i-lucide-rotate-ccw', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-goods-return-new', path: '/purchase-return/goods-return', label: 'New Goods Return', icon: 'i-lucide-package-minus', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'vendors', path: '/vendors', label: 'Vendors', icon: 'i-lucide-truck', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: [...routeRoles.storeOps] }),
  route({ id: 'purchase-vendor-payable-reconciliation', path: '/purchase/vendor-payable-reconciliation', label: 'Vendor Payable Reco', icon: 'i-lucide-shield-check', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant'] }),
  route({ id: 'purchase-return-advanced-settlement', path: '/purchase-return/advanced-settlement', label: 'Return Settlement QA', icon: 'i-lucide-shield-check', targetApp: 'main', moduleKey: 'purchase', moduleLabel: 'Purchase', roles: ['SuperAdmin', 'Owner', 'Admin', 'PowerUser', 'Accountant', 'StoreManager'] }),
  route({ id: 'vendor-payments', path: '/vendor-payments', label: 'Vendor Payments', icon: 'i-lucide-hand-coins', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'vendor-settlements', path: '/vendor-settlements', label: 'Vendor Settlements', icon: 'i-lucide-scale', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),

  route({ id: 'inventory', path: '/inventory', label: 'Inventory', icon: 'i-lucide-boxes', targetApp: 'main', moduleKey: 'inventory', moduleLabel: 'Inventory', roles: [...routeRoles.storeOps] }),
  route({ id: 'stock-operations', path: '/stock-operations', label: 'Stock Operations', icon: 'i-lucide-package-plus', targetApp: 'main', moduleKey: 'inventory', moduleLabel: 'Inventory', roles: [...routeRoles.storeOps] }),

  route({ id: 'inventory-app-home', path: '/', label: 'Inventory Home', icon: 'i-lucide-layout-dashboard', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], showInMenu: false, status: 'shell-ready' }),
  route({ id: 'inventory-app-products', path: '/products', label: 'Products', icon: 'i-lucide-boxes', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-categories', path: '/categories', label: 'Categories', icon: 'i-lucide-folder-tree', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-brands', path: '/brands', label: 'Brands', icon: 'i-lucide-tag', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-barcodes', path: '/barcodes', label: 'Barcodes And Labels', icon: 'i-lucide-scan-barcode', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock', path: '/stock', label: 'Stock Operations', icon: 'i-lucide-arrow-right-left', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock-audit', path: '/stock-audit', label: 'Stock Audit', icon: 'i-lucide-scan-line', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock-audit-reports', path: '/stock-audit-reports', label: 'Stock Audit Reports', icon: 'i-lucide-clipboard-list', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock-reports', path: '/stock-reports', label: 'Stock Reports', icon: 'i-lucide-clipboard-list', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock-history', path: '/stock-history', label: 'Stock / Product History', icon: 'i-lucide-history', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'inventory-app-stock-valuation-closure', path: '/stock-valuation-closure', label: 'Stock Valuation Closure', icon: 'i-lucide-shield-check', targetApp: 'inventory', moduleKey: 'inventoryApp', moduleLabel: 'Inventory Management', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'ai-stock-reports-preview', path: '/stock-reports-preview', label: 'Stock Reports (Preview)', icon: 'i-lucide-clipboard-list', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics] }),

  route({ id: 'accounting', path: '/accounting', label: 'Accounting', icon: 'i-lucide-book-open-check', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books], status: 'shell-ready' }),
  route({ id: 'final-accounts-home', path: '/', label: 'Final Accounts Home', icon: 'i-lucide-layout-dashboard', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'Hidden BS-01 shell; module is disabled until setup enables FINAL_ACCOUNTS.' }),
  route({ id: 'final-accounts-setup', path: '/setup', label: 'Final Accounts Setup', icon: 'i-lucide-sliders-horizontal', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.ownerAdmin], showInMenu: false, status: 'shell-ready' }),
  route({ id: 'final-accounts-chart-of-accounts', path: '/chart-of-accounts', label: 'Chart Of Accounts', icon: 'i-lucide-list-tree', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-02 isolated chart of accounts setup.' }),
  route({ id: 'final-accounts-fiscal-periods', path: '/fiscal-periods', label: 'Fiscal Periods', icon: 'i-lucide-calendar-range', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-02 isolated fiscal year and period setup.' }),
  route({ id: 'final-accounts-general-ledger', path: '/general-ledger', label: 'General Ledger', icon: 'i-lucide-book-open-check', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-03 isolated general ledger journals.' }),
  route({ id: 'final-accounts-reports', path: '/reports', label: 'Reports', icon: 'i-lucide-scale', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-06 General Ledger report and Trial Balance.' }),
  route({ id: 'final-accounts-ca-workspace', path: '/ca-workspace', label: 'CA Workspace', icon: 'i-lucide-clipboard-check', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-09 CA adjustment workspace.' }),
  route({ id: 'final-accounts-closeout', path: '/closeout', label: 'Period Closeout', icon: 'i-lucide-lock-keyhole', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-10 period and year close workflow.' }),
  route({ id: 'final-accounts-projections', path: '/projections', label: 'Projection Engine', icon: 'i-lucide-trending-up', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-11 scenario projection engine.' }),
  route({ id: 'final-accounts-exchange', path: '/exchange', label: 'Tally Exchange', icon: 'i-lucide-package-check', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-12 TallyPrime exchange and CA package.' }),
  route({ id: 'final-accounts-posting-rules', path: '/posting-rules', label: 'Posting Rules', icon: 'i-lucide-route', targetApp: 'final-accounts', moduleKey: 'finalAccounts', moduleLabel: 'Final Accounts', roles: [...routeRoles.finalAccounts], showInMenu: false, status: 'shell-ready', notes: 'BS-04 posting-rule and mapping validation framework.' }),
  route({ id: 'communication-home', path: '/', label: 'Communication Home', icon: 'i-lucide-layout-dashboard', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communication], showInMenu: false, status: 'shell-ready', notes: 'CM-01/05 dashboard shell; more panels arrive as later CM stages land.' }),
  route({ id: 'communication-providers', path: '/providers', label: 'Providers', icon: 'i-lucide-server-cog', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communicationAdmin], showInMenu: false, status: 'shell-ready', notes: 'CM-05 provider/credential setup (Brevo API, SMTP presets, LocalMasterOnly fallback).' }),
  route({ id: 'communication-templates', path: '/templates', label: 'Templates', icon: 'i-lucide-file-text', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communicationAdmin], showInMenu: false, status: 'shell-ready', notes: 'CM-06 template CRUD/versioning/approval/preview/test-send.' }),
  route({ id: 'communication-mailbox', path: '/mailbox', label: 'Mailbox', icon: 'i-lucide-inbox', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communication], showInMenu: false, status: 'shell-ready', notes: 'CM-07 inbox/sent/drafts/archive/trash, compose, reply/reply-all, attachments.' }),
  route({ id: 'communication-queue', path: '/queue', label: 'Queue & Log', icon: 'i-lucide-list-checks', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communicationAdmin], showInMenu: false, status: 'shell-ready', notes: 'CM-09 queue/log with delivery timeline, retry/cancel/reschedule/restore.' }),
  route({ id: 'communication-suppression', path: '/suppression', label: 'Suppression', icon: 'i-lucide-shield-off', targetApp: 'communication', moduleKey: 'communication', moduleLabel: 'Communication & Mail', roles: [...routeRoles.communicationAdmin], showInMenu: false, status: 'shell-ready', notes: 'CM-09 bounce/complaint/invalid/manual suppression list, audited removal.' }),
  route({ id: 'accountant-review', path: '/accountant-review', label: 'Accountant Review', icon: 'i-lucide-clipboard-check', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'day-book', path: '/day-book', label: 'Day Book', icon: 'i-lucide-book-open-check', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'ledgers', path: '/ledgers', label: 'Ledgers', icon: 'i-lucide-book-open', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'banking', path: '/banking', label: 'Banking', icon: 'i-lucide-piggy-bank', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'edc-settlement', path: '/edc-settlement', label: 'EDC / POS Settlement', icon: 'i-lucide-credit-card', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'financial-year-locks', path: '/financial-year-locks', label: 'Financial Year Locks', icon: 'i-lucide-lock-keyhole', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'books-audit', path: '/audit', label: 'Books Audit', icon: 'i-lucide-search-check', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books], notes: 'Accounting-scoped audit view; admin app keeps full audit ownership.' }),
  route({ id: 'books-message-logs', path: '/message-logs', label: 'Books Message Logs', icon: 'i-lucide-message-square-warning', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books], notes: 'Accounting-scoped message log view; admin app keeps full log ownership.' }),
  route({ id: 'petty-cash', path: '/petty-cash', label: 'Petty Cash', icon: 'i-lucide-wallet', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'cash-details', path: '/cash-details', label: 'Cash Details', icon: 'i-lucide-banknote', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'vouchers', path: '/vouchers', label: 'Vouchers', icon: 'i-lucide-file-signature', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'debit-notes', path: '/debit-notes', label: 'Debit Notes', icon: 'i-lucide-file-minus-2', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books] }),
  route({ id: 'debit-note-detail', path: '/debit-notes/:id', label: 'Debit Note Detail', icon: 'i-lucide-file-minus-2', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books], showInMenu: false }),
  route({ id: 'debit-note-new', path: '/debit-notes/new', label: 'New Debit Note', icon: 'i-lucide-plus', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books] }),
  route({ id: 'credit-notes', path: '/credit-notes', label: 'Credit Notes', icon: 'i-lucide-file-plus-2', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books] }),
  route({ id: 'credit-note-detail', path: '/credit-notes/:id', label: 'Credit Note Detail', icon: 'i-lucide-file-plus-2', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books], showInMenu: false }),
  route({ id: 'credit-note-new', path: '/credit-notes/new', label: 'New Credit Note', icon: 'i-lucide-plus', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books] }),
  route({ id: 'commercial-notes', path: '/commercial-notes', label: 'Commercial Notes', icon: 'i-lucide-files', targetApp: 'books', moduleKey: 'notes', moduleLabel: 'Notes', roles: [...routeRoles.books] }),

  route({ id: 'gst-tax-dashboard', path: '/gst-tax-dashboard', label: 'GST & Taxes Dashboard', icon: 'i-lucide-layout-dashboard', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-setup', path: '/gst-tax-setup', label: 'GST API Setup', icon: 'i-lucide-plug-zap', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'gst-tax-gstin-verify', path: '/gst-tax-gstin-verify', label: 'GSTIN Verification', icon: 'i-lucide-badge-check', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-hsn', path: '/gst-tax-hsn', label: 'HSN / SAC Master', icon: 'i-lucide-table-properties', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-rates', path: '/gst-tax-rates', label: 'GST Rate Master', icon: 'i-lucide-percent', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-audit', path: '/gst-tax-audit', label: 'GST Audit', icon: 'i-lucide-search-check', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-sale-review', path: '/gst-tax-sale-review', label: 'Sale GST Review', icon: 'i-lucide-receipt-text', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-purchase-review', path: '/gst-tax-purchase-review', label: 'Purchase GST Review', icon: 'i-lucide-truck', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-itc-register', path: '/gst-tax-itc-register', label: 'ITC Register', icon: 'i-lucide-scroll-text', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-einvoice-ewaybill', path: '/gst-tax-einvoice-ewaybill', label: 'E-Invoice & E-Way Bill', icon: 'i-lucide-qr-code', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-tax-api-logs', path: '/gst-tax-api-logs', label: 'GST API Logs', icon: 'i-lucide-list-checks', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'gst-returns', path: '/gst-returns', label: 'GST Returns', icon: 'i-lucide-file-check-2', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-reports', path: '/gst-reports', label: 'GST Reports', icon: 'i-lucide-chart-column', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-production', path: '/gst-production', label: 'GST Production', icon: 'i-lucide-factory', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'accounting-gst-validation', path: '/accounting-gst-validation', label: 'Accounting/GST Validation', icon: 'i-lucide-shield-check', targetApp: 'books', moduleKey: 'gst', moduleLabel: 'GST & Taxes', roles: [...routeRoles.books] }),
  route({ id: 'gst-final-acceptance', path: '/gst-final-acceptance', label: 'GST Final Acceptance', icon: 'i-lucide-badge-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'crm-home', path: '/', label: 'CRM Home', icon: 'i-lucide-heart-handshake', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], legacyPath: '/customers', status: 'shell-ready', showInMenu: false }),
  route({ id: 'customers', path: '/customers', label: 'Customers', icon: 'i-lucide-users', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'live' }),
  route({ id: 'customer-detail', path: '/customers/:id', label: 'Customer Detail', icon: 'i-lucide-user-round', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], showInMenu: false, status: 'live' }),
  route({ id: 'customer-new', path: '/customers/new', label: 'New Customer', icon: 'i-lucide-user-plus', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'live' }),
  route({ id: 'customer-dues-reconciliation', path: '/customers/dues-reconciliation', label: 'Dues Reconciliation', icon: 'i-lucide-wallet-cards', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'ledger-statement', path: '/ledger-statement', label: 'Ledger / Party Statement', icon: 'i-lucide-file-search', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'parties', path: '/parties', label: 'Parties', icon: 'i-lucide-contact-round', targetApp: 'books', moduleKey: 'accounting', moduleLabel: 'Accounting', roles: [...routeRoles.books] }),
  route({ id: 'loyalty', path: '/loyalty', label: 'Loyalty', icon: 'i-lucide-gift', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'digital-bills', path: '/marketing/digital-bills', label: 'Digital Bills', icon: 'i-lucide-receipt-text', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'digital-bill-analytics', path: '/marketing/digital-bill-analytics', label: 'Digital Bill Analytics', icon: 'i-lucide-chart-no-axes-combined', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.analytics], status: 'shell-ready' }),
  route({ id: 'customer-feedback', path: '/marketing/customer-feedback', label: 'Customer Feedback', icon: 'i-lucide-message-square-heart', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'review-settings', path: '/marketing/review-settings', label: 'Review Settings', icon: 'i-lucide-star', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),
  route({ id: 'whatsapp-settings', path: '/marketing/whatsapp-settings', label: 'WhatsApp Settings', icon: 'i-lucide-message-circle', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),
  route({ id: 'whatsapp-logs', path: '/marketing/whatsapp-logs', label: 'WhatsApp Logs', icon: 'i-lucide-message-square-text', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.storeOps], status: 'shell-ready' }),
  route({ id: 'ad-banners', path: '/marketing/ad-banners', label: 'Ad Banners', icon: 'i-lucide-badge-percent', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),
  route({ id: 'campaign-audiences', path: '/marketing/campaign-audiences', label: 'Campaign Audiences', icon: 'i-lucide-users-round', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),
  route({ id: 'campaigns', path: '/marketing/campaigns', label: 'Campaigns', icon: 'i-lucide-megaphone', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),
  route({ id: 'digital-bill-acceptance', path: '/marketing/digital-bill-acceptance', label: 'Digital Bill Acceptance', icon: 'i-lucide-badge-check', targetApp: 'crm', moduleKey: 'crm', moduleLabel: 'CRM', roles: [...routeRoles.adminPower], status: 'shell-ready' }),

  route({ id: 'reports', path: '/reports', label: 'Reports', icon: 'i-lucide-chart-column', targetApp: 'main', moduleKey: 'reports', moduleLabel: 'Reports', roles: [...routeRoles.analytics] }),
  route({ id: 'document-scan', path: '/document-scan', label: 'Document Scan', icon: 'i-lucide-scan-line', targetApp: 'main', moduleKey: 'reports', moduleLabel: 'Reports', roles: [...routeRoles.storeOps] }),
  route({ id: 'print-final-acceptance', path: '/print-final-acceptance', label: 'Print Final Acceptance', icon: 'i-lucide-printer-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'barcode-final-acceptance', path: '/barcode-final-acceptance', label: 'Barcode Final Acceptance', icon: 'i-lucide-barcode', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'non-gst-goods', path: '/non-gst-goods', label: 'Non-GST Goods', icon: 'i-lucide-package-x', targetApp: 'pos', moduleKey: 'offBook', moduleLabel: 'Off Book', roles: [...routeRoles.pos] }),
  route({ id: 'cash-vouchers', path: '/cash-vouchers', label: 'Cash Vouchers', icon: 'i-lucide-wallet-cards', targetApp: 'pos', moduleKey: 'offBook', moduleLabel: 'Off Book', roles: [...routeRoles.pos] }),

  route({ id: 'hr', path: '/employees', label: 'Employees', icon: 'i-lucide-users-round', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr], status: 'shell-ready' }),
  route({ id: 'hr-benefits', path: '/hr-benefits', label: 'HR Benefits', icon: 'i-lucide-heart-handshake', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'payroll', path: '/payroll', label: 'Payroll', icon: 'i-lucide-receipt-indian-rupee', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'payroll-finalization', path: '/payroll/finalization', label: 'Payroll Finalization', icon: 'i-lucide-clipboard-check', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr], status: 'modular-ready' }),
  route({ id: 'attendance', path: '/attendance', label: 'Attendance', icon: 'i-lucide-calendar-check', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-dash', path: '/attendance-dash', label: 'Attendance Dashboard', icon: 'i-lucide-calendar-check', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-today', path: '/attendance/today', label: 'Today Attendance', icon: 'i-lucide-calendar-check-2', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-employee-calendar', path: '/attendance/employee-calendar', label: 'Employee Calendar', icon: 'i-lucide-calendar-days', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-monthly', path: '/attendance/monthly', label: 'Monthly Attendance', icon: 'i-lucide-calendar-range', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-manual-punch', path: '/attendance/manual-punch', label: 'Manual Punch', icon: 'i-lucide-hand', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-shifts', path: '/attendance/shifts', label: 'Attendance Shifts', icon: 'i-lucide-clock-3', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-shift-rules', path: '/attendance/shift-rules', label: 'Employee Shift Rules', icon: 'i-lucide-route', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.adminPower], status: 'modular-ready' }),
  route({ id: 'attendance-policies', path: '/attendance/policies', label: 'Attendance Policies', icon: 'i-lucide-scroll-text', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-devices', path: '/attendance/devices', label: 'Kiosk Devices', icon: 'i-lucide-fingerprint', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-kiosk', path: '/attendance/kiosk', label: 'Attendance Kiosk', icon: 'i-lucide-tablet-smartphone', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-kiosk-monitor', path: '/attendance/kiosk-monitor', label: 'Kiosk Monitor', icon: 'i-lucide-monitor-dot', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-mobile-kiosk', path: '/attendance/mobile-kiosk', label: 'Mobile Kiosk', icon: 'i-lucide-smartphone', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-mobile-kiosk-rehearsal', path: '/attendance/mobile-kiosk-rehearsal', label: 'Mobile Kiosk Rehearsal', icon: 'i-lucide-smartphone-nfc', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-photo-review', path: '/attendance/photo-review', label: 'Photo Review', icon: 'i-lucide-image-check', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-biometric-enrollment', path: '/attendance/biometric-enrollment', label: 'Biometric Enrollment', icon: 'i-lucide-fingerprint', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-face-liveness', path: '/attendance/face-liveness', label: 'Face Liveness', icon: 'i-lucide-scan-face', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-regularization', path: '/attendance/regularization', label: 'Regularization', icon: 'i-lucide-calendar-clock', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-payroll-summary', path: '/attendance/payroll-summary', label: 'Payroll Summary', icon: 'i-lucide-table-properties', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-payroll-review', path: '/attendance/payroll-review', label: 'Payroll Review', icon: 'i-lucide-clipboard-check', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-salary-draft', path: '/attendance/salary-draft', label: 'Salary Draft', icon: 'i-lucide-file-pen-line', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-salary-payment', path: '/attendance/salary-payment', label: 'Salary Payment', icon: 'i-lucide-badge-indian-rupee', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-device-bridge', path: '/attendance/device-bridge', label: 'Device Bridge', icon: 'i-lucide-cable', targetApp: 'hr', moduleKey: 'hr', moduleLabel: 'HR And Payroll', roles: [...routeRoles.hr] }),
  route({ id: 'attendance-final-acceptance', path: '/attendance/final-acceptance', label: 'Attendance Final Acceptance', icon: 'i-lucide-badge-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'ai-sales-analysis', path: '/sales-analysis', label: 'Sales Analysis', icon: 'i-lucide-trending-up', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/dashboard/business' }),
  route({ id: 'ai-purchase-analysis', path: '/purchase-analysis', label: 'Purchase Analysis', icon: 'i-lucide-chart-column-increasing', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/reports' }),
  route({ id: 'ai-profit-analysis', path: '/profit-analysis', label: 'Profit Analysis', icon: 'i-lucide-chart-pie', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/reports' }),
  route({ id: 'ai-stock-risk', path: '/stock-risk', label: 'Stock Risk', icon: 'i-lucide-package-search', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/stock-reports' }),
  route({ id: 'ai-vendor-analysis', path: '/vendor-analysis', label: 'Vendor Analysis', icon: 'i-lucide-truck', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/vendor-settlements' }),
  route({ id: 'ai-customer-analysis', path: '/customer-analysis', label: 'Customer Analysis', icon: 'i-lucide-users', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/customers' }),
  route({ id: 'ai-daily-summary', path: '/daily-summary', label: 'Daily Summary', icon: 'i-lucide-calendar-days', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/dashboard/todays' }),
  route({ id: 'ai-monthly-summary', path: '/monthly-summary', label: 'Monthly Summary', icon: 'i-lucide-calendar-range', targetApp: 'ai-sense', moduleKey: 'aiSense', moduleLabel: 'AI Sense', roles: [...routeRoles.analytics], legacyPath: '/reports' }),

  route({ id: 'setup', path: '/setup', label: 'Company Setup', icon: 'i-lucide-building-2', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'client-onboarding', path: '/client-onboarding', label: 'Client Onboarding', icon: 'i-lucide-handshake', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'saas-manager', path: '/saas', label: 'SaaS Manager', icon: 'i-lucide-network', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.superAdminOnly], notes: 'SuperAdmin-only platform-operator console: SaaS Clients/Plans/Tokens/Subscriptions.' }),
  route({ id: 'subscription', path: '/subscription', label: 'Subscription', icon: 'i-lucide-badge-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'af-ss', path: '/af-ss', label: 'AF SS', icon: 'i-lucide-settings-2', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'access', path: '/access', label: 'Users And Roles', icon: 'i-lucide-shield-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'permission-final-acceptance', path: '/permission-final-acceptance', label: 'Permission Final Acceptance', icon: 'i-lucide-badge-check', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'import-export', path: '/import-export', label: 'Import Export', icon: 'i-lucide-arrow-up-down', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'data-consistency', path: '/data-consistency', label: 'Data Consistency', icon: 'i-lucide-database-zap', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'message-logs', path: '/message-logs', label: 'Message Logs', icon: 'i-lucide-message-square-warning', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'audit', path: '/audit', label: 'Audit', icon: 'i-lucide-search-check', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'audit-trail-final', path: '/audit-trail-final', label: 'Audit Trail Final', icon: 'i-lucide-list-checks', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'ui-audit', path: '/ui-audit', label: 'UI Audit', icon: 'i-lucide-monitor-check', targetApp: 'admin', moduleKey: 'data', moduleLabel: 'Data And Audit', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'system-health', path: '/system-health', label: 'System Health', icon: 'i-lucide-heart-pulse', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'dot-matrix-print', path: '/dot-matrix-print', label: 'Dot Matrix Print', icon: 'i-lucide-printer', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'runtime-diagnostics', path: '/runtime-diagnostics', label: 'Runtime Diagnostics', icon: 'i-lucide-bug', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'backup-maintenance', path: '/backup-maintenance', label: 'Backup Maintenance', icon: 'i-lucide-hard-drive-download', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'google-drive-backup', path: '/google-drive-backup', label: 'Google Drive Backup', icon: 'i-lucide-cloud-upload', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'production-readiness', path: '/production-readiness', label: 'Production Readiness', icon: 'i-lucide-rocket', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'production-final-acceptance', path: '/production-final-acceptance', label: 'Production Final Acceptance', icon: 'i-lucide-badge-check', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'stage10-final-acceptance', path: '/stage10-final-acceptance', label: 'Stage 10 Final Acceptance', icon: 'i-lucide-flag', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'stage10k-operator-acceptance', path: '/stage10k-operator-acceptance', label: 'Operator Acceptance', icon: 'i-lucide-clipboard-check', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'production-support', path: '/production-support', label: 'Production Support', icon: 'i-lucide-life-buoy', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'production-rehearsal', path: '/production-rehearsal', label: 'Production Rehearsal', icon: 'i-lucide-play-circle', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'email-delivery', path: '/email-delivery', label: 'Email Delivery', icon: 'i-lucide-mail-check', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'license-activation', path: '/license-activation', label: 'License Activation', icon: 'i-lucide-key-round', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'configuration', path: '/configuration', label: 'Configuration', icon: 'i-lucide-server-cog', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin], notes: 'App owner/developer env-var configuration - Database, JWT, Email, License, GSTIN, Cloudflare, etc.' }),
  route({ id: 'settings', path: '/settings', label: 'Settings', icon: 'i-lucide-sliders-horizontal', targetApp: 'admin', moduleKey: 'admin', moduleLabel: 'Admin SaaS', roles: [...routeRoles.ownerAdmin], notes: 'Client-facing, non-env settings - applies immediately, no restart.' }),
  route({ id: 'stage8g-completion', path: '/stage8g-completion', label: 'Stage 8G Completion', icon: 'i-lucide-flag-triangle-right', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'post-go-live-acceptance', path: '/post-go-live-acceptance', label: 'Post Go-Live Acceptance', icon: 'i-lucide-clipboard-check', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'release-stabilization', path: '/release-stabilization', label: 'Release Stabilization', icon: 'i-lucide-shield-check', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'oracle-sync', path: '/oracle-sync', label: 'Oracle Sync', icon: 'i-lucide-refresh-cw', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),
  route({ id: 'system-info', path: '/system-info', label: 'System Info', icon: 'i-lucide-info', targetApp: 'admin', moduleKey: 'maintenance', moduleLabel: 'Maintenance', roles: [...routeRoles.ownerAdmin] }),

  route({ id: 'profile', path: '/profile', label: 'Profile', icon: 'i-lucide-circle-user-round', targetApp: 'main', moduleKey: 'account', moduleLabel: 'Account', roles: [...routeRoles.authenticated] }),
  route({ id: 'access-denied', path: '/access-denied', label: 'Access Denied', icon: 'i-lucide-ban', targetApp: 'main', moduleKey: 'account', moduleLabel: 'Account', roles: [...routeRoles.authenticated], showInMenu: false }),
  route({ id: 'about-us', path: '/about-us', label: 'About Us', icon: 'i-lucide-info', targetApp: 'main', moduleKey: 'help', moduleLabel: 'Help', roles: [...routeRoles.authenticated] }),
  route({ id: 'contact-us', path: '/contact-us', label: 'Contact Us', icon: 'i-lucide-phone', targetApp: 'main', moduleKey: 'help', moduleLabel: 'Help', roles: [...routeRoles.authenticated] }),
  route({ id: 'faq', path: '/faq', label: 'FAQ', icon: 'i-lucide-circle-help', targetApp: 'main', moduleKey: 'help', moduleLabel: 'Help', roles: [...routeRoles.authenticated] })
]

export function getRoutesForApp(appId: GarmetixFrontendId) {
  return garmetixRoutes.filter(route => route.targetApp === appId)
}

export function getMenuRoutesForApp(appId: GarmetixFrontendId) {
  return getRoutesForApp(appId).filter(route => route.showInMenu)
}

export function getRouteByPath(path: string) {
  return garmetixRoutes.find(route => route.path === path || route.legacyPath === path)
}

export function getRoutesByModule(moduleKey: string) {
  return garmetixRoutes.filter(route => route.moduleKey === moduleKey)
}

export function getRouteTargetUrl(routeDefinition: GarmetixRouteDefinition, env: Record<string, string | undefined>) {
  if (routeDefinition.targetApp === 'main') return routeDefinition.path

  const keys = [routeDefinition.externalUrlEnvKey, ...(routeDefinition.externalUrlEnvAliases ?? [])].filter(Boolean) as string[]
  const baseUrl = keys.map(key => env[key]).find(Boolean)
  if (!baseUrl) return routeDefinition.legacyPath

  return `${baseUrl.replace(/\/+$/, '')}/${routeDefinition.path.replace(/^\/+/, '')}`
}

export function buildAppTargetLinks(env: Record<string, string | undefined>, currentApp?: GarmetixFrontendId): AppTargetLink[] {
  const appLabels: Record<GarmetixFrontendId, string> = {
    main: 'Back Office',
    pos: 'POS',
    hr: 'HR',
    'ai-sense': 'AI Sense',
    books: 'Books',
    crm: 'CRM',
    admin: 'Admin',
    inventory: 'Inventory',
    'final-accounts': 'Final Accounts'
  }

  return (Object.keys(appLabels) as GarmetixFrontendId[]).map(id => {
    const href = getFrontendEnvKeys(id).map(key => env[key]).find(Boolean)
    return {
      id,
      label: appLabels[id],
      href,
      configured: Boolean(href),
      current: id === currentApp
    }
  })
}
