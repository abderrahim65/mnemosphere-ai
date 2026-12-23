import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { PlusCircle, Trash2, Edit3, RefreshCw, Lock, Globe } from 'lucide-react';
import { api, ApiError } from '../api/client';
import type { MuseumSummaryDto } from '../types/api';
import { statusLabelFr } from '../utils/museum';

export function LibraryPage() {
  const [museums, setMuseums] = useState<MuseumSummaryDto[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [editingId, setEditingId] = useState<string | null>(null);
  const [draftTitle, setDraftTitle] = useState('');

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      setMuseums(await api.myMuseums());
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Erreur de chargement de la bibliothèque.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load();
  }, []);

  const handleRename = async (id: string) => {
    setError(null);
    try {
      await api.renameMuseum(id, draftTitle.trim());
      setEditingId(null);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Renommage impossible.');
    }
  };

  const handleDelete = async (id: string, title: string) => {
    if (!window.confirm(`Supprimer définitivement « ${title} » ?`)) return;
    setError(null);
    try {
      await api.deleteMuseum(id);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Suppression impossible.');
    }
  };

  const handleResume = async (id: string) => {
    setError(null);
    try {
      await api.resumeMuseum(id);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Reprise impossible.');
    }
  };

  return (
    <section className="section">
      <div className="container">
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '1rem', flexWrap: 'wrap', marginBottom: '1.25rem' }}>
          <div>
            <h1 style={{ marginBottom: '0.25rem' }}>Ma bibliothèque</h1>
            <p style={{ margin: 0, color: 'var(--ink-muted)' }}>
              Vos musées sont privés par défaut. Vous pouvez les renommer, les partager par lien révocable ou les supprimer.
            </p>
          </div>
          <Link to="/generate" className="btn btn-primary">
            <PlusCircle size={16} aria-hidden="true" />
            <span>Nouveau musée</span>
          </Link>
        </div>

        {error && <div className="alert alert-error" role="alert">{error}</div>}

        {loading ? (
          <div className="card"><p style={{ margin: 0, color: 'var(--ink-muted)' }}>Chargement…</p></div>
        ) : museums.length === 0 ? (
          <div className="card">
            <p style={{ margin: '0 0 0.75rem', color: 'var(--ink-muted)' }}>Vous n&apos;avez encore créé aucun musée.</p>
            <Link to="/generate" className="btn btn-primary btn-sm">Générer mon premier musée</Link>
          </div>
        ) : (
          <div className="grid-2">
            {museums.map((m) => {
              const canResume = m.status === 'Partial' || m.status === 'Failed' || m.status === 'WaitingQuota';
              return (
                <article key={m.id} className="card" style={{ display: 'flex', flexDirection: 'column', gap: '0.65rem' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.5rem', flexWrap: 'wrap' }}>
                    <span className={`badge ${m.status === 'Completed' ? 'badge-ok' : canResume ? 'badge-warn' : 'badge-accent'}`}>
                      {statusLabelFr(m.status)}
                    </span>
                    <span className="badge">
                      {m.visibility === 'Public' ? <Globe size={12} /> : <Lock size={12} />}
                      <span>{m.visibility === 'Public' ? 'Partagé' : 'Privé'}</span>
                    </span>
                  </div>

                  {editingId === m.id ? (
                    <div style={{ display: 'flex', gap: '0.45rem' }}>
                      <input
                        className="input"
                        value={draftTitle}
                        onChange={(e) => setDraftTitle(e.target.value)}
                        maxLength={120}
                        aria-label="Nouveau titre"
                      />
                      <button type="button" className="btn btn-primary btn-sm" onClick={() => handleRename(m.id)}>OK</button>
                      <button type="button" className="btn btn-sm" onClick={() => setEditingId(null)}>Annuler</button>
                    </div>
                  ) : (
                    <h3 style={{ marginBottom: 0 }}>{m.title}</h3>
                  )}

                  <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.9rem', flex: 1 }}>
                    {m.summary}
                  </p>

                  <div style={{ fontSize: '0.78rem', fontFamily: 'var(--font-mono)', color: 'var(--ink-muted)' }}>
                    {m.generatedRoomCount} / {m.targetRoomCount} salles · {m.modelUsed} · prompt {m.promptVersion}
                  </div>

                  <div style={{ display: 'flex', gap: '0.45rem', flexWrap: 'wrap' }}>
                    <Link to={`/museums/${m.id}`} className="btn btn-primary btn-sm">Visiter</Link>
                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => { setEditingId(m.id); setDraftTitle(m.title); }}
                    >
                      <Edit3 size={13} aria-hidden="true" /> Renommer
                    </button>
                    {canResume && (
                      <button type="button" className="btn btn-brass btn-sm" onClick={() => handleResume(m.id)}>
                        <RefreshCw size={13} aria-hidden="true" /> Reprendre
                      </button>
                    )}
                    <button type="button" className="btn btn-danger btn-sm" onClick={() => handleDelete(m.id, m.title)}>
                      <Trash2 size={13} aria-hidden="true" /> Supprimer
                    </button>
                  </div>
                </article>
              );
            })}
          </div>
        )}
      </div>
    </section>
  );
}
