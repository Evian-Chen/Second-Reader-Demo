<script setup lang="ts">
import { ArrowPathIcon, XMarkIcon } from '@heroicons/vue/24/outline'
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, useTemplateRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { clampView, cropOutputSize, drawCrop, initialView, MAX_ZOOM, rotate, zoomTo, type CropView } from '@/utils/crop'
import { decodeImage, encodeJpeg, type ShrinkOptions } from '@/utils/image'
import { notify } from '@/utils/toast'

/**
 * 調整圖片：拖曳移動、滑桿 / 滾輪 / 兩指縮放、旋轉。框內看到的就是結果。
 * 用 `v-if` 開啟；套用時送出已縮小的 JPEG。
 */
const props = defineProps<{
  source: Blob
  /** 裁切框的寬 / 高 */
  aspect: number
  output: ShrinkOptions
  /** 以圓形顯示範圍（頭像） */
  round?: boolean
}>()
const emit = defineEmits<{ close: []; done: [image: Blob] }>()
const { t } = useI18n()

const canvas = useTemplateRef<HTMLCanvasElement>('canvas')
const bitmap = shallowRef<ImageBitmap>()
const view = ref<CropView>(initialView())
const saving = ref(false)
const frame = computed(() => ({ width: bitmap.value?.width ?? 1, height: bitmap.value?.height ?? 1, aspect: props.aspect }))
const PREVIEW_WIDTH = 640 // 實際顯示約一半，高解析度螢幕才不會模糊

let closed = false
onMounted(async () => {
  try {
    const decoded = await decodeImage(props.source)
    if (closed) decoded.close()
    else bitmap.value = decoded
  } catch {
    notify.error(t('common.imageInvalid'))
    emit('close')
  }
})
onBeforeUnmount(() => {
  closed = true
  bitmap.value?.close()
})
watch([bitmap, view], () => bitmap.value && canvas.value && drawCrop(canvas.value, bitmap.value, frame.value, view.value), { flush: 'post' })

const pan = (dx: number, dy: number) => (view.value = clampView(frame.value, { ...view.value, x: view.value.x + dx, y: view.value.y + dy }))
const zoom = (value: number) => (view.value = zoomTo(frame.value, view.value, value))

const pointers = new Map<number, { x: number; y: number }>()
const spread = () => {
  const [a, b] = [...pointers.values()]
  return a && b ? Math.hypot(a.x - b.x, a.y - b.y) : 0
}
function onPointerDown(ev: PointerEvent) {
  canvas.value?.setPointerCapture(ev.pointerId)
  pointers.set(ev.pointerId, { x: ev.clientX, y: ev.clientY })
}
function onPointerMove(ev: PointerEvent) {
  const last = pointers.get(ev.pointerId)
  if (!last || !canvas.value) return
  const before = spread()
  pointers.set(ev.pointerId, { x: ev.clientX, y: ev.clientY })
  // 兩指時每一指各貢獻一半的位移
  const unit = canvas.value.clientWidth * pointers.size
  pan((ev.clientX - last.x) / unit, (ev.clientY - last.y) / unit)
  if (before > 0) zoom((view.value.zoom * spread()) / before)
}
const onPointerUp = (ev: PointerEvent) => pointers.delete(ev.pointerId)

const ARROWS: Record<string, [number, number]> = { ArrowLeft: [-0.02, 0], ArrowRight: [0.02, 0], ArrowUp: [0, -0.02], ArrowDown: [0, 0.02] }
function onKey(ev: KeyboardEvent) {
  const step = ARROWS[ev.key]
  if (!step) return
  ev.preventDefault()
  pan(...step)
}

async function apply() {
  if (!bitmap.value) return
  saving.value = true
  try {
    const out = document.createElement('canvas')
    Object.assign(out, cropOutputSize(frame.value, view.value, props.output.size))
    drawCrop(out, bitmap.value, frame.value, view.value)
    emit('done', await encodeJpeg(out, props.output.targetBytes))
  } catch {
    notify.error(t('common.imageInvalid'))
  } finally {
    saving.value = false
  }
}
</script>

<template>
  <Teleport to="body">
    <div class="overlay crop-overlay" role="dialog" aria-modal="true" :aria-label="t('common.crop.title')" @keydown.esc.stop="emit('close')">
      <section class="card dialog stack">
        <div class="page-head">
          <h2>{{ t('common.crop.title') }}</h2>
          <button type="button" class="icon-btn" :aria-label="t('common.actions.close')" @click="emit('close')"><XMarkIcon class="icon" /></button>
        </div>
        <p class="faint">{{ t('common.crop.hint') }}</p>
        <div class="frame" :class="{ round }" :style="{ aspectRatio: aspect, width: `min(100%, ${aspect * 48}vh, 320px)` }">
          <canvas
            ref="canvas"
            :width="PREVIEW_WIDTH"
            :height="Math.round(PREVIEW_WIDTH / aspect)"
            tabindex="0"
            role="img"
            :aria-label="t('common.crop.preview')"
            @pointerdown="onPointerDown"
            @pointermove="onPointerMove"
            @pointerup="onPointerUp"
            @pointercancel="onPointerUp"
            @wheel.prevent="zoom(view.zoom * Math.exp(-$event.deltaY / 500))"
            @keydown="onKey"
          />
        </div>
        <div class="row">
          <label class="row grow">
            <span class="faint">{{ t('common.crop.zoom') }}</span>
            <input
              class="grow"
              type="range"
              min="1"
              :max="MAX_ZOOM"
              step="0.01"
              :value="view.zoom"
              :disabled="!bitmap"
              @input="zoom(Number(($event.target as HTMLInputElement).value))"
            />
          </label>
          <button type="button" class="btn btn-sm" :disabled="!bitmap" @click="view = rotate(frame, view)">
            <ArrowPathIcon class="icon-sm" />{{ t('common.crop.rotate') }}
          </button>
        </div>
        <div class="row end">
          <button type="button" class="btn" @click="emit('close')">{{ t('common.actions.cancel') }}</button>
          <button type="button" class="btn btn-primary" :disabled="!bitmap || saving" @click="apply">{{ t('common.crop.apply') }}</button>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.crop-overlay {
  z-index: 1210; /* 蓋在編輯視窗上面 */
}
.frame {
  position: relative;
  margin: 0 auto;
  overflow: hidden;
  border-radius: var(--radius-sm);
  background: var(--surface-2);
  outline: 1px solid var(--border);
}
.frame canvas {
  display: block;
  width: 100%;
  height: 100%;
  cursor: grab;
  touch-action: none; /* 手機拖曳時不要捲動頁面 */
}
.frame canvas:active {
  cursor: grabbing;
}
/* 圓形以外變暗，但仍看得到圖片 */
.frame.round::after {
  content: '';
  position: absolute;
  inset: 0;
  border-radius: 50%;
  box-shadow: 0 0 0 999px rgb(0 0 0 / 45%);
  pointer-events: none;
}
input[type='range'] {
  min-width: 0;
}
.end {
  justify-content: flex-end;
}
</style>
