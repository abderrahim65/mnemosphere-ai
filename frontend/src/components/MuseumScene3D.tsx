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

function createTextTexture(
  heading: string,
  subtitle: string,
  bgColor: string,
  fgColor: string,
  accentColor: string,
  width = 512,
  height = 300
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

    ctx.font = 'bold 30px Georgia, serif';
    wrapText(ctx, heading, width / 2, height * 0.42, width - 56, 36, 2);

    if (subtitle) {
      ctx.font = '20px sans-serif';
      ctx.globalAlpha = 0.85;
      wrapText(ctx, subtitle, width / 2, height * 0.72, width - 56, 26, 2);
      ctx.globalAlpha = 1;
    }
  }
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.needsUpdate = true;
  return texture;
}

function wrapText(
  ctx: CanvasRenderingContext2D,
  text: string,
  x: number,
  y: number,
  maxWidth: number,
  lineHeight: number,
  maxLines: number
) {
  const words = text.split(/\s+/);
  const lines: string[] = [];
  let line = '';
  for (const w of words) {
    const test = line ? `${line} ${w}` : w;
    if (ctx.measureText(test).width > maxWidth && line) {
      lines.push(line);
      line = w;
      if (lines.length === maxLines) break;
    } else {
      line = test;
    }
  }
  if (line && lines.length < maxLines) lines.push(line);
  const offsetY = y - ((lines.length - 1) * lineHeight) / 2;
  lines.forEach((l, i) => ctx.fillText(l, x, offsetY + i * lineHeight));
}

