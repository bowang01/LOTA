import { useEffect, useState } from 'react'
import './HomePage.css'

const roles = [
  { name: 'College administrators', icon: 'building-columns', description: 'Set up qualifications, courses and trimesters, and manage tutors and student enrolments.' },
  { name: 'Tutors', icon: 'clipboard-list', description: 'Link assessments to learning outcomes, record marks and retakes, and review class results.' },
  { name: 'Students', icon: 'graduation-cap', description: 'See your assessment marks and follow your progress against each learning outcome.' },
]

export default function HomePage() {
  const [visitorAvailable, setVisitorAvailable] = useState(false)

  useEffect(() => {
    const controller = new AbortController()
    fetch('/api/visitor', { signal: controller.signal })
      .then(response => setVisitorAvailable(response.ok))
      .catch(() => {})
    return () => controller.abort()
  }, [])

  return <div className="home-page">
    <header className="home-header home-container">
      <a className="home-brand" href="/" aria-label="LOTA home">
        <img src="/image/logo.jpg" alt="" width="42" height="42" /> LOTA
      </a>
      <a className="home-header-link" href="/login">Sign in <span aria-hidden="true">&rarr;</span></a>
    </header>
    <main className="home-container">
      <section className="home-hero" aria-labelledby="home-title">
        <div className="home-introduction">
          <h1 id="home-title">Learning Outcome Tracking Application</h1>
          <p>LOTA helps colleges connect course assessments to learning outcomes and track how students are progressing.</p>
          <div className="home-actions">
            <a className="home-action home-action-primary" href="/login">Sign in</a>
            {visitorAvailable && <a className="home-action home-action-secondary" href="/demo">Try the demo</a>}
          </div>
        </div>
        <img className="home-photo" src="/image/learning-outcomes.jpg" alt="A notebook and assessment folders on a desk" />
      </section>
      <section className="home-roles" aria-labelledby="home-roles-title">
        <h2 id="home-roles-title">What you can do in LOTA</h2>
        <ul>
          {roles.map(role => <li key={role.name}>
            <i className={`fa-solid fa-${role.icon}`} aria-hidden="true" />
            <h3>{role.name}</h3>
            <p>{role.description}</p>
          </li>)}
        </ul>
      </section>
    </main>
  </div>
}
