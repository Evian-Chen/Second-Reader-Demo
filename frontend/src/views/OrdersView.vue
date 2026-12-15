<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { useI18n } from 'vue-i18n'
import { errorMessage } from '@/i18n/errors'
import { formatPrice } from '@/i18n/format'
import { notify } from '@/utils/toast'
import { secondReaderService } from '@/services/secondReaderService'
import type { MyWaitlistEntryDto, OrderDto, OrderItemDto } from '@/api/types/secondReader'
import { isDemoMode } from '@/config/demoMode'
import { demoMyWaitingBooks, demoOrders, demoSales } from '@/data/demoMocks'
import { orderItemStatusLabel, payMethodLabel, deliveryMethodLabel } from '@/utils/orderDisplay'
import { formatTimeAgo } from '@/utils/timeFormat'
import { encodeRouteGuid } from '@/utils/routeObfuscation'

const { t } = useI18n()

const tab = ref<'buy' | 'sell' | 'queue'>('buy')
const orders = ref<OrderDto[]>([])
const sales = ref<OrderItemDto[]>([])
const waiting = ref<MyWaitlistEntryDto[]>([])
const loading = ref(false)
const error = ref('')

type FlatLine = {
  id: string
  orderId: string
  createdAt: string
  orderItem: OrderItemDto
}

const buyLines = ref<FlatLine[]>([])

function flattenOrders(ods: OrderDto[]) {
  const lines: FlatLine[] = []
  for (const o of ods) {
    for (const it of o.orderItems) {
      lines.push({ id: it.id, orderId: o.orderId, createdAt: o.createdAt, orderItem: it })
    }
  }
  lines.sort((a, b) => new Date(b.createdAt).getTime() - new Date(a.createdAt).getTime())
  buyLines.value = lines
}

const fetchAll = async () => {
  if (isDemoMode) {
    orders.value = demoOrders
    sales.value = [...demoSales]
    waiting.value = [...demoMyWaitingBooks]
    flattenOrders(demoOrders)
    return
  }
  loading.value = true
  error.value = ''
  try {
    const [oRes, sRes, wRes] = await Promise.all([
      secondReaderService.getOrders(),
      secondReaderService.getSales(),
      secondReaderService.getMyWaitingBooks(),
    ])
    orders.value = oRes.data
    sales.value = sRes.data
    waiting.value = wRes.data
    flattenOrders(oRes.data)
  } catch (err) {
    error.value = errorMessage(err, 'orders.loadFailed')
  } finally {
    loading.value = false
  }
}

const confirmReceive = async (orderItemId: string) => {
  if (isDemoMode) {
    notify.success(t('orders.demoReceiveConfirmed'))
    return
  }
  try {
    await secondReaderService.completePurchaseOrderItem(orderItemId)
    notify.success(t('orders.receiveConfirmed'))
    await fetchAll()
  } catch (err) {
    notify.error(errorMessage(err, 'orders.actionFailed'))
  }
}

const viewDetail = (line: FlatLine) => {
  const it = line.orderItem
  notify.info(
    t('orders.detailSummary', {
      orderId: line.orderId.slice(0, 8),
      title: it.bookTitle,
      status: orderItemStatusLabel(it.orderItemStatus),
    }),
  )
}

const updateSale = async (id: string, action: 'accept' | 'reject' | 'complete') => {
  if (isDemoMode) {
    notify.info(t('orders.demoSimulated', { action }))
    return
  }
  try {
    if (action === 'accept') await secondReaderService.acceptSaleItem(id)
    if (action === 'reject') await secondReaderService.rejectSaleItem(id)
    if (action === 'complete') await secondReaderService.completeSaleItem(id)
    await fetchAll()
  } catch (err) {
    notify.error(errorMessage(err, 'orders.actionFailed'))
  }
}

const formatDate = (iso: string) => {
  try {
    return iso.slice(0, 10)
  } catch {
    return iso
  }
}

onMounted(fetchAll)
</script>

