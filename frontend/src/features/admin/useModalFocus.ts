import { nextTick, onBeforeUnmount, watch, type ComputedRef, type Ref } from 'vue'

const FOCUSABLE_SELECTOR = [
  'button:not([disabled])',
  '[href]',
  'input:not([disabled])',
  'select:not([disabled])',
  'textarea:not([disabled])',
  '[tabindex]:not([tabindex="-1"])',
].join(', ')

function getFocusableElements(container: HTMLElement): HTMLElement[] {
  return Array.from(container.querySelectorAll<HTMLElement>(FOCUSABLE_SELECTOR)).filter(
    (el) => !el.hasAttribute('disabled') && el.getAttribute('aria-hidden') !== 'true',
  )
}

export function useModalFocus(
  isOpen: Ref<boolean> | ComputedRef<boolean>,
  containerRef: Ref<HTMLElement | null>,
  onClose: () => void,
): void {
  let previouslyFocused: HTMLElement | null = null
  let listenerActive = false

  function handleKeydown(event: KeyboardEvent): void {
    if (!isOpen.value) {
      return
    }
    if (event.key === 'Escape') {
      event.preventDefault()
      onClose()
      return
    }
    if (event.key !== 'Tab' || !containerRef.value) {
      return
    }
    const focusables = getFocusableElements(containerRef.value)
    if (focusables.length === 0) {
      event.preventDefault()
      containerRef.value.focus()
      return
    }
    const first = focusables[0]!
    const last = focusables[focusables.length - 1]!
    const active = document.activeElement as HTMLElement | null
    const inside = active !== null && containerRef.value.contains(active)

    if (event.shiftKey) {
      if (!inside || active === first) {
        event.preventDefault()
        last.focus()
      }
    } else if (!inside || active === last) {
      event.preventDefault()
      first.focus()
    }
  }

  function detachListener(): void {
    if (listenerActive) {
      document.removeEventListener('keydown', handleKeydown)
      listenerActive = false
    }
  }

  function restoreFocus(): void {
    if (previouslyFocused && previouslyFocused.isConnected) {
      previouslyFocused.focus()
    }
    previouslyFocused = null
  }

  watch(
    isOpen,
    (open) => {
      if (open) {
        previouslyFocused = document.activeElement instanceof HTMLElement
          ? document.activeElement
          : null
        if (!listenerActive) {
          document.addEventListener('keydown', handleKeydown)
          listenerActive = true
        }
        void nextTick(() => {
          const container = containerRef.value
          if (!container || !isOpen.value) {
            return
          }
          const focusables = getFocusableElements(container)
          if (focusables.length > 0) {
            focusables[0]!.focus()
          } else {
            container.focus()
          }
        })
      } else {
        detachListener()
        void nextTick(() => {
          restoreFocus()
        })
      }
    },
    { immediate: true },
  )

  onBeforeUnmount(() => {
    detachListener()
    restoreFocus()
  })
}
