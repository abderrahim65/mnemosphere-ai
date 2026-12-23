import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { ArrowRight, Compass, Layers, MessageSquare, ShieldCheck } from 'lucide-react';
import { api } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { HealthDto, MuseumSummaryDto } from '../types/api';
import { DisclaimerBanner } from '../components/DisclaimerBanner';
import { statusLabelFr } from '../utils/museum';

export function HomePage() {
  const { user } = useAuth();
  const [publicMuseums, setPublicMuseums] = useState<MuseumSummaryDto[]>([]);
  const [health, setHealth] = useState<HealthDto | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.publicMuseums()
      .then(setPublicMuseums)
      .catch(() => setError('Impossible de charger les expositions publiques pour le moment.'));
    api.health().then(setHealth).catch(() => setHealth(null));
  }, []);

  return (
    <>
      <section className="hero">
        <div className="container">
          <div className="hero-eyebrow">Expositions pédagogiques assistées par IA</div>
          <h1>Transformez un sujet en musée 3D explorable.</h1>
          <p className="hero-lead">
            Saisissez un thème en français : Mnemosphere conçoit le plan et les salles en JSON validé côté serveur,
            les affiche progressivement, puis vous laisse parcourir l&apos;exposition en 3D ou en mode lecture 2D.
          </p>

          <div style={{ display: 'flex', gap: '0.75rem', flexWrap: 'wrap', marginBottom: '1.4rem' }}>
            <Link to={user ? '/generate' : '/auth'} className="btn btn-primary">
              <span>{user ? 'Générer un musée' : 'Commencer'}</span>
              <ArrowRight size={16} aria-hidden="true" />
            </Link>
            <a href="#expositions-publiques" className="btn">Explorer les exemples</a>
          </div>

          <div style={{ maxWidth: 620 }}>
            <DisclaimerBanner />
          </div>
          {health && (
            <div style={{ marginTop: '0.85rem', display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
              <span className="badge badge-mono">Mode IA : {health.providerMode}</span>
              <span className="badge badge-mono">Modèle : {health.model}</span>
            </div>
          )}
        </div>
      </section>

      <section className="section">
        <div className="container">
          <div className="grid-3">
            <div className="card">
              <Layers size={20} color="var(--accent)" aria-hidden="true" />
              <h3 style={{ marginTop: '0.6rem', marginBottom: '0.3rem' }}>3 dispositions de salle</h3>
              <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.92rem' }}>
                Couloir, cercle et galerie ouverte assemblés à partir de formes géométriques et de 12 illustrations locales.
              </p>
            </div>
            <div className="card">
              <MessageSquare size={20} color="var(--brass)" aria-hidden="true" />
              <h3 style={{ marginTop: '0.6rem', marginBottom: '0.3rem' }}>Guide IA contextuel</h3>
              <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.92rem' }}>
                Cliquez sur un objet exposé pour poser une question strictement cadrée sur sa fiche et l&apos;exposition.
              </p>
            </div>
            <div className="card">
              <ShieldCheck size={20} color="var(--sage)" aria-hidden="true" />
              <h3 style={{ marginTop: '0.6rem', marginBottom: '0.3rem' }}>Validation serveur</h3>
              <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.92rem' }}>
                Appels IA côté serveur uniquement, schéma JSON strict vérifié, aucune URL libre ni code généré.
              </p>
            </div>
          </div>
        </div>
      </section>

      <section id="expositions-publiques" className="section" style={{ paddingTop: '0.5rem' }}>
        <div className="container">
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.55rem', marginBottom: '1.1rem' }}>
            <Compass size={22} color="var(--accent)" aria-hidden="true" />
            <h2 style={{ marginBottom: 0 }}>Expositions publiques</h2>
          </div>

          {error && <div className="alert alert-error">{error}</div>}

          {publicMuseums.length === 0 && !error ? (
            <div className="card">
              <p style={{ margin: 0, color: 'var(--ink-muted)' }}>Aucune exposition publique disponible pour l&apos;instant.</p>
            </div>
          ) : (
            <div className="grid-2">
              {publicMuseums.map((m) => (
                <article key={m.id} className="card" style={{ display: 'flex', flexDirection: 'column', gap: '0.65rem' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.5rem', flexWrap: 'wrap' }}>
                    <span className="badge badge-ok">{statusLabelFr(m.status)}</span>
                    <span className="badge badge-mono">{m.generatedRoomCount} salles · prompt {m.promptVersion}</span>
                  </div>
                  <h3 style={{ marginBottom: 0 }}>{m.title}</h3>
                  <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.92rem', flex: 1 }}>
                    {m.summary}
                  </p>
                  <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap' }}>
                    {m.shareToken ? (
                      <Link to={`/shared/${m.shareToken}`} className="btn btn-primary btn-sm">
                        Visiter l&apos;exposition
                      </Link>
                    ) : (
                      <Link to={`/museums/${m.id}`} className="btn btn-primary btn-sm">
                        Ouvrir
                      </Link>
                    )}
                  </div>
                </article>
              ))}
            </div>
          )}
        </div>
      </section>
    </>
  );
}
