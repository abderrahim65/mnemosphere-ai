import { MessageSquare } from 'lucide-react';
import type { ExhibitDto, RoomDto } from '../types/api';
import { exhibitTypeLabelFr, layoutLabelFr, MOOD_PALETTE, resolveLocalAssetUrl } from '../utils/museum';

interface ReadingMode2DProps {
  rooms: RoomDto[];
  onSelectExhibit: (exhibit: ExhibitDto, room: RoomDto) => void;
  webglUnavailable?: boolean;
}

export function ReadingMode2D({ rooms, onSelectExhibit, webglUnavailable = false }: ReadingMode2DProps) {
  return (
    <div data-testid="reading-mode-2d">
      {webglUnavailable && (
        <div className="alert alert-info" role="status">
          WebGL n&apos;est pas disponible sur cet appareil ou ce navigateur : le mode lecture 2D est activé automatiquement pour consulter l&apos;exposition complète.
        </div>
      )}

      {rooms.map((room) => {
        const palette = MOOD_PALETTE[room.mood] ?? MOOD_PALETTE.warm;
        return (
          <section key={room.id} className="room-2d" aria-labelledby={`room-heading-${room.id}`}>
            <div className="room-2d-header" style={{ borderLeft: `5px solid ${palette.accent}` }}>
              <div>
                <div style={{ fontSize: '0.78rem', fontFamily: 'var(--font-mono)', color: 'var(--ink-muted)' }}>
                  SALLE {room.orderIndex} · {layoutLabelFr(room.layout).toUpperCase()} · {palette.label.toUpperCase()}
                </div>
                <h2 id={`room-heading-${room.id}`} style={{ marginBottom: '0.35rem' }}>
                  {room.title}
                </h2>
                {room.narration && (
                  <p style={{ margin: 0, color: 'var(--ink-muted)', maxWidth: '68ch' }}>
                    {room.narration}
                  </p>
                )}
              </div>
            </div>

            <div className="exhibit-grid">
              {room.exhibits.map((ex) => {
                const imgUrl = resolveLocalAssetUrl(ex.assetId);
                return (
                  <article key={ex.id} className="exhibit-card">
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '0.5rem' }}>
                      <span className="badge badge-accent">{exhibitTypeLabelFr(ex.type)}</span>
                    </div>

                    {imgUrl && (ex.type === 'image' || ex.type === 'floating') && (
                      <figure style={{ margin: 0 }}>
                        <img src={imgUrl} alt={`Illustration symbolique : ${ex.title}`} loading="lazy" />
                        <figcaption style={{ fontSize: '0.72rem', color: 'var(--ink-muted)', marginTop: '0.2rem' }}>
                          Illustration symbolique locale ({ex.assetId})
                        </figcaption>
                      </figure>
                    )}

                    <h3 style={{ fontSize: '1.05rem', marginBottom: 0 }}>{ex.title}</h3>
                    <p style={{ margin: 0, fontSize: '0.9rem', color: 'var(--ink-muted)', flex: 1 }}>
                      {ex.text}
                    </p>

                    <button
                      type="button"
                      className="btn btn-sm"
                      onClick={() => onSelectExhibit(ex, room)}
                    >
                      <MessageSquare size={14} aria-hidden="true" />
                      <span>Détails &amp; guide IA</span>
                    </button>
                  </article>
                );
              })}
            </div>
          </section>
        );
      })}
    </div>
  );
}
