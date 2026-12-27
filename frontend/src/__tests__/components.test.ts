import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { describe, expect, it } from 'vitest'
import { createMemoryHistory } from 'vue-router'
import { createAppRouter } from '@/app/router'
import AppShell from '@/shared/components/AppShell.vue'
import ArmorPlate from '@/shared/components/ArmorPlate.vue'
import BaseButton from '@/shared/components/BaseButton.vue'
import PowerMeter from '@/shared/components/PowerMeter.vue'
import SearchInput from '@/shared/components/SearchInput.vue'
import StatusTag from '@/shared/components/StatusTag.vue'

describe('UI primitives', () => {
  it('renders BaseButton variants, compact and loading states', () => {
    const wrapper = mount(BaseButton, {
      props: { variant: 'danger-outline', compact: true, loading: true },
      slots: { default: 'Pausar' },
    })

    const button = wrapper.get('button')
    expect(button.classes()).toContain('chamfer-btn')
    expect(button.classes()).toContain('text-alert-bone')
    expect(button.classes()).toContain('min-h-[34px]')
    expect(button.attributes('disabled')).toBeDefined()
    expect(button.attributes('aria-busy')).toBe('true')
  })

  it('renders ArmorPlate with optional HUD brackets and element tag', () => {
    const wrapper = mount(ArmorPlate, {
      props: { hud: true, as: 'article' },
      slots: { default: 'Contenido' },
    })

    expect(wrapper.element.tagName).toBe('ARTICLE')
    expect(wrapper.classes()).toContain('plate')
    expect(wrapper.classes()).toContain('plate-hud')
  })

  it('enforces Double-Ink contrast classes in StatusTag', () => {
    const onBone = mount(StatusTag, {
      props: { variant: 'amber', onBone: true },
      slots: { default: 'Remate' },
    })
    expect(onBone.classes()).toContain('text-amber-bone')
    expect(onBone.classes()).not.toContain('text-amber-core')

    const onDark = mount(StatusTag, {
      props: { variant: 'cyan', onBone: false },
      slots: { default: 'Activa' },
    })
    expect(onDark.classes()).toContain('text-holo-cyan')
  })

  it('emits update:modelValue and clears SearchInput', async () => {
    const wrapper = mount(SearchInput, {
      props: { modelValue: 'café', label: 'Buscar producto', onBone: true },
    })

    await wrapper.get('input').setValue('galletas')
    expect(wrapper.emitted('update:modelValue')?.[0]).toEqual(['galletas'])

    await wrapper.get('button[aria-label="Limpiar búsqueda"]').trigger('click')
    expect(wrapper.emitted('update:modelValue')?.[1]).toEqual([''])
    expect(wrapper.emitted('clear')).toHaveLength(1)
  })

  it('clamps PowerMeter values and exposes progressbar ARIA attributes', () => {
    const wrapper = mount(PowerMeter, {
      props: { value: 140, label: 'Capacidad', variant: 'alert', onBone: true },
    })

    const bar = wrapper.get('[role="progressbar"]')
    expect(bar.attributes('aria-valuenow')).toBe('100')
    expect(bar.attributes('aria-label')).toBe('Capacidad')
    expect(wrapper.text()).toContain('100%')
    expect(wrapper.get('.power-meter-fill').classes()).toContain('text-alert-bone')
  })

  it('renders AppShell with skip link and at most 5 mobile nav items', async () => {
    const pinia = createPinia()
    const router = createAppRouter(createMemoryHistory())
    await router.push('/')
    await router.isReady()

    const wrapper = mount(AppShell, {
      props: { surface: 'admin' },
      slots: { default: '<p>Panel</p>' },
      global: {
        plugins: [pinia, router],
      },
    })

    expect(wrapper.find('a[href="#main-content"]').exists()).toBe(true)
    const mobileLinks = wrapper.findAll('nav[aria-label="Navegación móvil administrativa"] a')
    expect(mobileLinks.length).toBeGreaterThan(0)
    expect(mobileLinks.length).toBeLessThanOrEqual(5)
  })
})
