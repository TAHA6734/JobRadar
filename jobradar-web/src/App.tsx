import { useState } from 'react'
import { NavLink, Route, Routes } from 'react-router-dom'
import StatusCard from './components/StatusCard'
import JobsPage from './pages/JobsPage'
import LabelPage from './pages/LabelPage'

const link = ({ isActive }: { isActive: boolean }) =>
  `t border-b-2 px-3 py-2 text-sm ${isActive ? 'border-signal text-fg' : 'border-transparent text-dim hover:text-fg'}`

export default function App() {
  const [dark, setDark] = useState(document.documentElement.classList.contains('dark'))
  const toggle = () => {
    const next = !dark
    document.documentElement.classList.toggle('dark', next)
    localStorage.setItem('theme', next ? 'dark' : 'light')
    setDark(next)
  }
  return (
    <div className="min-h-screen">
      <StatusCard />
      <header className="border-b border-line">
        <div className="mx-auto flex max-w-[1800px] items-center gap-2 px-4">
          <h1 className="mr-6 py-2 text-base font-semibold tracking-tight">JobRadar</h1>
          <NavLink to="/" end className={link}>İlanlar</NavLink>
          <NavLink to="/label" className={link}>Etiketleme</NavLink>
          <button onClick={toggle} className="t ml-auto rounded-sm border border-line px-2 py-1 text-xs text-dim hover:text-fg">{dark ? 'Açık tema' : 'Koyu tema'}</button>
        </div>
      </header>
      <main className="mx-auto max-w-[1800px] px-4 py-4">
        <Routes>
          <Route path="/" element={<JobsPage />} />
          <Route path="/label" element={<LabelPage />} />
        </Routes>
      </main>
    </div>
  )
}
