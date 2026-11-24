import { describe, it, expect } from 'vitest'
import { mount } from '@vue/test-utils'
import PrimeVue from 'primevue/config'

import HomeView from '../HomeView.vue'
import { primeVueOptions } from '@/plugins/primevue'

describe('HomeView', () => {
  it('se monta con PrimeVue y muestra el estado de la base', () => {
    const wrapper = mount(HomeView, {
      global: { plugins: [[PrimeVue, primeVueOptions]] },
    })

    expect(wrapper.text()).toContain('Panel de administración')
    expect(wrapper.find('[data-testid="home-status"]').exists()).toBe(true)
  })
})
