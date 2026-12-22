import { definePreset } from '@primeuix/themes'
import Aura from '@primeuix/themes/aura'

export const PatioAura = definePreset(Aura, {
  semantic: {
    primary: {
      50: '#fbf1e6',
      100: '#f3dcc0',
      200: '#e6bf8d',
      300: '#d79a58',
      400: '#c97d38',
      500: '#b8612a',
      600: '#9a4e22',
      700: '#7c3e1c',
      800: '#623218',
      900: '#4a2613',
      950: '#2f170c',
    },
    colorScheme: {
      light: {
        primary: {
          color: '{primary.500}',
          contrastColor: '#fff8ef',
          hoverColor: '{primary.600}',
          activeColor: '{primary.700}',
        },
        surface: {
          0: '#fff8ef',
          50: '#f7efe3',
          100: '#efe3d1',
          200: '#e2d0b6',
          300: '#cdb892',
          400: '#b08968',
          500: '#8d6a4c',
          600: '#6f5340',
          700: '#543e30',
          800: '#3b2a21',
          900: '#2a1c16',
          950: '#1b120e',
        },
      },
    },
  },
})
