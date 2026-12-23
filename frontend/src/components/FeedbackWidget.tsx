import { useState } from 'react';
import { ThumbsUp, ThumbsDown } from 'lucide-react';
import { api, ApiError } from '../api/client';

interface FeedbackWidgetProps {
  museumId: string;
}

export function FeedbackWidget({ museumId }: FeedbackWidgetProps) {
  const [choice, setChoice] = useState<boolean | null>(null);
  const [reason, setReason] = useState('');
  const [comment, setComment] = useState('');
  const [sent, setSent] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (choice === null) return;
    setError(null);
    try {
      await api.sendFeedback({
        museumId,
        isHelpful: choice,
        reason: reason || (choice ? 'Utile' : 'Erreur signalée'),
        comment: comment.trim() || undefined,
      });
      setSent(true);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Erreur lors de l’envoi.');
    }
  };

  if (sent) {
    return (
      <div className="alert alert-ok">
        Merci pour votre retour. Il alimente les indicateurs de qualité dans l’espace Pilotage IA.
      </div>
    );
  }

  return (
    <form className="card" onSubmit={submit}>
      <h3 style={{ fontSize: '1.05rem', marginBottom: '0.5rem' }}>Évaluer cette exposition</h3>
      <div style={{ display: 'flex', gap: '0.5rem', flexWrap: 'wrap', marginBottom: '0.75rem' }}>
        <button
          type="button"
          className={`btn btn-sm ${choice === true ? 'btn-primary' : ''}`}
          onClick={() => setChoice(true)}
        >
          <ThumbsUp size={14} aria-hidden="true" /> Utile
        </button>
        <button
          type="button"
          className={`btn btn-sm ${choice === false ? 'btn-danger' : ''}`}
          onClick={() => setChoice(false)}
        >
          <ThumbsDown size={14} aria-hidden="true" /> Pas utile / Signaler une erreur
        </button>
      </div>

      {choice !== null && (
        <>
          <div className="field">
            <label htmlFor="fb-reason">Motif</label>
            <select id="fb-reason" className="select" value={reason} onChange={(e) => setReason(e.target.value)}>
              <option value="">Sélectionner…</option>
              <option value="Clair et structuré">Clair et structuré</option>
              <option value="Inexactitude factuelle">Inexactitude factuelle</option>
              <option value="Contenu hors sujet">Contenu hors sujet</option>
              <option value="Problème d'affichage">Problème d’affichage</option>
            </select>
          </div>
          <div className="field">
            <label htmlFor="fb-comment">Précision (optionnel)</label>
            <textarea
              id="fb-comment"
              className="textarea"
              value={comment}
              onChange={(e) => setComment(e.target.value)}
              maxLength={500}
              placeholder="Indiquez la salle ou l'affirmation à vérifier…"
            />
          </div>
          {error && <div className="alert alert-error">{error}</div>}
          <button type="submit" className="btn btn-primary btn-sm">Envoyer le retour</button>
        </>
      )}
    </form>
  );
}
