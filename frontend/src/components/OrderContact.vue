<script setup lang="ts">
import { UserCircleIcon } from '@heroicons/vue/24/outline'
import { useI18n } from 'vue-i18n'
import { RouterLink } from 'vue-router'
import type { OrderItemDto } from '@/api/types/secondReader'

/** 買賣成立後顯示對方的聯絡方式 */
defineProps<{ contact: NonNullable<OrderItemDto['contact']> }>()
const { t } = useI18n()
</script>

<template>
  <p class="row faint">
    <UserCircleIcon class="icon-sm" />{{ t('orders.contact') }}
    <RouterLink :to="{ name: 'user-profile', params: { accountId: contact.accountId } }">@{{ contact.accountId }}</RouterLink>
    <span v-if="contact.instagramAccount">Instagram: {{ contact.instagramAccount }}</span>
    <span v-if="contact.threadsAccount">Threads: {{ contact.threadsAccount }}</span>
    <span v-if="!contact.instagramAccount && !contact.threadsAccount">{{ t('orders.noContactInfo') }}</span>
  </p>
</template>
