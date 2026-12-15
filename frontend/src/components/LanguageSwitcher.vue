<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { SUPPORTED_LOCALES, setLocale, type AppLocale } from '@/i18n'

const { t, locale } = useI18n()

const onChange = (e: Event) => setLocale((e.target as HTMLSelectElement).value as AppLocale)
</script>

<template>
  <select class="lang" :value="locale" :aria-label="t('common.language.label')" @change="onChange">
    <option v-for="l in SUPPORTED_LOCALES" :key="l" :value="l">{{ t(`common.language.${l}`) }}</option>
  </select>
</template>

<style scoped>
.lang {
  border: 1px solid var(--border);
  border-radius: 999px;
  background: var(--surface);
  padding: 0.3rem 0.6rem;
  font: inherit;
  font-size: 0.85rem;
  cursor: pointer;
}
</style>