<template>
  <section class="page">
    <header class="head">
      <h1>{{ t('orders.title') }}</h1>
      <p class="sub">{{ t('orders.subtitle') }}</p>
    </header>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode" class="muted">{{ t('common.state.loading') }}</p>

    <div v-else class="tabs">
      <button
        type="button"
        :class="['tab', { active: tab === 'buy' }]"
        @click="tab = 'buy'"
      >
        {{ t('orders.tabs.buy') }}
      </button>
      <button
        type="button"
        :class="['tab', { active: tab === 'sell' }]"
        @click="tab = 'sell'"
      >
        {{ t('orders.tabs.sell') }}
      </button>
      <button
        type="button"
        :class="['tab', { active: tab === 'queue' }]"
        @click="tab = 'queue'"
      >
        {{ t('orders.tabs.queue') }}
      </button>
    </div>

    <ul v-show="tab === 'buy'" class="order-list">
      <li v-for="line in buyLines" :key="line.id" class="row">
        <div class="thumb" aria-hidden="true">📖</div>
        <div class="mid">
          <h3 class="title">{{ line.orderItem.bookTitle }}</h3>
          <p class="muted">{{ t('orders.seller', { seller: line.orderItem.sellerAccountId }) }}</p>
          <p class="muted">
            {{ t('orders.dateAndPrice', { date: formatDate(line.createdAt), price: formatPrice(line.orderItem.price) }) }}
          </p>
        </div>
        <div class="right">
          <p class="status">{{ orderItemStatusLabel(line.orderItem.orderItemStatus) }}</p>
          <button
            v-if="line.orderItem.orderItemStatus === 'SellerSent'"
            type="button"
            class="btn primary"
            @click="confirmReceive(line.orderItem.id)"
          >
            {{ t('orders.confirmReceive') }}
          </button>
          <button
            v-else-if="line.orderItem.orderItemStatus === 'Completed'"
            type="button"
            class="btn ghost"
            @click="viewDetail(line)"
          >
            {{ t('orders.viewDetail') }}
          </button>
        </div>
      </li>
    </ul>

    <p v-show="tab === 'buy' && !buyLines.length" class="empty">{{ t('orders.emptyBuy') }}</p>

    <ul v-show="tab === 'sell'" class="order-list">
      <li v-for="item in sales" :key="item.id" class="row">
        <div class="thumb" aria-hidden="true">📦</div>
        <div class="mid">
          <h3 class="title">{{ item.bookTitle }}</h3>
          <p class="muted">
            {{ t('orders.priceAndStatus', { price: formatPrice(item.price), status: orderItemStatusLabel(item.orderItemStatus) }) }}
          </p>
          <p class="muted">
            {{ t('orders.buyerChoice', { pay: payMethodLabel(String(item.buyerPayMethod)), delivery: deliveryMethodLabel(String(item.buyerDeliveryMethod)) }) }}
          </p>
        </div>
        <div class="right actions">
          <button
            v-if="item.orderItemStatus === 'Pending'"
            type="button"
            class="btn primary sm"
            @click="updateSale(item.id, 'accept')"
          >
            {{ t('orders.accept') }}
          </button>
          <button
            v-if="item.orderItemStatus === 'Pending'"
            type="button"
            class="btn ghost sm"
            @click="updateSale(item.id, 'reject')"
          >
            {{ t('orders.reject') }}
          </button>
          <button
            v-if="item.orderItemStatus === 'Accepted' || item.orderItemStatus === 'SellerSent'"
            type="button"
            class="btn primary sm"
            @click="updateSale(item.id, 'complete')"
          >
            {{ t('orders.markComplete') }}
          </button>
        </div>
      </li>
    </ul>

    <p v-show="tab === 'sell' && !sales.length" class="empty">{{ t('orders.emptySell') }}</p>

    <ul v-show="tab === 'queue'" class="order-list">
      <li v-for="row in waiting" :key="row.userBookId" class="row">
        <div class="thumb" aria-hidden="true">⏱</div>
        <div class="mid">
          <RouterLink
            :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(row.userBookId) } }"
            class="book-link"
          >
            <h3 class="title">{{ row.book.title }}</h3>
          </RouterLink>
          <p class="muted">{{ t('orders.seller', { seller: '@' + row.book.sellerAccountId }) }}</p>
          <p class="muted">
            {{ t('orders.queuedAt', { time: formatTimeAgo(row.queuedAt), price: formatPrice(row.book.price) }) }}
          </p>
        </div>
        <div class="right">
          <p class="status">{{ t('orders.waitingRelease') }}</p>
        </div>
      </li>
    </ul>

    <p v-show="tab === 'queue' && !waiting.length" class="empty">{{ t('orders.emptyQueue') }}</p>
  </section>
</template>

<style scoped>
.page {
  max-width: 900px;
  margin: 0 auto;
  padding: 1.5rem 1.25rem 2.5rem;
}
.head h1 {
  font-size: 1.5rem;
  font-weight: 800;
  margin: 0;
}
.sub {
  color: var(--text-muted);
  font-size: 0.95rem;
  margin: 0.35rem 0 0;
}
.error {
  color: var(--danger);
  margin: 0.5rem 0;
}
.muted {
  color: var(--text-muted);
  font-size: 0.9rem;
  margin: 0.2rem 0 0;
}
.empty {
  color: var(--text-muted);
  padding: 1rem 0;
}
.tabs {
  display: flex;
  gap: 0.5rem;
  margin: 1.25rem 0 1rem;
}
.tab {
  border: 1px solid var(--border-strong);
  background: var(--surface);
  border-radius: 999px;
  padding: 0.45rem 1.1rem;
  font-size: 0.95rem;
  cursor: pointer;
}
.tab.active {
  border-color: var(--accent);
  color: var(--text);
  font-weight: 700;
}
.order-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 0;
  border: 1px solid var(--border);
  border-radius: 12px;
  overflow: hidden;
  background: var(--surface);
}
.row {
  display: grid;
  grid-template-columns: 56px 1fr auto;
  gap: 1rem;
  padding: 1rem 1.1rem;
  align-items: center;
  border-bottom: 1px solid var(--border-soft);
}
.row:last-child {
  border-bottom: none;
}
.thumb {
  width: 48px;
  height: 48px;
  border-radius: 8px;
  background: var(--surface-2);
  display: grid;
  place-items: center;
  font-size: 1.25rem;
}
.title {
  font-size: 1rem;
  font-weight: 700;
  margin: 0 0 0.2rem;
}
.status {
  font-weight: 600;
  font-size: 0.95rem;
  margin: 0 0 0.4rem;
  text-align: right;
  color: var(--text);
}
.right {
  text-align: right;
  min-width: 120px;
}
.btn {
  border-radius: 8px;
  padding: 0.45rem 0.9rem;
  font-size: 0.9rem;
  cursor: pointer;
  font-weight: 600;
  border: 1px solid transparent;
}
.btn.sm {
  padding: 0.3rem 0.6rem;
  font-size: 0.8rem;
}
.btn.primary {
  background: var(--accent);
  color: var(--on-accent);
  border-color: var(--accent);
}
.btn.ghost {
  background: var(--surface);
  color: var(--text);
  border-color: var(--border-strong);
}
.actions {
  display: flex;
  flex-direction: column;
  align-items: flex-end;
  gap: 0.4rem;
}
.book-link {
  text-decoration: none;
  color: inherit;
}
.book-link:hover .title {
  color: var(--purple-text);
}
</style>
