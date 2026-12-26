import { useEffect, useMemo, useRef, useState } from 'react';
import { Canvas, useFrame, useThree } from '@react-three/fiber';
import { CanvasTexture, type Group, SRGBColorSpace } from 'three';
import gsap from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import Lenis from 'lenis';
import type { ExhibitDto, RoomDto } from '../types/api';
import { layoutLabelFr, MOOD_PALETTE, prefersReducedMotion, exhibitTypeLabelFr, resolveLocalAssetUrl } from '../utils/museum';
import { ArtifactPrefab } from './ArtifactPrefab';

gsap.registerPlugin(ScrollTrigger);

const ROOM_SPACING = 22;

interface MuseumScene3DProps {
  rooms: RoomDto[];
  onSelectExhibit: (exhibit: ExhibitDto, room: RoomDto) => void;
  activeRoomIndex: number;
  onActiveRoomChange: (idx: number) => void;
}

function wrapTextLines(
  ctx: CanvasRenderingContext2D,
  text: string,
  maxWidth: number,
  maxLines: number
): string[] {
  const words = text.trim().split(/\s+/).filter(Boolean);
  const lines: string[] = [];
  let line = '';
  let truncated = false;

  for (let i = 0; i < words.length; i++) {
    const w = words[i];
    const test = line ? `${line} ${w}` : w;
    if (ctx.measureText(test).width > maxWidth && line) {
      if (lines.length + 1 >= maxLines) {
        truncated = true;
        break;
      }
      lines.push(line);
      line = w;
    } else {
      line = test;
    }
  }

  if (line) {
    if (truncated) {
      while (line.length > 3 && ctx.measureText(`${line}…`).width > maxWidth) {
        line = line.slice(0, -1).trimEnd();
      }
      lines.push(`${line}…`);
    } else {
      lines.push(line);
    }
  }

  return lines.slice(0, maxLines);
}

function drawLines(
  ctx: CanvasRenderingContext2D,
  lines: string[],
  x: number,
  startY: number,
  lineHeight: number
) {
  lines.forEach((l, i) => ctx.fillText(l, x, startY + i * lineHeight));
}

function extractTimelineDate(text: string): { badge: string | null; body: string } {
  const match = text.match(/^([^:]{2,28})\s*:\s*(.+)$/);
  if (!match) return { badge: null, body: text };
  return { badge: match[1].trim(), body: match[2].trim() };
}

function createBannerTexture(
  heading: string,
  subtitle: string,
  bgColor: string,
  fgColor: string,
  accentColor: string,
  width = 1024,
  height = 200
): CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    ctx.fillStyle = bgColor;
    ctx.fillRect(0, 0, width, height);
    ctx.fillStyle = accentColor;
    ctx.fillRect(0, 0, width, 12);

    ctx.fillStyle = fgColor;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';

    ctx.font = 'bold 40px Georgia, serif';
    const titleLines = wrapTextLines(ctx, heading, width - 80, 2);
    const titleStartY = subtitle ? height * 0.4 - ((titleLines.length - 1) * 44) / 2 : height * 0.52;
    drawLines(ctx, titleLines, width / 2, titleStartY, 44);

    if (subtitle) {
      ctx.font = '24px sans-serif';
      ctx.globalAlpha = 0.85;
      ctx.fillText(subtitle, width / 2, height * 0.78);
      ctx.globalAlpha = 1;
    }
  }
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

