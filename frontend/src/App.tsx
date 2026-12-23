import { Navigate, Route, Routes } from 'react-router-dom';
import { Navbar } from './components/Navbar';
import { useAuth } from './context/AuthContext';
import { HomePage } from './pages/HomePage';
import { AuthPage } from './pages/AuthPage';
import { GeneratePage } from './pages/GeneratePage';
import { LibraryPage } from './pages/LibraryPage';
import { MuseumViewerPage } from './pages/MuseumViewerPage';
import { AdminPage } from './pages/AdminPage';

function RequireAuth({ children }: { children: React.ReactElement }) {
  const { user, loading } = useAuth();
  if (loading) {
    return (
      <section className="section">
        <div className="container"><div className="card">Vérification de la session…</div></div>
      </section>
    );
  }
  return user ? children : <Navigate to="/auth" replace />;
}

function RequireAdmin({ children }: { children: React.ReactElement }) {
  const { user, loading } = useAuth();
  if (loading) {
    return (
      <section className="section">
        <div className="container"><div className="card">Vérification des droits…</div></div>
      </section>
    );
  }
  if (!user) return <Navigate to="/auth" replace />;
  return user.roles.includes('Admin') ? children : <Navigate to="/" replace />;
}

export default function App() {
  return (
    <div className="app-shell">
      <Navbar />
      <main className="main-content">
        <Routes>
          <Route path="/" element={<HomePage />} />
          <Route path="/auth" element={<AuthPage />} />
          <Route path="/generate" element={<RequireAuth><GeneratePage /></RequireAuth>} />
          <Route path="/library" element={<RequireAuth><LibraryPage /></RequireAuth>} />
          <Route path="/museums/:id" element={<RequireAuth><MuseumViewerPage /></RequireAuth>} />
          <Route path="/shared/:token" element={<MuseumViewerPage />} />
          <Route path="/admin" element={<RequireAdmin><AdminPage /></RequireAdmin>} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </main>
      <footer className="footer">
        <div className="container" style={{ display: 'flex', justifyContent: 'space-between', flexWrap: 'wrap', gap: '0.5rem' }}>
          <span>Mnemosphere — Prototype MVP (F01–F12)</span>
          <span>Contenu généré par IA, à vérifier auprès de sources fiables.</span>
        </div>
      </footer>
    </div>
  );
}
