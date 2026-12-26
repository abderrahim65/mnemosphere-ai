import { lazy, Suspense, useEffect, useMemo, useState } from 'react';
import { useParams } from 'react-router-dom';
import { Box, BookOpen, Share2, Link2Off, RefreshCw, Copy, Check } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { ExhibitDto, MuseumDetailDto, RoomDto } from '../types/api';
import { DisclaimerBanner } from '../components/DisclaimerBanner';
import { ReadingMode2D } from '../components/ReadingMode2D';
import { GuideDrawer } from '../components/GuideDrawer';
import { FeedbackWidget } from '../components/FeedbackWidget';
import { isWebGLAvailable, statusLabelFr } from '../utils/museum';

// Lazy-load Three.js / R3F bundle so 2D reading mode and initial load stay lightweight
const MuseumScene3D = lazy(() =>
  import('../components/MuseumScene3D').then((m) => ({ default: m.MuseumScene3D }))
);

interface MuseumViewerPageProps {
  sharedToken?: string;
}

export function MuseumViewerPage({ sharedToken }: MuseumViewerPageProps) {
  const params = useParams<{ id?: string; token?: string }>();
  const { user } = useAuth();
  const activeToken = sharedToken ?? params.token;
  const museumId = params.id;

  const [museum, setMuseum] = useState<MuseumDetailDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [mode, setMode] = useState<'3d' | '2d'>('3d');
  const [activeRoomIndex, setActiveRoomIndex] = useState(0);
  const [selected, setSelected] = useState<{ exhibit: ExhibitDto; room: RoomDto } | null>(null);
  const [copied, setCopied] = useState(false);

  const webglOk = useMemo(() => isWebGLAvailable(), []);

  useEffect(() => {
    if (!webglOk) setMode('2d');
  }, [webglOk]);

  const load = async () => {
    setLoading(true);
    setError(null);
    try {
      const data = activeToken
        ? await api.getSharedMuseum(activeToken)
        : museumId
          ? await api.getMuseum(museumId)
          : null;
      if (!data) throw new ApiError(404, 'Musée introuvable.');
      setMuseum(data);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de charger ce musée.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    setActiveRoomIndex(0);
    setSelected(null);
    void load();
  }, [activeToken, museumId]);

  useEffect(() => {
    if (!museum || (museum.status !== 'Queued' && museum.status !== 'Generating')) return;
    let cancelled = false;
    const timer = window.setInterval(async () => {
      try {
        const latest = activeToken
          ? await api.getSharedMuseum(activeToken)
          : await api.getMuseum(museum.id);
        if (!cancelled) setMuseum(latest);
      } catch {
        // keep polling silently on transient errors
      }
    }, 2000);
    return () => {
      cancelled = true;
      window.clearInterval(timer);
    };
  }, [museum?.id, museum?.status, activeToken]);

  const isOwnerOrAdmin = Boolean(
    user && museum && (museum.ownerId === user.id || user.roles.includes('Admin'))
  );

  const shareUrl = museum?.shareToken ? `${window.location.origin}/shared/${museum.shareToken}` : null;

  const handleShare = async () => {
    if (!museum) return;
    setError(null);
    try {
      const res = await api.shareMuseum(museum.id);
      setMuseum({ ...museum, shareToken: res.shareToken, visibility: res.visibility });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de créer le lien de partage.');
    }
  };

  const handleRevoke = async () => {
    if (!museum) return;
    setError(null);
    try {
      await api.revokeShare(museum.id);
      setMuseum({ ...museum, shareToken: null, visibility: 'Private' });
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de révoquer le lien.');
    }
  };

  const handleCopy = async () => {
    if (!shareUrl) return;
    try {
      await navigator.clipboard.writeText(shareUrl);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      setCopied(false);
    }
  };

  const handleResume = async () => {
    if (!museum) return;
    setError(null);
    try {
      await api.resumeMuseum(museum.id);
      setMuseum((prev) => (prev ? { ...prev, status: 'Queued', lastErrorMessage: null } : prev));
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de reprendre la génération.');
    }
  };

  if (loading) {
    return (
      <section className="section">
        <div className="container"><div className="card">Chargement de l&apos;exposition…</div></div>
      </section>
    );
  }

  if (error || !museum) {
    return (
      <section className="section">
        <div className="container">
          <div className="alert alert-error" role="alert">{error || 'Exposition introuvable.'}</div>
        </div>
      </section>
    );
  }

  const canResume = isOwnerOrAdmin && (museum.status === 'Partial' || museum.status === 'Failed' || museum.status === 'WaitingQuota');

  return (
    <section className="section" style={{ paddingTop: '1.25rem' }}>
      <div className="container">
        <div className="viewer-header">
          <div style={{ maxWidth: 680 }}>
            <div style={{ display: 'flex', gap: '0.45rem', flexWrap: 'wrap', marginBottom: '0.4rem' }}>
              <span className={`badge ${museum.status === 'Completed' ? 'badge-ok' : 'badge-warn'}`}>
                {statusLabelFr(museum.status)}
              </span>
              <span className="badge badge-mono">{museum.modelUsed}</span>
              <span className="badge badge-mono">prompt {museum.promptVersion}</span>
              <span className="badge badge-mono">schéma {museum.schemaVersion}</span>
            </div>
            <h1 style={{ fontSize: '2rem', marginBottom: '0.25rem' }}>{museum.title}</h1>
            <p style={{ margin: 0, color: 'var(--ink-muted)' }}>{museum.summary}</p>
          </div>

          <div className="viewer-toolbar">
            <button
              type="button"
              className={`btn btn-sm ${mode === '3d' ? 'btn-primary' : ''}`}
              onClick={() => setMode('3d')}
              disabled={!webglOk}
              title={webglOk ? 'Visite 3D' : 'WebGL indisponible'}
            >
              <Box size={14} aria-hidden="true" /> Visite 3D
            </button>
            <button
              type="button"
              className={`btn btn-sm ${mode === '2d' ? 'btn-primary' : ''}`}
              onClick={() => setMode('2d')}
            >
              <BookOpen size={14} aria-hidden="true" /> Mode 2D
            </button>

            {canResume && (
              <button type="button" className="btn btn-brass btn-sm" onClick={handleResume}>
                <RefreshCw size={14} aria-hidden="true" /> Reprendre
              </button>
            )}

            {isOwnerOrAdmin && !activeToken && (
              museum.shareToken ? (
                <button type="button" className="btn btn-danger btn-sm" onClick={handleRevoke}>
                  <Link2Off size={14} aria-hidden="true" /> Révoquer le lien
                </button>
              ) : (
                <button type="button" className="btn btn-sm" onClick={handleShare}>
                  <Share2 size={14} aria-hidden="true" /> Partager
                </button>
              )
            )}
          </div>
        </div>

        <div style={{ marginBottom: '0.9rem' }}>
          <DisclaimerBanner text={museum.aiDisclaimer} />
        </div>

        {isOwnerOrAdmin && shareUrl && !activeToken && (
          <div className="alert alert-info" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.75rem', flexWrap: 'wrap' }}>
            <span>Lien public actif : <code style={{ fontFamily: 'var(--font-mono)' }}>{shareUrl}</code></span>
            <button type="button" className="btn btn-sm" onClick={handleCopy}>
              {copied ? <Check size={14} /> : <Copy size={14} />}
              <span>{copied ? 'Copié' : 'Copier'}</span>
            </button>
          </div>
        )}

        {museum.lastErrorMessage && (
          <div className="alert alert-error">{museum.lastErrorMessage}</div>
        )}

        {museum.rooms.length === 0 ? (
          <div className="card">
            <p style={{ margin: 0, color: 'var(--ink-muted)' }}>
              Aucune salle validée pour le moment. Actualisez ou reprenez la génération.
            </p>
          </div>
        ) : mode === '3d' && webglOk ? (
          <Suspense fallback={<div className="card">Chargement de la scène 3D…</div>}>
            <MuseumScene3D
              rooms={museum.rooms}
              activeRoomIndex={activeRoomIndex}
              onActiveRoomChange={setActiveRoomIndex}
              onSelectExhibit={(exhibit, room) => setSelected({ exhibit, room })}
            />
          </Suspense>
        ) : (
          <ReadingMode2D
            rooms={museum.rooms}
            webglUnavailable={!webglOk}
            onSelectExhibit={(exhibit, room) => setSelected({ exhibit, room })}
          />
        )}

        {user && (
          <div style={{ marginTop: '1.8rem' }}>
            <FeedbackWidget museumId={museum.id} />
          </div>
        )}
      </div>

      {selected && (
        <GuideDrawer
          museumId={museum.id}
          exhibit={selected.exhibit}
          room={selected.room}
          onClose={() => setSelected(null)}
        />
      )}
    </section>
  );
}
