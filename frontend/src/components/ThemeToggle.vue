<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { MoonIcon, SunIcon } from '@heroicons/vue/24/outline'
import { useThemeStore } from '@/stores/theme'

const { t } = useI18n()
const themeStore = useThemeStore()
const isDark = computed(() => themeStore.theme === 'dark')
const label = computed(() => (isDark.value ? t('common.theme.toLight') : t('common.theme.toDark')))
</script>

<template>
  <button
    type="button"
    class="icon-btn theme-toggle"
    role="switch"
    :aria-checked="isDark"
    :aria-label="label"
    :title="label"
    @click="themeStore.toggle()"
  >
    <SunIcon v-if="isDark" class="icon" />
    <MoonIcon v-else class="icon" />
  </button>
</template>
