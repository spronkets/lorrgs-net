import { render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import type { PlayerReview } from '../../raidReview';
import RaidPlayersPanel from './RaidPlayersPanel.svelte';

const review = (overrides: Partial<PlayerReview>): PlayerReview => ({
  player: 'Player',
  className: 'Mage',
  tank: false,
  deaths: [],
  avoidableHits: 0,
  avoidableDamage: 0,
  soaks: 0,
  potions: 0,
  healthstones: 0,
  checks: [],
  preparation: null,
  mechanics: 100,
  score: 100,
  ...overrides
});

it('shows a card per player with scores and gaps', () => {
  render(RaidPlayersPanel, {
    reviews: [
      review({
        player: 'Careless',
        className: 'Death Knight',
        deaths: [{ seconds: 75, player: 'Careless', className: null, killingAbility: null }],
        avoidableHits: 3,
        avoidableDamage: 4500,
        potions: 1,
        checks: [
          { label: 'Enchants', ok: true },
          { label: 'No food buff', ok: false }
        ],
        preparation: 50,
        mechanics: 55,
        score: 53
      }),
      review({ player: 'Tank', tank: true, soaks: 2 })
    ]
  });
  const careless = screen.getByRole('listitem', { name: 'Careless' });
  expect(within(careless).getByTitle('Score')).toHaveTextContent('53');
  expect(within(careless).getByTitle('Score')).toHaveClass('poor');
  expect(careless).toHaveTextContent('Deaths 1:15');
  expect(careless).toHaveTextContent('Avoidable hits 3 (4,500)');
  expect(within(careless).getByText('No food buff')).toHaveClass('gap');
  expect(within(careless).getByText('Careless')).toHaveClass('class-name', 'death-knight');
  const tank = screen.getByRole('listitem', { name: 'Tank' });
  expect(tank).toHaveTextContent('Tank');
  expect(tank).toHaveTextContent('Soaks 2');
  expect(tank).toHaveTextContent('Preparation –');
  expect(within(tank).getByTitle('Score')).toHaveClass('good');
  expect(within(tank).queryByRole('list', { name: 'Preparation checks' })).not.toBeInTheDocument();
});

it('grades middling scores as fair and explains an empty fight', () => {
  const { unmount } = render(RaidPlayersPanel, { reviews: [review({ score: 70, mechanics: 70 })] });
  expect(screen.getByTitle('Score')).toHaveClass('fair');
  unmount();
  render(RaidPlayersPanel, { reviews: [] });
  expect(screen.getByText('No players to review in this fight.')).toBeInTheDocument();
});
