import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { X, Send, ThumbsUp, ThumbsDown } from 'lucide-react';
import { api, ApiError } from '../api/client';
import { useAuth } from '../context/AuthContext';
import type { ExhibitDto, GuideMessageDto, RoomDto } from '../types/api';
import { exhibitTypeLabelFr, resolveLocalAssetUrl } from '../utils/museum';
import { DisclaimerBanner } from './DisclaimerBanner';

interface GuideDrawerProps {
  museumId: string;
  exhibit: ExhibitDto;
  room: RoomDto;
  onClose: () => void;
}

export function GuideDrawer({ museumId, exhibit, room, onClose }: GuideDrawerProps) {
  const { user } = useAuth();
  const [history, setHistory] = useState<GuideMessageDto[]>([]);
  const [question, setQuestion] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [feedbackSent, setFeedbackSent] = useState<string | null>(null);

  const imgUrl = resolveLocalAssetUrl(exhibit.assetId);

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') onClose();
    };
    window.addEventListener('keydown', onKey);
    return () => window.removeEventListener('keydown', onKey);
  }, [onClose]);

  useEffect(() => {
    if (!user) return;
    api.guideHistory(exhibit.id)
      .then(setHistory)
      .catch(() => setHistory([]));
  }, [exhibit.id, user]);

  const submitQuestion = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    if (question.trim().length < 3) {
      setError('Posez une question d’au moins 3 caractères.');
      return;
    }
    setBusy(true);
    try {
      const msg = await api.askGuide(exhibit.id, question.trim());
      setHistory((prev) => [...prev, msg]);
      setQuestion('');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de contacter le guide IA.');
    } finally {
      setBusy(false);
    }
  };

  const quickFeedback = async (isHelpful: boolean) => {
    setError(null);
    try {
      await api.sendFeedback({
        museumId,
        exhibitId: exhibit.id,
        isHelpful,
        reason: isHelpful ? 'Utile' : 'À vérifier / imprécis',
      });
      setFeedbackSent(isHelpful ? 'Merci pour votre avis positif.' : 'Signalement enregistré pour vérification.');
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible d’envoyer le retour.');
    }
  };

  return (
    <div className="drawer-backdrop" role="dialog" aria-modal="true" aria-label={`Fiche objet : ${exhibit.title}`} onClick={onClose}>
      <aside className="drawer-panel" onClick={(e) => e.stopPropagation()}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '0.75rem' }}>
          <div>
            <div style={{ fontSize: '0.76rem', fontFamily: 'var(--font-mono)', color: 'var(--ink-muted)' }}>
              SALLE {room.orderIndex} · {exhibitTypeLabelFr(exhibit.type).toUpperCase()}
            </div>
            <h2 style={{ marginBottom: 0 }}>{exhibit.title}</h2>
          </div>
          <button type="button" className="btn btn-sm" onClick={onClose} aria-label="Fermer la fiche">
            <X size={16} />
          </button>
        </div>

        <DisclaimerBanner />

        {imgUrl && (
          <figure style={{ margin: 0 }}>
            <img
              src={imgUrl}
              alt={`Illustration symbolique : ${exhibit.title}`}
              style={{ width: '100%', borderRadius: 8, border: '1px solid var(--border)' }}
            />
            <figcaption style={{ fontSize: '0.74rem', color: 'var(--ink-muted)', marginTop: '0.25rem' }}>
              Illustration symbolique locale ({exhibit.assetId}) — licence CC0-1.0
            </figcaption>
          </figure>
        )}

        <p style={{ margin: 0 }}>{exhibit.text}</p>

        {user && (
          <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', flexWrap: 'wrap' }}>
            <span style={{ fontSize: '0.82rem', color: 'var(--ink-muted)' }}>Cette fiche est-elle utile ?</span>
            <button type="button" className="btn btn-sm" onClick={() => quickFeedback(true)}>
              <ThumbsUp size={13} aria-hidden="true" /> Utile
            </button>
            <button type="button" className="btn btn-sm" onClick={() => quickFeedback(false)}>
              <ThumbsDown size={13} aria-hidden="true" /> Signaler
            </button>
            {feedbackSent && <span style={{ fontSize: '0.8rem', color: 'var(--sage)' }}>{feedbackSent}</span>}
          </div>
        )}

        <hr style={{ border: 0, borderTop: '1px solid var(--border)', width: '100%' }} />

        <h3 style={{ fontSize: '1.05rem', marginBottom: 0 }}>Guide IA contextuel</h3>

        {!user ? (
          <div className="alert alert-info">
            <Link to="/auth">Connectez-vous</Link> pour interroger le guide IA sur cet objet ou envoyer un signalement.
          </div>
        ) : (
          <>
            <div style={{ display: 'flex', flexDirection: 'column', gap: '0.6rem', flex: 1 }}>
              {history.length === 0 && (
                <p style={{ fontSize: '0.86rem', color: 'var(--ink-muted)', margin: 0 }}>
                  Posez une question limitée à cet objet et au thème de l’exposition.
                </p>
              )}
              {history.map((m) => (
                <div key={m.id} style={{ display: 'flex', flexDirection: 'column', gap: '0.35rem' }}>
                  <div className="chat-bubble chat-q">{m.question}</div>
                  <div className="chat-bubble chat-a">
                    <div>{m.answer}</div>
                    <div style={{ fontSize: '0.72rem', fontFamily: 'var(--font-mono)', color: 'var(--ink-muted)', marginTop: '0.35rem' }}>
                      {m.modelUsed} · prompt {m.promptVersion}
                    </div>
                  </div>
                </div>
              ))}
            </div>

            {error && <div className="alert alert-error">{error}</div>}

            <form onSubmit={submitQuestion} style={{ display: 'flex', gap: '0.5rem' }}>
              <input
                type="text"
                className="input"
                value={question}
                onChange={(e) => setQuestion(e.target.value)}
                placeholder="Ex. : Pourquoi cette étape est-elle importante ?"
                maxLength={350}
                aria-label="Votre question au guide IA"
              />
              <button type="submit" className="btn btn-primary" disabled={busy}>
                <Send size={15} aria-hidden="true" />
              </button>
            </form>
          </>
        )}
      </aside>
    </div>
  );
}
