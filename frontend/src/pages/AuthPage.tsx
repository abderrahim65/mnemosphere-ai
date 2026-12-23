import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, ApiError } from '../api/client';
import { useAuth } from '../context/AuthContext';

export function AuthPage() {
  const navigate = useNavigate();
  const { setUser } = useAuth();
  const [mode, setMode] = useState<'login' | 'register'>('login');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setBusy(true);
    try {
      const user =
        mode === 'login'
          ? await api.login(email.trim(), password)
          : await api.register(email.trim(), password, displayName.trim());
      setUser(user);
      navigate('/library');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Échec de l’authentification.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <section className="section">
      <div className="container" style={{ maxWidth: 460 }}>
        <div className="card">
          <div style={{ display: 'flex', gap: '0.5rem', marginBottom: '1.25rem' }}>
            <button
              type="button"
              className={`btn btn-sm ${mode === 'login' ? 'btn-primary' : ''}`}
              onClick={() => { setMode('login'); setError(null); }}
            >
              Connexion
            </button>
            <button
              type="button"
              className={`btn btn-sm ${mode === 'register' ? 'btn-primary' : ''}`}
              onClick={() => { setMode('register'); setError(null); }}
            >
              Inscription
            </button>
          </div>

          <h1 style={{ fontSize: '1.65rem', marginBottom: '0.35rem' }}>
            {mode === 'login' ? 'Se connecter' : 'Créer un compte'}
          </h1>
          <p style={{ color: 'var(--ink-muted)', fontSize: '0.9rem', marginTop: 0, marginBottom: '1.2rem' }}>
            {mode === 'login'
              ? 'Accédez à votre bibliothèque privée et à la génération de musées.'
              : 'Créez un compte fictif pour la démonstration locale (aucune donnée personnelle réelle requise).'}
          </p>

          {error && <div className="alert alert-error" role="alert">{error}</div>}

          <form onSubmit={submit}>
            {mode === 'register' && (
              <div className="field">
                <label htmlFor="auth-name">Nom affiché</label>
                <input
                  id="auth-name"
                  type="text"
                  className="input"
                  value={displayName}
                  onChange={(e) => setDisplayName(e.target.value)}
                  required
                  minLength={2}
                  maxLength={80}
                  placeholder="Ex. : Camille Étudiante"
                />
              </div>
            )}

            <div className="field">
              <label htmlFor="auth-email">Adresse e-mail</label>
              <input
                id="auth-email"
                type="email"
                className="input"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
                autoComplete="email"
                placeholder="vous@exemple.local"
              />
            </div>

            <div className="field">
              <label htmlFor="auth-password">Mot de passe</label>
              <input
                id="auth-password"
                type="password"
                className="input"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                minLength={8}
                autoComplete={mode === 'login' ? 'current-password' : 'new-password'}
                placeholder="8 caractères minimum (majuscule, minuscule, chiffre)"
              />
            </div>

            <button type="submit" className="btn btn-primary" style={{ width: '100%' }} disabled={busy}>
              {busy ? 'Traitement…' : mode === 'login' ? 'Connexion' : 'Créer le compte'}
            </button>
          </form>
        </div>
      </div>
    </section>
  );
}
