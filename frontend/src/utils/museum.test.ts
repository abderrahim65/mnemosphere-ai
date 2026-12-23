import { describe, expect, it } from 'vitest';
import {
  exhibitTypeLabelFr,
  layoutLabelFr,
  MOOD_PALETTE,
  resolveLocalAssetUrl,
  statusLabelFr,
  validateTopicInput,
} from './museum';

describe('museum utils', () => {
  it('validates topic length and room count (F02)', () => {
    expect(validateTopicInput('ab', 4)).toBeTruthy();
    expect(validateTopicInput('a'.repeat(201), 4)).toBeTruthy();
    expect(validateTopicInput('Histoire d’Internet', 2)).toBeTruthy();
    expect(validateTopicInput('Histoire d’Internet', 7)).toBeTruthy();
    expect(validateTopicInput('Histoire d’Internet', 4)).toBeNull();
  });

  it('resolves only allowlisted local assets', () => {
    expect(resolveLocalAssetUrl('network-nodes')).toBe('/assets/exhibits/network-nodes.svg');
    expect(resolveLocalAssetUrl('https://evil.example/a.png')).toBeNull();
    expect(resolveLocalAssetUrl('../secret')).toBeNull();
    expect(resolveLocalAssetUrl(null)).toBeNull();
  });

  it('maps moods, layouts, exhibit types, and statuses in French', () => {
    expect(Object.keys(MOOD_PALETTE)).toEqual(['blueprint', 'warm', 'night']);
    expect(layoutLabelFr('corridor')).toBe('Galerie couloir');
    expect(layoutLabelFr('circle')).toBe('Cercle');
    expect(layoutLabelFr('gallery')).toBe('Salle ouverte');
    expect(exhibitTypeLabelFr('floating')).toBe('Objet flottant');
    expect(statusLabelFr('WaitingQuota')).toContain('429');
  });
});