function createSlideTexture(
  exhibit: ExhibitDto,
  accentColor: string
): CanvasTexture {
  const width = 1024;
  const height = 640;
  const padX = 56;
  const maxTextW = width - padX * 2;
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');

  if (ctx) {
    const isTimeline = exhibit.type === 'timeline';
    ctx.fillStyle = isTimeline ? '#182436' : '#1b222d';
    ctx.fillRect(0, 0, width, height);

    // Top accent bar & subtle inner border
    ctx.fillStyle = accentColor;
    ctx.fillRect(0, 0, width, 18);
    ctx.strokeStyle = 'rgba(255,255,255,0.12)';
    ctx.lineWidth = 3;
    ctx.strokeRect(24, 34, width - 48, height - 58);

    ctx.textAlign = 'left';
    ctx.textBaseline = 'top';

    // Eyebrow badge
    const typeLabel = exhibitTypeLabelFr(exhibit.type).toUpperCase();
    ctx.font = 'bold 20px ui-monospace, monospace';
    ctx.fillStyle = accentColor;
    ctx.fillText(typeLabel, padX, 60);

    let cursorY = 104;

    if (isTimeline) {
      const { badge, body } = extractTimelineDate(exhibit.text);
      if (badge) {
        ctx.font = 'bold 24px ui-monospace, monospace';
        const pillW = Math.min(maxTextW, ctx.measureText(badge).width + 38);
        ctx.fillStyle = accentColor;
        ctx.fillRect(padX, cursorY, pillW, 46);
        ctx.fillStyle = '#121821';
        ctx.fillText(badge, padX + 19, cursorY + 11);
        cursorY += 66;
      }

      ctx.font = 'bold 42px Georgia, serif';
      ctx.fillStyle = '#f8f4ec';
      const titleLines = wrapTextLines(ctx, exhibit.title, maxTextW, 2);
      drawLines(ctx, titleLines, padX, cursorY, 50);
      cursorY += titleLines.length * 50 + 22;

      // Vertical timeline bar + body text
      ctx.fillStyle = accentColor;
      ctx.fillRect(padX, cursorY, 6, Math.max(120, height - cursorY - 96));

      ctx.font = '28px sans-serif';
      ctx.fillStyle = '#e6dfd1';
      const bodyLines = wrapTextLines(ctx, body, maxTextW - 34, 7);
      drawLines(ctx, bodyLines, padX + 28, cursorY + 2, 40);
    } else {
      ctx.font = 'bold 42px Georgia, serif';
      ctx.fillStyle = '#f8f4ec';
      const titleLines = wrapTextLines(ctx, exhibit.title, maxTextW, 2);
      drawLines(ctx, titleLines, padX, cursorY, 50);
      cursorY += titleLines.length * 50 + 18;

      ctx.fillStyle = accentColor;
      ctx.fillRect(padX, cursorY, 120, 5);
      cursorY += 28;

      ctx.font = '27px sans-serif';
      ctx.fillStyle = '#e6dfd1';
      const bodyLines = wrapTextLines(ctx, exhibit.text, maxTextW, 8);
      drawLines(ctx, bodyLines, padX, cursorY, 39);
    }

    // Footer hint
    ctx.font = '18px sans-serif';
    ctx.fillStyle = 'rgba(248, 244, 236, 0.58)';
    ctx.fillText('Cliquez pour lire la fiche complète et interroger le guide IA', padX, height - 58);
  }

  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

function createCaptionedImageTexture(
  img: HTMLImageElement,
  exhibit: ExhibitDto,
  accentColor: string
): CanvasTexture {
  const width = 1024;
  const height = 640;
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');

  if (ctx) {
    ctx.fillStyle = '#f7f3eb';
    ctx.fillRect(0, 0, width, height);

    // Top illustration region
    const imgH = 408;
    ctx.drawImage(img, 0, 0, width, imgH);

    // Accent separator
    ctx.fillStyle = accentColor;
    ctx.fillRect(0, imgH, width, 8);

    // Subtle symbolic badge over top-left
    ctx.fillStyle = 'rgba(18, 24, 33, 0.78)';
    ctx.fillRect(22, 20, 290, 34);
    ctx.font = 'bold 16px ui-monospace, monospace';
    ctx.fillStyle = '#f8f4ec';
    ctx.textAlign = 'left';
    ctx.textBaseline = 'top';
    ctx.fillText('ILLUSTRATION SYMBOLIQUE', 36, 29);

    // Bottom caption panel with title + explanatory text
    const padX = 40;
    ctx.font = 'bold 32px Georgia, serif';
    ctx.fillStyle = '#1b222d';
    const titleLines = wrapTextLines(ctx, exhibit.title, width - padX * 2, 1);
    drawLines(ctx, titleLines, padX, imgH + 26, 36);

    ctx.font = '23px sans-serif';
    ctx.fillStyle = '#3f4754';
    const bodyLines = wrapTextLines(ctx, exhibit.text, width - padX * 2, 4);
    drawLines(ctx, bodyLines, padX, imgH + 74, 31);
  }

  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

function createPlinthTexture(
  exhibit: ExhibitDto,
  accentColor: string
): CanvasTexture {
  const width = 640;
  const height = 180;
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    ctx.fillStyle = '#252c37';
    ctx.fillRect(0, 0, width, height);
    ctx.fillStyle = accentColor;
    ctx.fillRect(0, 0, width, 8);

    ctx.textAlign = 'center';
    ctx.textBaseline = 'top';
    ctx.font = 'bold 28px Georgia, serif';
    ctx.fillStyle = '#f8f4ec';
    const titleLines = wrapTextLines(ctx, exhibit.title, width - 44, 1);
    drawLines(ctx, titleLines, width / 2, 26, 32);

    ctx.font = '20px sans-serif';
    ctx.fillStyle = '#d7d1c5';
    const descLines = wrapTextLines(ctx, exhibit.text, width - 52, 2);
    drawLines(ctx, descLines, width / 2, 74, 27);
  }
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

function CameraRig({ targetZ, reducedMotion }: { targetZ: number; reducedMotion: boolean }) {
  const { camera } = useThree();
  const zRef = useRef(targetZ);

  useEffect(() => {
    if (reducedMotion) {
      camera.position.set(0, 2.35, targetZ + 9.2);
      camera.lookAt(0, 1.95, targetZ - 2.6);
      zRef.current = targetZ;
      return;
    }
    const state = { z: zRef.current };
    const tween = gsap.to(state, {
      z: targetZ,
      duration: 0.9,
      ease: 'power2.out',
      onUpdate: () => {
        zRef.current = state.z;
      },
    });
    return () => {
      tween.kill();
    };
  }, [camera, targetZ, reducedMotion]);

  useFrame(() => {
    camera.position.x = Math.sin(zRef.current * 0.08) * 0.28;
    camera.position.y = 2.35;
    camera.position.z = zRef.current + 9.2;
    camera.lookAt(0, 1.95, zRef.current - 2.6);
  });

  return null;
}

function ExhibitMesh({
  exhibit,
  room,
  position,
  accent,
  reducedMotion,
  onSelect,
}: {
  exhibit: ExhibitDto;
  room: RoomDto;
  position: [number, number, number];
  accent: string;
  reducedMotion: boolean;
  onSelect: (exhibit: ExhibitDto, room: RoomDto) => void;
}) {
  const [hovered, setHovered] = useState(false);
  const groupRef = useRef<Group>(null);

  const panelTexture = useMemo(() => createSlideTexture(exhibit, accent), [exhibit, accent]);

  const [imageTexture, setImageTexture] = useState<CanvasTexture | null>(null);
  useEffect(() => {
    if (exhibit.type !== 'image') {
      setImageTexture(null);
      return;
    }
    const url = resolveLocalAssetUrl(exhibit.assetId);
    if (!url) {
      setImageTexture(null);
      return;
    }
    let disposed = false;
    let tex: CanvasTexture | null = null;
    const img = new Image();
    img.crossOrigin = 'anonymous';
    img.onload = () => {
      if (disposed) return;
      tex = createCaptionedImageTexture(img, exhibit, accent);
      setImageTexture(tex);
    };
    img.onerror = () => {
      if (!disposed) setImageTexture(null);
    };
    img.src = url;
    return () => {
      disposed = true;
      tex?.dispose();
    };
  }, [exhibit, accent]);

  const plinthTexture = useMemo(() => createPlinthTexture(exhibit, accent), [exhibit, accent]);

  useEffect(() => {
    return () => {
      panelTexture.dispose();
      plinthTexture.dispose();
    };
  }, [panelTexture, plinthTexture]);

  useEffect(() => {
    document.body.style.cursor = hovered ? 'pointer' : 'auto';
    return () => {
      document.body.style.cursor = 'auto';
    };
  }, [hovered]);

  const handleClick = (e: { stopPropagation: () => void }) => {
    e.stopPropagation();
    onSelect(exhibit, room);
  };

  return (
    <group
      ref={groupRef}
      position={position}
      onClick={handleClick}
      onPointerOver={() => setHovered(true)}
      onPointerOut={() => setHovered(false)}
    >
      <mesh position={[0, 0.55, 0]}>
        <boxGeometry args={[1.95, 1.1, 1.12]} />
        <meshStandardMaterial color={hovered ? accent : '#343b46'} roughness={0.65} metalness={0.2} />
      </mesh>

      {exhibit.type === 'floating' ? (
        <group position={[0, 1.8, 0]}>
          <ArtifactPrefab assetId={exhibit.assetId} accent={accent} reducedMotion={reducedMotion} />
        </group>
      ) : (
        <group position={[0, 2.15, 0]}>
          <mesh>
            <boxGeometry args={[2.95, 1.88, 0.14]} />
            <meshStandardMaterial color={hovered ? accent : '#e9e2d5'} roughness={0.5} metalness={0.05} />
          </mesh>
          <mesh position={[0, 0, 0.08]}>
            <planeGeometry args={[2.76, 1.72]} />
            <meshBasicMaterial map={imageTexture ?? panelTexture} />
          </mesh>
        </group>
      )}

      <mesh position={[0, 0.68, 0.575]}>
        <planeGeometry args={[1.76, 0.48]} />
        <meshBasicMaterial map={plinthTexture} />
      </mesh>
    </group>
  );
}

function RoomGroup({
  room,
  zCenter,
  reducedMotion,
  onSelectExhibit,
}: {
  room: RoomDto;
  zCenter: number;
  reducedMotion: boolean;
  onSelectExhibit: (exhibit: ExhibitDto, room: RoomDto) => void;
}) {
  const palette = MOOD_PALETTE[room.mood] ?? MOOD_PALETTE.blueprint;

  const bannerTexture = useMemo(
    () =>
      createBannerTexture(
        `Salle ${room.orderIndex} · ${room.title}`,
        `${layoutLabelFr(room.layout)} · ${palette.label}`,
        palette.wall,
        palette.ink,
        palette.accent,
        1024,
        200
      ),
    [room.orderIndex, room.title, room.layout, palette.label, palette.wall, palette.ink, palette.accent]
  );

  useEffect(() => () => bannerTexture.dispose(), [bannerTexture]);

  const exhibitPositions = useMemo<[number, number, number][]>(() => {
    const count = room.exhibits.length;
    if (room.layout === 'circle') {
      return room.exhibits.map((_, i) => {
        const angle = (i / Math.max(count, 1)) * Math.PI * 1.15 - Math.PI * 0.575;
        return [Math.sin(angle) * 5.0, 0, -Math.cos(angle) * 2.1];
      });
    }
    if (room.layout === 'gallery') {
      return room.exhibits.map((_, i) => {
        const x = (i - (count - 1) / 2) * 3.55;
        const z = i % 2 === 0 ? -0.9 : 1.35;
        return [x, 0, z];
      });
    }
    return room.exhibits.map((_, i) => {
      const side = i % 2 === 0 ? -3.6 : 3.6;
      const z = 1.9 - Math.floor(i / 2) * 4.2;
      return [side, 0, z];
    });
  }, [room.exhibits, room.layout]);

  return (
    <group position={[0, 0, zCenter]}>
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0, 0]}>
        <planeGeometry args={[19, 19]} />
        <meshStandardMaterial color={palette.floor} roughness={0.85} metalness={0.05} />
      </mesh>

      {room.layout === 'circle' && (
        <>
          <mesh position={[0, 3.2, -1]}>
            <cylinderGeometry args={[7.8, 7.8, 6.4, 24, 1, true, Math.PI * 0.25, Math.PI * 1.5]} />
            <meshStandardMaterial color={palette.wall} side={2} roughness={0.85} />
          </mesh>
          {[-5.2, -2.6, 2.6, 5.2].map((x, idx) => (
            <mesh key={idx} position={[x, 3, -4.8]}>
              <cylinderGeometry args={[0.24, 0.28, 6, 12]} />
              <meshStandardMaterial color={palette.accent} roughness={0.45} metalness={0.35} />
            </mesh>
          ))}
        </>
      )}

      {room.layout === 'corridor' && (
        <>
          <mesh position={[-6.2, 3.0, 0]}>
            <boxGeometry args={[0.35, 6.0, 17]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[6.2, 3.0, 0]}>
            <boxGeometry args={[0.35, 6.0, 17]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          {[-6, 0, 6].map((az, idx) => (
            <mesh key={idx} position={[0, 5.4, az]}>
              <boxGeometry args={[12.4, 0.4, 0.4]} />
              <meshStandardMaterial color={palette.accent} roughness={0.5} metalness={0.25} />
            </mesh>
          ))}
        </>
      )}

      {room.layout === 'gallery' && (
        <>
          <mesh position={[0, 3.2, -5.2]}>
            <boxGeometry args={[16.5, 6.4, 0.4]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[-8.1, 2.8, 0]}>
            <boxGeometry args={[0.35, 5.6, 11]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[8.1, 2.8, 0]}>
            <boxGeometry args={[0.35, 5.6, 11]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          {[-3.4, 0, 3.4].map((bx, idx) => (
            <mesh key={idx} position={[bx, 6.1, -1]}>
              <boxGeometry args={[0.25, 0.25, 11]} />
              <meshStandardMaterial color={palette.accent} emissive={palette.accent} emissiveIntensity={0.25} />
            </mesh>
          ))}
        </>
      )}

      {/* Offline CanvasTexture banner (zero CDN/font requests) */}
      <mesh position={[0, 4.65, -4.4]}>
        <planeGeometry args={[8.8, 1.65]} />
        <meshBasicMaterial map={bannerTexture} />
      </mesh>

      <pointLight position={[0, 5.2, 0]} intensity={32} distance={20} color="#fff7ea" />

      {room.exhibits.map((ex, i) => (
        <ExhibitMesh
          key={ex.id}
          exhibit={ex}
          room={room}
          position={exhibitPositions[i] ?? [0, 0, 0]}
          accent={palette.accent}
          reducedMotion={reducedMotion}
          onSelect={onSelectExhibit}
        />
      ))}
    </group>
  );
}

export function MuseumScene3D({
  rooms,
  onSelectExhibit,
  activeRoomIndex,
  onActiveRoomChange,
}: MuseumScene3DProps) {
  const scrollTrackRef = useRef<HTMLDivElement>(null);
  const reducedMotion = useMemo(() => prefersReducedMotion(), []);
  const currentRoom = rooms[activeRoomIndex] ?? rooms[0];
  const palette = currentRoom ? MOOD_PALETTE[currentRoom.mood] ?? MOOD_PALETTE.blueprint : MOOD_PALETTE.blueprint;
  const targetZ = -activeRoomIndex * ROOM_SPACING;

  useEffect(() => {
    if (rooms.length <= 1 || !scrollTrackRef.current) return;

    let lenis: Lenis | null = null;
    let rafId = 0;

    if (!reducedMotion) {
      lenis = new Lenis({ smoothWheel: true, duration: 1.0 });
      lenis.on('scroll', ScrollTrigger.update);
      const raf = (time: number) => {
        lenis?.raf(time);
        rafId = requestAnimationFrame(raf);
      };
      rafId = requestAnimationFrame(raf);
    }

    const trigger = ScrollTrigger.create({
      trigger: scrollTrackRef.current,
      start: 'top top',
      end: 'bottom bottom',
      onUpdate: (self) => {
        const nextIdx = Math.min(rooms.length - 1, Math.max(0, Math.round(self.progress * (rooms.length - 1))));
        onActiveRoomChange(nextIdx);
      },
    });

    return () => {
      trigger.kill();
      cancelAnimationFrame(rafId);
      lenis?.destroy();
    };
  }, [rooms.length, reducedMotion, onActiveRoomChange]);

  useEffect(() => {
    const onKeyDown = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return;
      if (e.key === 'ArrowRight' || e.key === 'ArrowDown') {
        e.preventDefault();
        onActiveRoomChange(Math.min(rooms.length - 1, activeRoomIndex + 1));
      } else if (e.key === 'ArrowLeft' || e.key === 'ArrowUp') {
        e.preventDefault();
        onActiveRoomChange(Math.max(0, activeRoomIndex - 1));
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, [rooms.length, activeRoomIndex, onActiveRoomChange]);

  const jumpToRoom = (idx: number) => {
    onActiveRoomChange(idx);
    if (scrollTrackRef.current && rooms.length > 1) {
      const top = scrollTrackRef.current.offsetTop;
      const height = scrollTrackRef.current.offsetHeight - window.innerHeight;
      const ratio = idx / (rooms.length - 1);
      window.scrollTo({
        top: top + Math.max(0, height) * ratio,
        behavior: reducedMotion ? 'auto' : 'smooth',
      });
    }
  };

  if (!currentRoom) return null;

  return (
    <div
      ref={scrollTrackRef}
      style={{ height: `${Math.max(100, rooms.length * 85)}vh`, position: 'relative' }}
    >
      <div style={{ position: 'sticky', top: '76px' }}>
        <div className="scene-stage" data-testid="scene-3d">
          <Canvas
            dpr={[1, 1.5]}
            camera={{ position: [0, 2.35, 9.2], fov: 50, near: 0.1, far: 95 }}
            gl={{ antialias: true, powerPreference: 'default' }}
          >
            <color attach="background" args={[palette.bg]} />
            <fog attach="fog" args={[palette.fog, 14, 44]} />
            <ambientLight intensity={0.65} />
            <hemisphereLight args={['#ffffff', palette.floor, 0.55]} />
            <CameraRig targetZ={targetZ} reducedMotion={reducedMotion} />

            {rooms.map((room, idx) => (
              <RoomGroup
                key={room.id}
                room={room}
                zCenter={-idx * ROOM_SPACING}
                reducedMotion={reducedMotion}
                onSelectExhibit={onSelectExhibit}
              />
            ))}
          </Canvas>

          <div className="scene-hud-top">
            <span className="scene-hud-chip">
              Salle {currentRoom.orderIndex} / {rooms.length} · {layoutLabelFr(currentRoom.layout)} · {palette.label}
            </span>
            <span className="scene-hud-chip">
              Cliquez sur un objet pour ouvrir la fiche complète &amp; le guide IA
            </span>
          </div>

          <div className="scene-hud-bottom">
            <div className="room-overlay-card">
              <h2 style={{ fontSize: '1.15rem', marginBottom: '0.25rem' }}>{currentRoom.title}</h2>
              {currentRoom.narration && (
                <p style={{ fontSize: '0.86rem', color: 'var(--ink-muted)', margin: '0 0 0.65rem' }}>
                  {currentRoom.narration}
                </p>
              )}
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: '0.38rem' }}>
                {currentRoom.exhibits.map((ex) => (
                  <button
                    key={ex.id}
                    type="button"
                    className="btn btn-sm"
                    onClick={() => onSelectExhibit(ex, currentRoom)}
                  >
                    {ex.title}
                  </button>
                ))}
              </div>
            </div>

            <div className="room-rail" aria-label="Navigation entre les salles">
              {rooms.map((r, idx) => (
                <button
                  key={r.id}
                  type="button"
                  className={idx === activeRoomIndex ? 'active' : ''}
                  onClick={() => jumpToRoom(idx)}
                >
                  {r.orderIndex}. {r.title.slice(0, 18)}
                </button>
              ))}
            </div>
          </div>
        </div>

        <div className="scroll-spacer-note">
          <span>Défilez ou utilisez ← / → pour parcourir les salles.</span>
          <span>{reducedMotion ? 'Animations réduites actives' : 'Caméra GSAP + Lenis'}</span>
        </div>
      </div>
    </div>
  );
}
