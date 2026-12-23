import type { MoodType } from '../types/api';

export const AI_DISCLAIMER = 'Contenu généré par IA, à vérifier auprès de sources fiables.';

export const ALLOWED_LOCAL_ASSETS = new Set([
  'network-nodes',
  'clockwork-astrolabe',
  'printing-press',
  'botanical-plate',
  'marble-arch',
  'circuit-matrix',
  'stellar-atlas',
  'acoustic-wave',
  'geometric-monolith',
  'prism-crystal',
  'orbital-sphere',
  'archival-scroll',
]);

export function resolveLocalAssetUrl(assetRef: string | null | undefined): string | null {
  if (!assetRef || !ALLOWED_LOCAL_ASSETS.has(assetRef)) return null;
  return `/assets/exhibits/${assetRef}.svg`;
}

export function isWebGLAvailable(): boolean {
  if (typeof window === 'undefined' || typeof document === 'undefined') return false;
  try {
    const canvas = document.createElement('canvas');
    const gl = canvas.getContext('webgl2') || canvas.getContext('webgl') || canvas.getContext('experimental-webgl');
    return Boolean(gl);
  } catch {
    return false;
  }
}

export function prefersReducedMotion(): boolean {
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return false;
  return window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}

export function validateTopicInput(topic: string, roomCount: number): string | null {
  const trimmed = topic.trim();
  if (trimmed.length < 3) return 'Le sujet doit contenir au moins 3 caractères.';
  if (trimmed.length > 200) return 'Le sujet ne peut pas dépasser 200 caractères.';
  if (!Number.isInteger(roomCount) || roomCount < 3 || roomCount > 6) {
    return 'Choisissez entre 3 et 6 salles.';
  }
  return null;
}

export function statusLabelFr(status: string): string {
  switch (status) {
    case 'Queued': return 'En file';
    case 'Generating': return 'Génération…';
    case 'Completed': return 'Prêt';
    case 'Partial': return 'Partiel';
    case 'Failed': return 'Échec';
    case 'WaitingQuota': return 'Quota atteint (429)';
    default: return status;
  }
}

export function layoutLabelFr(layout: string): string {
  switch (layout) {
    case 'corridor': return 'Galerie couloir';
    case 'circle': return 'Cercle';
    case 'gallery': return 'Salle ouverte';
    default: return layout;
  }
}

export function exhibitTypeLabelFr(type: string): string {
  switch (type) {
    case 'text': return 'Panneau texte';
    case 'image': return 'Image';
    case 'timeline': return 'Chronologie';
    case 'floating': return 'Objet flottant';
    default: return type;
  }
}

export const MOOD_PALETTE: Record<MoodType, {
  label: string;
  bg: string;
  wall: string;
  floor: string;
  accent: string;
  ink: string;
  fog: string;
}> = {
  blueprint: { label: 'Plan bleu', bg: '#0f2340', wall: '#183761', floor: '#0d1d34', accent: '#79b3ff', ink: '#eff5fc', fog: '#102542' },
  warm: { label: 'Chaleureux', bg: '#efe4d4', wall: '#dfd0bc', floor: '#cbb79c', accent: '#9b522c', ink: '#2c221b', fog: '#e6d8c5' },
  night: { label: 'Nocturne', bg: '#15181e', wall: '#202630', floor: '#101318', accent: '#d6a456', ink: '#f2ece0', fog: '#171b22' },
};
