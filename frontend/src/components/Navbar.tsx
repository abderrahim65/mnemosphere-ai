import { Link, useLocation, useNavigate } from 'react-router-dom';
import { LogOut, PlusCircle, Shield, BookOpen } from 'lucide-react';
import { useAuth } from '../context/AuthContext';

export function Navbar() {
  const { user, logout } = useAuth();
  const location = useLocation();
  const navigate = useNavigate();
  const isAdmin = user?.roles.includes('Admin') ?? false;

  const isActive = (path: string) =>
    path === '/' ? location.pathname === '/' : location.pathname.startsWith(path);

  const handleLogout = async () => {
    await logout();
    navigate('/');
  };

  return (
    <header className="navbar">
      <div className="container navbar-inner">
        <Link to="/" className="brand">
          <span className="brand-mark" aria-hidden="true">M</span>
          <span>Mnemosphere</span>
        </Link>

        <nav className="nav-links" aria-label="Navigation principale">
          <Link to="/" className={`nav-link ${isActive('/') ? 'active' : ''}`}>Découvrir</Link>
          {user && (
            <>
              <Link to="/generate" className={`nav-link ${isActive('/generate') ? 'active' : ''}`}>
                <PlusCircle size={15} style={{ verticalAlign: '-2px', marginRight: 4 }} aria-hidden="true" />
                Générer
              </Link>
              <Link to="/library" className={`nav-link ${isActive('/library') ? 'active' : ''}`}>
                <BookOpen size={15} style={{ verticalAlign: '-2px', marginRight: 4 }} aria-hidden="true" />
                Bibliothèque
              </Link>
            </>
          )}
          {isAdmin && (
            <Link to="/admin" className={`nav-link ${isActive('/admin') ? 'active' : ''}`}>
              <Shield size={15} style={{ verticalAlign: '-2px', marginRight: 4 }} aria-hidden="true" />
              Pilotage IA
            </Link>
          )}
          {user ? (
            <button type="button" className="btn btn-sm" onClick={handleLogout}>
              <LogOut size={14} aria-hidden="true" />
              <span>{user.displayName}</span>
            </button>
          ) : (
            <Link to="/auth" className="btn btn-primary btn-sm">Connexion</Link>
          )}
        </nav>
      </div>
    </header>
  );
}
