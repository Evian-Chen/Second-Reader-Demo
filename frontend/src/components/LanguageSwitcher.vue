<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { SUPPORTED_LOCALES, setLocale, type AppLocale } from '@/i18n'

const { t, locale } = useI18n()

const onChange = (e: Event) => setLocale((e.target as HTMLSelectElement).value as AppLocale)
</script>

<template>
  <select class="input lang" :value="locale" :aria-label="t('common.language.label')" @change="onChange">
    <option v-for="l in SUPPORTED_LOCALES" :key="l" :value="l">{{ t(`common.language.${l}`) }}</option>
  </select>
</template>

<style scoped>
.lang {
  width: auto;
  min-height: var(--control-sm);
  padding-block: var(--space-1);
  cursor: pointer;
}
</style>
