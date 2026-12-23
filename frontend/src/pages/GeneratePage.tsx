import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { HubConnectionBuilder, LogLevel } from '@microsoft/signalr';
import { Sparkles, CheckCircle2, Loader2, ArrowRight } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { MuseumDetailDto, RoomDto } from '../types/api';
import { DisclaimerBanner } from '../components/DisclaimerBanner';
import { layoutLabelFr, MOOD_PALETTE, statusLabelFr, validateTopicInput } from '../utils/museum';

function createIdempotencyKey(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }
  return `req-${Date.now()}-${Math.random().toString(36).slice(2, 10)}`;
}

export function GeneratePage() {
  const { user, refresh } = useAuth();
  const [topic, setTopic] = useState('');
  const [roomCount, setRoomCount] = useState(4);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [statusText, setStatusText] = useState<string | null>(null);
  const [museum, setMuseum] = useState<MuseumDetailDto | null>(null);
  const [streamedRooms, setStreamedRooms] = useState<RoomDto[]>([]);
  const idempotencyKeyRef = useRef<string>(createIdempotencyKey());

  useEffect(() => {
    if (!museum) return;
    if (museum.status === 'Completed' || museum.status === 'Failed' || museum.status === 'Partial' || museum.status === 'WaitingQuota') {
      return;
    }

    let cancelled = false;
    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/generation', { withCredentials: true })
      .withAutomaticReconnect()
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('PlanReady', (payload: { title: string; summary: string }) => {
      if (cancelled) return;
      setMuseum((prev) => (prev ? { ...prev, title: payload.title, summary: payload.summary } : prev));
      setStatusText('Plan validé. Génération progressive des salles…');
    });

    connection.on('RoomGenerated', (payload: { room: RoomDto; completed: number; total: number }) => {
      if (cancelled) return;
      setStreamedRooms((prev) => {
        if (prev.some((r) => r.id === payload.room.id || r.orderIndex === payload.room.orderIndex)) return prev;
        return [...prev, payload.room].sort((a, b) => a.orderIndex - b.orderIndex);
      });
      setStatusText(`Salle ${payload.completed} / ${payload.total} validée et affichée.`);
    });

    connection.on('GenerationStatus', (payload: { status: string; message: string }) => {
      if (cancelled) return;
      setStatusText(payload.message);
      setMuseum((prev) => (prev ? { ...prev, status: payload.status, lastErrorMessage: payload.status === 'Completed' ? null : payload.message } : prev));
      if (payload.status === 'Completed' || payload.status === 'Failed' || payload.status === 'Partial' || payload.status === 'WaitingQuota') {
        void refresh();
      }
    });

    connection.start()
      .then(() => connection.invoke('JoinMuseum', museum.id))
      .catch(() => {
        // Polling fallback keeps progress fresh if SignalR fails
      });

    const poll = window.setInterval(async () => {
      try {
        const latest = await api.getMuseum(museum.id);
        if (cancelled) return;
        setMuseum(latest);
        if (latest.rooms.length > 0) setStreamedRooms(latest.rooms);
        if (latest.status === 'Completed' || latest.status === 'Failed' || latest.status === 'Partial' || latest.status === 'WaitingQuota') {
          window.clearInterval(poll);
          void refresh();
        }
      } catch {
        // ignore transient errors while polling
      }
    }, 2500);

    return () => {
      cancelled = true;
      window.clearInterval(poll);
      void connection.stop();
    };
  }, [museum?.id, museum?.status, refresh]);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    const validationError = validateTopicInput(topic, roomCount);
    if (validationError) {
      setError(validationError);
      return;
    }

    setBusy(true);
    setStreamedRooms([]);
    setStatusText('Envoi de la demande au serveur…');
    try {
      const created = await api.createMuseum(topic.trim(), roomCount, idempotencyKeyRef.current);
      setMuseum(created);
      setStreamedRooms(created.rooms);
      idempotencyKeyRef.current = createIdempotencyKey();
      setStatusText('Génération en file d’attente…');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Erreur lors du lancement de la génération.');
      setStatusText(null);
    } finally {
      setBusy(false);
    }
  };

  const handleResume = async () => {
    if (!museum) return;
    setError(null);
    try {
      await api.resumeMuseum(museum.id);
      setMuseum((prev) => (prev ? { ...prev, status: 'Queued' } : prev));
      setStatusText('Reprise de la génération lancée…');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de reprendre la génération.');
    }
  };

  const canResume = museum && (museum.status === 'Partial' || museum.status === 'Failed' || museum.status === 'WaitingQuota');

  return (
    <section className="section">
      <div className="container" style={{ maxWidth: 860 }}>
        <h1 style={{ marginBottom: '0.35rem' }}>Générer un musée</h1>
        <p style={{ color: 'var(--ink-muted)', marginTop: 0, marginBottom: '1rem' }}>
          Décrivez un sujet en français (3 à 200 caractères). Chaque salle est validée côté serveur puis affichée progressivement via SignalR.
        </p>

        {user && (
          <div style={{ marginBottom: '1rem' }}>
            <span className="badge badge-mono">
              Quota quotidien : {user.usedToday} / {user.dailyQuota} musées utilisés aujourd&apos;hui
            </span>
          </div>
        )}

        <DisclaimerBanner />

        <form className="card" style={{ marginTop: '1.1rem' }} onSubmit={handleSubmit}>
          <div className="field">
            <label htmlFor="topic-input">Sujet de l&apos;exposition</label>
            <input
              id="topic-input"
              type="text"
              className="input"
              value={topic}
              onChange={(e) => {
                setTopic(e.target.value);
                idempotencyKeyRef.current = createIdempotencyKey();
              }}
              minLength={3}
              maxLength={200}
              required
              placeholder="Ex. : L'histoire d'Internet"
            />
            <span style={{ fontSize: '0.8rem', color: 'var(--ink-muted)' }}>{topic.trim().length} / 200 caractères</span>
          </div>

          <div className="field" style={{ maxWidth: 240 }}>
            <label htmlFor="room-count">Nombre de salles (3 à 6)</label>
            <select
              id="room-count"
              className="select"
              value={roomCount}
              onChange={(e) => setRoomCount(Number(e.target.value))}
            >
              {[3, 4, 5, 6].map((n) => (
                <option key={n} value={n}>{n} salles</option>
              ))}
            </select>
          </div>

          {error && <div className="alert alert-error" role="alert">{error}</div>}

          <button type="submit" className="btn btn-primary" disabled={busy}>
            <Sparkles size={16} aria-hidden="true" />
            <span>{busy ? 'Lancement…' : 'Lancer la génération'}</span>
          </button>
        </form>

        {museum && (
          <div className="card" style={{ marginTop: '1.25rem' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.75rem', flexWrap: 'wrap' }}>
              <div>
                <h2 style={{ marginBottom: '0.2rem' }}>{museum.title}</h2>
                <p style={{ margin: 0, color: 'var(--ink-muted)', fontSize: '0.9rem' }}>{museum.summary}</p>
              </div>
              <span className={`badge ${museum.status === 'Completed' ? 'badge-ok' : canResume ? 'badge-warn' : 'badge-accent'}`}>
                {museum.status === 'Completed' ? <CheckCircle2 size={13} /> : <Loader2 size={13} />}
                <span>{statusLabelFr(museum.status)}</span>
              </span>
            </div>

            {statusText && (
              <div className="alert alert-info" style={{ marginTop: '0.9rem', marginBottom: '0.9rem' }}>
                {statusText}
              </div>
            )}

            <div className="grid-2" style={{ marginTop: '0.9rem' }}>
              {streamedRooms.map((r) => {
                const pal = MOOD_PALETTE[r.mood] ?? MOOD_PALETTE.blueprint;
                return (
                  <div key={r.id} className="card" style={{ borderLeft: `4px solid ${pal.accent}` }}>
                    <div style={{ fontSize: '0.75rem', fontFamily: 'var(--font-mono)', color: 'var(--ink-muted)' }}>
                      SALLE {r.orderIndex} · {layoutLabelFr(r.layout)} · {pal.label}
                    </div>
                    <h3 style={{ fontSize: '1.05rem', marginBottom: '0.3rem' }}>{r.title}</h3>
                    <p style={{ margin: 0, fontSize: '0.86rem', color: 'var(--ink-muted)' }}>
                      {r.exhibits.length} objets validés
                    </p>
                  </div>
                );
              })}
            </div>

            <div style={{ display: 'flex', gap: '0.6rem', flexWrap: 'wrap', marginTop: '1.1rem' }}>
              {streamedRooms.length > 0 && (
                <Link to={`/museums/${museum.id}`} className="btn btn-primary btn-sm">
                  <span>Ouvrir la visite</span>
                  <ArrowRight size={14} aria-hidden="true" />
                </Link>
              )}
              {canResume && (
                <button type="button" className="btn btn-brass btn-sm" onClick={handleResume}>
                  Reprendre la génération
                </button>
              )}
            </div>
          </div>
        )}
      </div>
    </section>
  );
}
