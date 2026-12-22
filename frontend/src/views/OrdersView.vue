<script setup lang="ts">
import { ArchiveBoxIcon, BookOpenIcon, ClockIcon, InboxIcon } from '@heroicons/vue/24/outline'
import { onMounted, ref } from 'vue'
import OrderContact from '@/components/OrderContact.vue'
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
    <header>
      <h1>{{ t('orders.title') }}</h1>
      <p class="muted">{{ t('orders.subtitle') }}</p>
    </header>

    <p v-if="error" class="error">{{ error }}</p>
    <p v-if="loading && !isDemoMode" class="state">{{ t('common.state.loading') }}</p>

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

    <ul v-show="tab === 'buy' && buyLines.length" class="card order-list">
      <li v-for="line in buyLines" :key="line.id" class="order">
        <div class="thumb"><BookOpenIcon class="icon" /></div>
        <div class="mid">
          <h3>{{ line.orderItem.bookTitle }}</h3>
          <p class="muted">{{ t('orders.seller', { seller: line.orderItem.sellerAccountId }) }}</p>
          <p class="muted">
            {{ t('orders.dateAndPrice', { date: formatDate(line.createdAt), price: formatPrice(line.orderItem.price) }) }}
          </p>
          <OrderContact v-if="line.orderItem.contact" :contact="line.orderItem.contact" />
        </div>
        <div class="right">
          <p class="status">{{ orderItemStatusLabel(line.orderItem.orderItemStatus) }}</p>
          <button
            v-if="line.orderItem.orderItemStatus === 'SellerSent'"
            type="button"
            class="btn btn-primary btn-sm"
            @click="confirmReceive(line.orderItem.id)"
          >
            {{ t('orders.confirmReceive') }}
          </button>
          <button
            v-else-if="line.orderItem.orderItemStatus === 'Completed'"
            type="button"
            class="btn btn-sm"
            @click="viewDetail(line)"
          >
            {{ t('orders.viewDetail') }}
          </button>
        </div>
      </li>
    </ul>

    <p v-show="tab === 'buy' && !buyLines.length" class="state"><InboxIcon class="icon" />{{ t('orders.emptyBuy') }}</p>

    <ul v-show="tab === 'sell' && sales.length" class="card order-list">
      <li v-for="item in sales" :key="item.id" class="order">
        <div class="thumb"><ArchiveBoxIcon class="icon" /></div>
        <div class="mid">
          <h3>{{ item.bookTitle }}</h3>
          <p class="muted">
            {{ t('orders.priceAndStatus', { price: formatPrice(item.price), status: orderItemStatusLabel(item.orderItemStatus) }) }}
          </p>
          <p class="muted">
            {{ t('orders.buyerChoice', { pay: payMethodLabel(String(item.buyerPayMethod)), delivery: deliveryMethodLabel(String(item.buyerDeliveryMethod)) }) }}
          </p>
          <OrderContact v-if="item.contact" :contact="item.contact" />
        </div>
        <div class="right">
          <button
            v-if="item.orderItemStatus === 'Pending'"
            type="button"
            class="btn btn-primary btn-sm"
            @click="updateSale(item.id, 'accept')"
          >
            {{ t('orders.accept') }}
          </button>
          <button
            v-if="item.orderItemStatus === 'Pending'"
            type="button"
            class="btn btn-sm"
            @click="updateSale(item.id, 'reject')"
          >
            {{ t('orders.reject') }}
          </button>
          <button
            v-if="item.orderItemStatus === 'Accepted'"
            type="button"
            class="btn btn-primary btn-sm"
            @click="updateSale(item.id, 'complete')"
          >
            {{ t('orders.markComplete') }}
          </button>
        </div>
      </li>
    </ul>

    <p v-show="tab === 'sell' && !sales.length" class="state"><InboxIcon class="icon" />{{ t('orders.emptySell') }}</p>

    <ul v-show="tab === 'queue' && waiting.length" class="card order-list">
      <li v-for="row in waiting" :key="row.userBookId" class="order">
        <div class="thumb"><ClockIcon class="icon" /></div>
        <div class="mid">
          <RouterLink
            :to="{ name: 'book-detail', params: { userBookId: encodeRouteGuid(row.userBookId) } }"
            class="book-link"
          >
            <h3>{{ row.book.title }}</h3>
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

    <p v-show="tab === 'queue' && !waiting.length" class="state"><InboxIcon class="icon" />{{ t('orders.emptyQueue') }}</p>
  </section>
</template>

<style scoped>
.order-list {
  padding: 0 var(--space-4);
}
.order {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-4) 0;
  border-bottom: 1px solid var(--border);
}
.order:last-child {
  border-bottom: 0;
}
.thumb {
  display: grid;
  place-items: center;
  width: var(--control);
  height: var(--control);
  flex-shrink: 0;
  border-radius: var(--radius-sm);
  background: var(--surface-2);
}
.mid {
  flex: 1 1 200px;
  min-width: 0;
}
.right {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: flex-end;
  gap: var(--space-2);
  margin-left: auto;
}
.status {
  font-size: var(--fs-sm);
  font-weight: 600;
}
</style>
