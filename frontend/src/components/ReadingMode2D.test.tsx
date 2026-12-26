import { fireEvent, render, screen } from '@testing-library/react';
import { describe, expect, it, vi } from 'vitest';
import { ReadingMode2D } from './ReadingMode2D';
import { DisclaimerBanner } from './DisclaimerBanner';
import type { RoomDto } from '../types/api';

const sampleRooms: RoomDto[] = [
  {
    id: 'r1',
    orderIndex: 1,
    title: 'Les pionniers d’ARPANET',
    mood: 'blueprint',
    layout: 'corridor',
    narration: 'Introduction aux premiers réseaux commutés par paquets.',
    exhibits: [
      { id: 'e1', orderIndex: 1, type: 'timeline', title: 'ARPANET', text: '1969 : premiers nœuds connectés.', assetId: null },
      { id: 'e2', orderIndex: 2, type: 'image', title: 'Topologie', text: 'Schéma local.', assetId: 'network-nodes' },
    ],
  },
];

describe('ReadingMode2D & DisclaimerBanner', () => {
  it('renders permanent AI disclaimer', () => {
    render(<DisclaimerBanner />);
    expect(screen.getByTestId('ai-disclaimer')).toHaveTextContent(/Contenu généré par IA/i);
  });

  it('renders WebGL fallback notice and all exhibits in 2D mode (F10 / R08)', () => {
    const onSelect = vi.fn();
    render(<ReadingMode2D rooms={sampleRooms} webglUnavailable onSelectExhibit={onSelect} />);

    expect(screen.getByText(/WebGL n'est pas disponible/i)).toBeInTheDocument();
    expect(screen.getByText('ARPANET')).toBeInTheDocument();
    expect(screen.getByRole('img', { name: /Topologie/i })).toHaveAttribute('src', '/assets/exhibits/network-nodes.svg');

    fireEvent.click(screen.getAllByRole('button', { name: /Détails & guide IA/i })[0]);
    expect(onSelect).toHaveBeenCalledTimes(1);
  });
});
