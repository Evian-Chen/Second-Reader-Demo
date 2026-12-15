<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useThemeStore } from '@/stores/theme'

const { t } = useI18n()
const themeStore = useThemeStore()
const isDark = computed(() => themeStore.theme === 'dark')
const label = computed(() => (isDark.value ? t('common.theme.toLight') : t('common.theme.toDark')))
</script>

<template>
  <button
    type="button"
    class="theme-toggle"
    role="switch"
    :aria-checked="isDark"
    :aria-label="label"
    :title="label"
    @click="themeStore.toggle()"
  >
    {{ isDark ? '☀️' : '🌙' }}
  </button>
</template>

<style scoped>
.theme-toggle {
  border: 1px solid var(--border);
  background: var(--surface);
  color: var(--text);
  border-radius: 999px;
  width: 34px;
  height: 34px;
  display: inline-grid;
  place-items: center;
  font-size: 1rem;
  line-height: 1;
  cursor: pointer;
}
.theme-toggle:hover {
  background: var(--surface-2);
}
</style>
