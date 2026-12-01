import { Moon, Sun } from 'lucide-react'
import { useLayoutEffect, useState } from 'react'
import { Button } from '@/components/ui/button'

type Theme = 'light' | 'dark'
const storageKey = 'ytd-theme'
const system = window.matchMedia('(prefers-color-scheme: dark)')

function readTheme(): Theme | null {
  try {
    const value = localStorage.getItem(storageKey)
    return value === 'light' || value === 'dark' ? value : null
  } catch {
    return null
  }
}

export function ThemeToggle() {
  const [override, setOverride] = useState(readTheme)
  const [systemDark, setSystemDark] = useState(system.matches)
  const theme = override ?? (systemDark ? 'dark' : 'light')
  const dark = theme === 'dark'

  useLayoutEffect(() => {
    const sync = () => setSystemDark(system.matches)
    system.addEventListener('change', sync)
    sync()
    return () => system.removeEventListener('change', sync)
  }, [])

  useLayoutEffect(() => {
    document.documentElement.dataset.theme = theme
    const background = getComputedStyle(document.body).backgroundColor
    document.querySelector('meta[name="theme-color"]')?.setAttribute('content', background)
  }, [theme])

  function toggle() {
    const next = dark ? 'light' : 'dark'
    setOverride(next)
    try {
      localStorage.setItem(storageKey, next)
    } catch {
      // Keep the selection for this visit when storage is unavailable.
    }
  }

  return (
    <Button
      type="button"
      variant="ghost"
      size="sm"
      onClick={toggle}
      aria-label="Tema escuro"
      aria-pressed={dark}
      title={dark ? 'Usar tema claro' : 'Usar tema escuro'}
    >
      {dark ? <Sun aria-hidden="true" /> : <Moon aria-hidden="true" />}
    </Button>
  )
}
