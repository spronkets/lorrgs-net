import { render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import CooldownPanel from './CooldownPanel.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

it('shows each cooldown with its uses, possible uses, shortest gap and when it was used', () => {
  const { container } = render(CooldownPanel, {
    cooldowns: breakdownFixture().cooldowns,
    duration: 120
  });

  expect(screen.getByText('Rapid Fire').nextElementSibling).toHaveTextContent(
    'Cooldown · 2 uses of 3 possible · 5:00 cooldown · shortest gap 1:10'
  );
  expect(screen.getByText('Restore Mana').nextElementSibling).toHaveTextContent(
    'Consumable · 1 use'
  );
  expect(screen.getByText('0:05, 1:15')).toBeInTheDocument();
  expect(screen.getByTitle('Rapid Fire at 1:15')).toHaveStyle({ left: '62.5%' });
  expect(container.querySelector('.track-consumable')).toBeInTheDocument();
  expect(screen.getByText(/spells it doesn't\s+define show only when/)).toBeInTheDocument();
});

it('lists the mechanics that hit near each use of a movement ability', () => {
  const [rapidFire] = breakdownFixture().cooldowns;
  const { container } = render(CooldownPanel, {
    cooldowns: [
      {
        ...rapidFire,
        ability: 'Aspect of the Cheetah',
        category: 'Movement',
        cooldownSeconds: null,
        possibleUses: null,
        nearbyMechanics: [
          { useSeconds: 5, ability: 'Tail Sweep', seconds: 2 },
          { useSeconds: 5, ability: 'Deep Breath', seconds: 9 }
        ]
      }
    ],
    duration: 120
  });

  expect(screen.getByText('Aspect of the Cheetah').nextElementSibling).toHaveTextContent(
    'Movement · 2 uses · shortest gap 1:10'
  );
  expect(screen.getByText('0:05 (Tail Sweep 0:02, Deep Breath 0:09), 1:15')).toBeInTheDocument();
  expect(container.querySelector('.track-movement')).toBeInTheDocument();
});

it('says when nothing was used', () => {
  render(CooldownPanel, { cooldowns: [], duration: 120 });
  expect(screen.getByText('No cooldowns or consumables were used.')).toBeInTheDocument();
});
