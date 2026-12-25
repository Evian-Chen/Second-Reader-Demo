<script setup lang="ts">
import type { Component } from 'vue'

/** 訂單列表的一列：左側圖示、中間內容、右側狀態與按鈕 */
defineProps<{ icon: Component }>()
</script>

<template>
  <li class="order">
    <div class="thumb"><component :is="icon" class="icon" /></div>
    <div class="mid"><slot /></div>
    <div class="right"><slot name="actions" /></div>
  </li>
</template>

<style scoped>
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
</style>