function CameraRig({ targetZ, reducedMotion }: { targetZ: number; reducedMotion: boolean }) {
  const { camera } = useThree();
  const zRef = useRef(targetZ);

  useEffect(() => {
    if (reducedMotion) {
      camera.position.set(0, 2.35, targetZ + 8.5);
      camera.lookAt(0, 1.9, targetZ - 3);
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
    camera.position.z = zRef.current + 8.5;
    camera.lookAt(0, 1.9, zRef.current - 3);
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

  const panelTexture = useMemo(() => {
    const snippet = exhibit.text.length > 52 ? `${exhibit.text.slice(0, 51)}…` : exhibit.text;
    return createTextTexture(
      exhibit.title,
      exhibit.type === 'timeline' ? snippet : exhibitTypeLabelFr(exhibit.type),
      exhibit.type === 'timeline' ? accent : '#1f2631',
      '#f8f4ec',
      '#f6f2ea'
    );
  }, [exhibit.title, exhibit.text, exhibit.type, accent]);

  // Load local SVG exhibit illustration onto a CanvasTexture for type === 'image' (100% offline local asset)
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
      const canvas = document.createElement('canvas');
      canvas.width = 640;
      canvas.height = 420;
      const ctx = canvas.getContext('2d');
      if (ctx) {
        ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
        tex = new CanvasTexture(canvas);
        tex.colorSpace = SRGBColorSpace;
        tex.needsUpdate = true;
        setImageTexture(tex);
      }
    };
    img.onerror = () => {
      if (!disposed) setImageTexture(null);
    };
    img.src = url;
    return () => {
      disposed = true;
      tex?.dispose();
    };
  }, [exhibit.type, exhibit.assetId]);

  const labelTexture = useMemo(
    () => createTextTexture(exhibit.title, '', '#2b313c', '#f6f2ea', accent, 512, 110),
    [exhibit.title, accent]
  );

  useEffect(() => {
    return () => {
      panelTexture.dispose();
      labelTexture.dispose();
    };
  }, [panelTexture, labelTexture]);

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
        <boxGeometry args={[1.55, 1.1, 1.1]} />
        <meshStandardMaterial color={hovered ? accent : '#343b46'} roughness={0.65} metalness={0.2} />
      </mesh>

      {exhibit.type === 'floating' ? (
        <group position={[0, 1.75, 0]}>
          <ArtifactPrefab assetId={exhibit.assetId} accent={accent} reducedMotion={reducedMotion} />
        </group>
      ) : (
        <group position={[0, 2.05, 0]}>
          <mesh>
            <boxGeometry args={[2.35, 1.48, 0.12]} />
            <meshStandardMaterial color={hovered ? accent : '#f5f0e6'} roughness={0.5} metalness={0.05} />
          </mesh>
          <mesh position={[0, 0, 0.075]}>
            <planeGeometry args={[2.16, 1.28]} />
            <meshBasicMaterial map={imageTexture ?? panelTexture} />
          </mesh>
        </group>
      )}

      <mesh position={[0, 0.8, 0.57]}>
        <planeGeometry args={[1.38, 0.3]} />
        <meshBasicMaterial map={labelTexture} />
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
      createTextTexture(
        `Salle ${room.orderIndex} · ${room.title}`,
        layoutLabelFr(room.layout),
        palette.wall,
        palette.ink,
        palette.accent,
        1024,
        200
      ),
    [room.orderIndex, room.title, room.layout, palette.wall, palette.ink, palette.accent]
  );

  useEffect(() => () => bannerTexture.dispose(), [bannerTexture]);

  const exhibitPositions = useMemo<[number, number, number][]>(() => {
    const count = room.exhibits.length;
    if (room.layout === 'circle') {
      return room.exhibits.map((_, i) => {
        const angle = (i / Math.max(count, 1)) * Math.PI * 1.15 - Math.PI * 0.575;
        return [Math.sin(angle) * 4.4, 0, -Math.cos(angle) * 2.2];
      });
    }
    if (room.layout === 'gallery') {
      return room.exhibits.map((_, i) => {
        const x = (i - (count - 1) / 2) * 3.15;
        const z = i % 2 === 0 ? -0.9 : 1.05;
        return [x, 0, z];
      });
    }
    return room.exhibits.map((_, i) => {
      const side = i % 2 === 0 ? -3.3 : 3.3;
      const z = 1.6 - Math.floor(i / 2) * 3.9;
      return [side, 0, z];
    });
  }, [room.exhibits, room.layout]);

  return (
    <group position={[0, 0, zCenter]}>
      <mesh rotation={[-Math.PI / 2, 0, 0]} position={[0, 0, 0]}>
        <planeGeometry args={[18, 19]} />
        <meshStandardMaterial color={palette.floor} roughness={0.85} metalness={0.05} />
      </mesh>

      {room.layout === 'circle' && (
        <>
          <mesh position={[0, 3.2, -1]}>
            <cylinderGeometry args={[7.4, 7.4, 6.4, 24, 1, true, Math.PI * 0.25, Math.PI * 1.5]} />
            <meshStandardMaterial color={palette.wall} side={2} roughness={0.85} />
          </mesh>
          {[-5, -2.5, 2.5, 5].map((x, idx) => (
            <mesh key={idx} position={[x, 3, -4.6]}>
              <cylinderGeometry args={[0.24, 0.28, 6, 12]} />
              <meshStandardMaterial color={palette.accent} roughness={0.45} metalness={0.35} />
            </mesh>
          ))}
        </>
      )}

      {room.layout === 'corridor' && (
        <>
          <mesh position={[-5.8, 3.0, 0]}>
            <boxGeometry args={[0.35, 6.0, 17]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[5.8, 3.0, 0]}>
            <boxGeometry args={[0.35, 6.0, 17]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          {[-6, 0, 6].map((az, idx) => (
            <mesh key={idx} position={[0, 5.4, az]}>
              <boxGeometry args={[11.6, 0.4, 0.4]} />
              <meshStandardMaterial color={palette.accent} roughness={0.5} metalness={0.25} />
            </mesh>
          ))}
        </>
      )}

      {room.layout === 'gallery' && (
        <>
          <mesh position={[0, 3.2, -5.2]}>
            <boxGeometry args={[15.5, 6.4, 0.4]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[-7.6, 2.8, 0]}>
            <boxGeometry args={[0.35, 5.6, 11]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          <mesh position={[7.6, 2.8, 0]}>
            <boxGeometry args={[0.35, 5.6, 11]} />
            <meshStandardMaterial color={palette.wall} roughness={0.85} />
          </mesh>
          {[-3.2, 0, 3.2].map((bx, idx) => (
            <mesh key={idx} position={[bx, 6.1, -1]}>
              <boxGeometry args={[0.25, 0.25, 11]} />
              <meshStandardMaterial color={palette.accent} emissive={palette.accent} emissiveIntensity={0.25} />
            </mesh>
          ))}
        </>
      )}

      {/* Offline CanvasTexture banner (zero CDN/font requests) */}
      <mesh position={[0, 4.45, -4.4]}>
        <planeGeometry args={[8.4, 1.6]} />
        <meshBasicMaterial map={bannerTexture} />
      </mesh>

      <pointLight position={[0, 5.2, 0]} intensity={32} distance={19} color="#fff7ea" />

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
            camera={{ position: [0, 2.35, 8.5], fov: 50, near: 0.1, far: 95 }}
            gl={{ antialias: true, powerPreference: 'default' }}
          >
            <color attach="background" args={[palette.bg]} />
            <fog attach="fog" args={[palette.fog, 12, 42]} />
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
              Cliquez sur un objet pour ouvrir le guide IA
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
