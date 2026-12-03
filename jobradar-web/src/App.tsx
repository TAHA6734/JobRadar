import { useState } from 'react'
import { NavLink, Route, Routes } from 'react-router-dom'
import JobsPage from './pages/JobsPage'
import LabelPage from './pages/LabelPage'

const link = ({ isActive }: { isActive: boolean }) => `rounded px-3 py-1 text-sm ${isActive ? 'bg-blue-600 text-white' : 'hover:bg-slate-200 dark:hover:bg-slate-700'}`

export default function App() {
  const [dark, setDark] = useState(document.documentElement.classList.contains('dark'))
  const toggle = () => {
    const next = !dark
    document.documentElement.classList.toggle('dark', next)
    localStorage.setItem('theme', next ? 'dark' : 'light')
    setDark(next)
  }
  return (
    <div className="mx-auto max-w-5xl p-4">
      <header className="mb-4 flex items-center gap-3">
        <h1 className="mr-4 text-xl font-bold">JobRadar</h1>
        <NavLink to="/" end className={link}>İlanlar</NavLink>
        <NavLink to="/label" className={link}>Etiketleme</NavLink>
        <button onClick={toggle} className="ml-auto rounded border border-slate-300 px-2 py-1 text-sm dark:border-slate-600">{dark ? '☀ Açık' : '🌙 Karanlık'}</button>
      </header>
      <Routes>
        <Route path="/" element={<JobsPage />} />
        <Route path="/label" element={<LabelPage />} />
      </Routes>
    </div>
  )
}
