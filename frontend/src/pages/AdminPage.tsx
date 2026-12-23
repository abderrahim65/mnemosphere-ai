import { useEffect, useState } from 'react';
import { RotateCcw, Save, Shield } from 'lucide-react';
import { api, ApiError } from '../api/client';
import type { AdminUserDto, AiStatusDto, FeedbackDto } from '../types/api';
import { statusLabelFr } from '../utils/museum';

export function AdminPage() {
  const [status, setStatus] = useState<AiStatusDto | null>(null);
  const [users, setUsers] = useState<AdminUserDto[]>([]);
  const [feedback, setFeedback] = useState<FeedbackDto[]>([]);
  const [activeModel, setActiveModel] = useState('');
  const [fallbackModel, setFallbackModel] = useState('');
  const [activePromptVersion, setActivePromptVersion] = useState('v1');
  const [notice, setNotice] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const load = async () => {
    setError(null);
    try {
      const [s, u, f] = await Promise.all([
        api.adminAiStatus(),
        api.adminUsers(),
        api.adminFeedback(),
      ]);
      setStatus(s);
      setUsers(u);
      setFeedback(f);
      setActiveModel(s.activeModel);
      setFallbackModel(s.fallbackModel);
      setActivePromptVersion(s.activePromptVersion);
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Accès administrateur requis.');
    }
  };

  useEffect(() => {
    void load();
  }, []);

  const saveConfig = async (e: React.FormEvent) => {
    e.preventDefault();
    setNotice(null);
    setError(null);
    try {
      await api.adminUpdateAiConfig({ activeModel, fallbackModel, activePromptVersion });
      setNotice('Configuration IA mise à jour et tracée dans le journal d’audit.');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Mise à jour impossible.');
    }
  };

  const rollback = async () => {
    setNotice(null);
    setError(null);
    try {
      await api.adminRollbackAiConfig();
      setNotice('Retour arrière effectué vers la configuration précédente.');
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Retour arrière impossible.');
    }
  };

  const updateUser = async (u: AdminUserDto, patch: { isActive?: boolean; dailyQuota?: number }) => {
    setError(null);
    try {
      await api.adminUpdateUser(u.id, patch);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de modifier le compte.');
    }
  };

  const updateFeedbackStatus = async (id: string, nextStatus: string) => {
    setError(null);
    try {
      await api.adminUpdateFeedback(id, nextStatus);
      await load();
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Impossible de mettre à jour le signalement.');
    }
  };

  return (
    <section className="section">
      <div className="container">
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.6rem', marginBottom: '1rem' }}>
          <Shield size={24} color="var(--accent)" aria-hidden="true" />
          <h1 style={{ marginBottom: 0 }}>Pilotage IA &amp; administration</h1>
        </div>

        {error && <div className="alert alert-error" role="alert">{error}</div>}
        {notice && <div className="alert alert-ok" role="status">{notice}</div>}

        {status && (
          <>
            <div className="grid-3" style={{ marginBottom: '1.25rem' }}>
              <div className="card">
                <div className="kpi-value">{status.firstTryValidRatePct}%</div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>JSON valide au 1er essai (cible ≥ 90 %)</div>
              </div>
              <div className="card">
                <div className="kpi-value">{status.afterRetryValidRatePct}%</div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>JSON valide après 1 reprise (cible ≥ 98 %)</div>
              </div>
              <div className="card">
                <div className="kpi-value">
                  {status.medianFirstRoomLatencyMs != null ? `${status.medianFirstRoomLatencyMs} ms` : '—'}
                </div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>Latence médiane 1re salle (cible &lt; 15 s)</div>
              </div>
              <div className="card">
                <div className="kpi-value">{status.helpfulRatePct != null ? `${status.helpfulRatePct}%` : '—'}</div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>
                  Avis utiles ({status.helpfulFeedbackCount} / {status.helpfulFeedbackCount + status.unhelpfulFeedbackCount})
                </div>
              </div>
              <div className="card">
                <div className="kpi-value">{status.openFeedbackCount}</div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>Signalements ouverts</div>
              </div>
              <div className="card">
                <div className="kpi-value">{status.providerMode}</div>
                <div style={{ fontSize: '0.86rem', color: 'var(--ink-muted)' }}>
                  API live configurée : {status.liveApiConfigured ? 'Oui' : 'Non'}
                </div>
              </div>
            </div>

            <form className="card" style={{ marginBottom: '1.25rem' }} onSubmit={saveConfig}>
              <h2 style={{ fontSize: '1.25rem' }}>Configuration active</h2>
              <div className="grid-3">
                <div className="field">
                  <label htmlFor="cfg-model">Modèle actif</label>
                  <select id="cfg-model" className="select" value={activeModel} onChange={(e) => setActiveModel(e.target.value)}>
                    {status.availableModels.map((m) => (
                      <option key={m} value={m}>{m}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="cfg-fallback">Modèle de repli</label>
                  <select id="cfg-fallback" className="select" value={fallbackModel} onChange={(e) => setFallbackModel(e.target.value)}>
                    {status.availableModels.map((m) => (
                      <option key={m} value={m}>{m}</option>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="cfg-prompt">Version de prompt</label>
                  <select id="cfg-prompt" className="select" value={activePromptVersion} onChange={(e) => setActivePromptVersion(e.target.value)}>
                    {status.availablePromptVersions.map((v) => (
                      <option key={v} value={v}>{v}</option>
                    ))}
                  </select>
                </div>
              </div>

              <div style={{ display: 'flex', gap: '0.6rem', flexWrap: 'wrap', alignItems: 'center' }}>
                <button type="submit" className="btn btn-primary btn-sm">
                  <Save size={14} aria-hidden="true" /> Enregistrer
                </button>
                <button type="button" className="btn btn-brass btn-sm" onClick={rollback}>
                  <RotateCcw size={14} aria-hidden="true" /> Retour arrière
                </button>
                <span style={{ fontSize: '0.8rem', color: 'var(--ink-muted)', fontFamily: 'var(--font-mono)' }}>
                  Précédent : {status.previousModel ?? '—'} · prompt {status.previousPromptVersion ?? '—'}
                </span>
              </div>
            </form>

            <div className="card" style={{ marginBottom: '1.25rem' }}>
              <h2 style={{ fontSize: '1.25rem' }}>Exécutions récentes</h2>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Musée</th>
                      <th>Modèle</th>
                      <th>Prompt</th>
                      <th>1er essai</th>
                      <th>Reprises</th>
                      <th>Latence 1re salle</th>
                      <th>Statut</th>
                    </tr>
                  </thead>
                  <tbody>
                    {status.recentRuns.map((r) => (
                      <tr key={r.id}>
                        <td>{r.museumTitle}</td>
                        <td style={{ fontFamily: 'var(--font-mono)', fontSize: '0.8rem' }}>{r.model}</td>
                        <td>{r.promptVersion}</td>
                        <td>{r.roomsValidFirstTry} / {r.roomsAttempted}</td>
                        <td>{r.retryCount}{r.fallbackUsed ? ' (repli)' : ''}</td>
                        <td>{r.firstRoomLatencyMs != null ? `${r.firstRoomLatencyMs} ms` : '—'}</td>
                        <td><span className="badge">{statusLabelFr(r.status)}</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card" style={{ marginBottom: '1.25rem' }}>
              <h2 style={{ fontSize: '1.25rem' }}>Comptes &amp; quotas</h2>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Utilisateur</th>
                      <th>Rôles</th>
                      <th>Usage / Quota</th>
                      <th>Statut</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {users.map((u) => (
                      <tr key={u.id}>
                        <td>
                          <strong>{u.displayName}</strong>
                          <div style={{ fontSize: '0.8rem', color: 'var(--ink-muted)' }}>{u.email}</div>
                        </td>
                        <td>{u.roles.join(', ')}</td>
                        <td>{u.usedToday} / {u.dailyQuota}</td>
                        <td><span className={`badge ${u.isActive ? 'badge-ok' : 'badge-danger'}`}>{u.isActive ? 'Actif' : 'Suspendu'}</span></td>
                        <td>
                          <div style={{ display: 'flex', gap: '0.35rem', flexWrap: 'wrap' }}>
                            <button type="button" className="btn btn-sm" onClick={() => updateUser(u, { isActive: !u.isActive })}>
                              {u.isActive ? 'Suspendre' : 'Réactiver'}
                            </button>
                            <button type="button" className="btn btn-sm" onClick={() => updateUser(u, { dailyQuota: u.dailyQuota + 5 })}>
                              +5 quota
                            </button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card" style={{ marginBottom: '1.25rem' }}>
              <h2 style={{ fontSize: '1.25rem' }}>Retours &amp; signalements</h2>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Musée / Objet</th>
                      <th>Avis</th>
                      <th>Motif / Commentaire</th>
                      <th>Statut</th>
                    </tr>
                  </thead>
                  <tbody>
                    {feedback.map((f) => (
                      <tr key={f.id}>
                        <td>
                          {f.museumTitle}
                          {f.exhibitTitle && <div style={{ fontSize: '0.8rem', color: 'var(--ink-muted)' }}>{f.exhibitTitle}</div>}
                        </td>
                        <td>
                          <span className={`badge ${f.isHelpful ? 'badge-ok' : 'badge-danger'}`}>
                            {f.isHelpful ? 'Utile' : 'Signalé'}
                          </span>
                        </td>
                        <td>
                          {f.reason || '—'}
                          {f.comment && <div style={{ fontSize: '0.8rem', color: 'var(--ink-muted)' }}>{f.comment}</div>}
                        </td>
                        <td>
                          <select
                            className="select"
                            style={{ minWidth: 120 }}
                            value={f.status}
                            onChange={(e) => updateFeedbackStatus(f.id, e.target.value)}
                          >
                            <option value="Open">Ouvert</option>
                            <option value="Reviewed">Vérifié</option>
                            <option value="Resolved">Résolu</option>
                          </select>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>

            <div className="card">
              <h2 style={{ fontSize: '1.25rem' }}>Journal d&apos;audit</h2>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Administrateur</th>
                      <th>Action</th>
                      <th>Cible</th>
                      <th>Détails</th>
                    </tr>
                  </thead>
                  <tbody>
                    {status.recentAuditLogs.length === 0 ? (
                      <tr><td colSpan={4} style={{ color: 'var(--ink-muted)' }}>Aucune action enregistrée.</td></tr>
                    ) : status.recentAuditLogs.map((l) => (
                      <tr key={l.id}>
                        <td>{l.adminEmail}</td>
                        <td><span className="badge badge-mono">{l.action}</span></td>
                        <td>{l.target}</td>
                        <td>{l.details}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </>
        )}
      </div>
    </section>
  );
}
