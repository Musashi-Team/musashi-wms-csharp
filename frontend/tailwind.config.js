/** @type {import('tailwindcss').Config} */
export default {
  darkMode: 'class',
  content: ['./index.html', './src/**/*.{js,jsx}'],
  theme: {
    extend: {
      fontFamily: { sans: ['Inter', 'ui-sans-serif', 'system-ui', 'sans-serif'] },
      colors: {
        brand: {
          50: '#FEF1F2',
          100: '#FDE3E5',
          200: '#FBCDD0',
          500: '#EF2935',
          600: '#D81F2B',
          700: '#B81822',
          800: '#99121B',
          900: '#7F131A',
          950: '#45060A',
        },
        page: 'rgb(var(--color-page) / <alpha-value>)',
        card: 'rgb(var(--color-card) / <alpha-value>)',
        ink: {
          DEFAULT: 'rgb(var(--color-ink) / <alpha-value>)',
          soft: 'rgb(var(--color-ink-soft) / <alpha-value>)',
          muted: 'rgb(var(--color-ink-muted) / <alpha-value>)',
          line: 'rgb(var(--color-ink-line) / <alpha-value>)',
        },
      },
      borderRadius: { card: '10px' },
      boxShadow: { card: '0 1px 2px rgba(16,24,40,0.04)' },
    },
  },
  plugins: [],
};
