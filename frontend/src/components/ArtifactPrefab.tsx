import { useRef } from 'react';
import { useFrame } from '@react-three/fiber';
import type { Group } from 'three';

interface ArtifactPrefabProps {
  assetId: string | null;
  accent: string;
  reducedMotion: boolean;
}

export function ArtifactPrefab({ assetId, accent, reducedMotion }: ArtifactPrefabProps) {
  const ref = useRef<Group>(null);

  useFrame((_, delta) => {
    if (reducedMotion || !ref.current) return;
    ref.current.rotation.y += delta * 0.45;
  });

  const renderShape = () => {
    switch (assetId) {
      case 'network-nodes':
        return (
          <>
            <mesh position={[0, 0, 0]}>
              <octahedronGeometry args={[0.35, 0]} />
              <meshStandardMaterial color={accent} roughness={0.35} metalness={0.5} />
            </mesh>
            {[
              [0.55, 0.28, 0],
              [-0.55, -0.18, 0.2],
              [0.1, 0.55, -0.25],
              [0.2, -0.45, -0.3],
            ].map((pos, i) => (
              <mesh key={i} position={pos as [number, number, number]}>
                <sphereGeometry args={[0.14, 16, 16]} />
                <meshStandardMaterial color="#f6f2ea" roughness={0.3} metalness={0.2} />
              </mesh>
            ))}
          </>
        );
      case 'clockwork-astrolabe':
        return (
          <>
            <mesh rotation={[0, 0, 0]}>
              <torusGeometry args={[0.56, 0.045, 12, 40]} />
              <meshStandardMaterial color="#d9a14a" roughness={0.3} metalness={0.75} />
            </mesh>
            <mesh rotation={[Math.PI / 2, 0, 0]}>
              <torusGeometry args={[0.42, 0.035, 12, 36]} />
              <meshStandardMaterial color="#f3dfb8" roughness={0.35} metalness={0.65} />
            </mesh>
            <mesh rotation={[0, 0, Math.PI / 4]}>
              <cylinderGeometry args={[0.03, 0.03, 1.05, 8]} />
              <meshStandardMaterial color={accent} roughness={0.3} metalness={0.6} />
            </mesh>
            <mesh>
              <octahedronGeometry args={[0.16, 0]} />
              <meshStandardMaterial color="#f6f2ea" roughness={0.25} metalness={0.4} />
            </mesh>
          </>
        );
      case 'printing-press':
        return (
          <>
            <mesh position={[-0.22, -0.12, 0]}>
              <boxGeometry args={[0.34, 0.55, 0.34]} />
              <meshStandardMaterial color="#4a3728" roughness={0.6} metalness={0.2} />
            </mesh>
            <mesh position={[0.22, 0.08, 0]}>
              <boxGeometry args={[0.34, 0.72, 0.34]} />
              <meshStandardMaterial color={accent} roughness={0.35} metalness={0.5} />
            </mesh>
          </>
        );
      case 'botanical-plate':
        return (
          <>
            <mesh position={[0, -0.22, 0]}>
              <cylinderGeometry args={[0.04, 0.06, 0.75, 8]} />
              <meshStandardMaterial color="#2f5a44" roughness={0.7} />
            </mesh>
            {[
              [-0.24, 0.02, 0, 0.65],
              [0.24, 0.14, 0.05, -0.65],
              [0, 0.34, 0, 0],
            ].map(([x, y, z, rotZ], i) => (
              <mesh key={i} position={[x, y, z]} rotation={[0.15, i * 0.4, rotZ]}>
                <coneGeometry args={[0.16, 0.42, 4]} />
                <meshStandardMaterial color={i === 2 ? accent : '#4d7f63'} roughness={0.45} metalness={0.1} />
              </mesh>
            ))}
          </>
        );
      case 'marble-arch':
        return (
          <mesh rotation={[0, 0, 0]}>
            <torusGeometry args={[0.48, 0.14, 16, 32, Math.PI]} />
            <meshStandardMaterial color="#e4dccb" roughness={0.55} metalness={0.1} />
          </mesh>
        );
      case 'circuit-matrix':
        return (
          <>
            <mesh>
              <boxGeometry args={[0.68, 0.68, 0.68]} />
              <meshStandardMaterial color="#232c3a" roughness={0.45} metalness={0.6} wireframe />
            </mesh>
            <mesh>
              <boxGeometry args={[0.36, 0.36, 0.36]} />
              <meshStandardMaterial color={accent} roughness={0.3} metalness={0.7} />
            </mesh>
          </>
        );
      case 'stellar-atlas':
        return (
          <>
            <mesh>
              <icosahedronGeometry args={[0.38, 1]} />
              <meshStandardMaterial color={accent} roughness={0.35} metalness={0.45} wireframe />
            </mesh>
            {[
              [0.48, 0.25, 0.15],
              [-0.45, 0.3, -0.2],
              [0.12, -0.46, 0.25],
              [-0.35, -0.25, 0.38],
              [0.25, 0.44, -0.35],
            ].map((pos, i) => (
              <mesh key={i} position={pos as [number, number, number]}>
                <octahedronGeometry args={[0.09, 0]} />
                <meshStandardMaterial color="#f6efe2" roughness={0.25} metalness={0.3} />
              </mesh>
            ))}
          </>
        );
      case 'acoustic-wave':
        return (
          <mesh>
            <torusKnotGeometry args={[0.34, 0.09, 64, 10]} />
            <meshStandardMaterial color={accent} roughness={0.3} metalness={0.55} />
          </mesh>
        );
      case 'geometric-monolith':
        return (
          <>
            <mesh position={[0, 0.08, 0]}>
              <boxGeometry args={[0.42, 0.96, 0.2]} />
              <meshStandardMaterial color="#232830" roughness={0.38} metalness={0.45} />
            </mesh>
            <mesh position={[0, 0.18, 0.11]}>
              <boxGeometry args={[0.26, 0.05, 0.04]} />
              <meshStandardMaterial color={accent} roughness={0.3} metalness={0.7} />
            </mesh>
          </>
        );
      case 'prism-crystal':
        return (
          <mesh rotation={[0, Math.PI / 6, 0]}>
            <cylinderGeometry args={[0.02, 0.58, 0.92, 3]} />
            <meshStandardMaterial color={accent} roughness={0.18} metalness={0.25} transparent opacity={0.9} />
          </mesh>
        );
      case 'orbital-sphere':
        return (
          <>
            <mesh>
              <sphereGeometry args={[0.3, 24, 24]} />
              <meshStandardMaterial color={accent} roughness={0.35} metalness={0.6} />
            </mesh>
            <mesh rotation={[Math.PI / 3, 0, 0]}>
              <torusGeometry args={[0.58, 0.035, 12, 48]} />
              <meshStandardMaterial color="#8fb8ee" roughness={0.3} metalness={0.6} />
            </mesh>
            <mesh position={[0.58, 0, 0]}>
              <sphereGeometry args={[0.08, 12, 12]} />
              <meshStandardMaterial color="#f6efe2" roughness={0.25} metalness={0.2} />
            </mesh>
          </>
        );
      case 'archival-scroll':
        return (
          <mesh rotation={[0, 0, Math.PI / 2]}>
            <cylinderGeometry args={[0.2, 0.2, 0.9, 20]} />
            <meshStandardMaterial color="#e5d5b7" roughness={0.75} metalness={0.05} />
          </mesh>
        );
      default:
        return (
          <mesh>
            <dodecahedronGeometry args={[0.48, 0]} />
            <meshStandardMaterial color={accent} roughness={0.32} metalness={0.5} />
          </mesh>
        );
    }
  };

  return (
    <group ref={ref} position={[0, 0.35, 0]}>
      {renderShape()}
    </group>
  );
}
