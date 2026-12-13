import { render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import ConsumablesPanel from './ConsumablesPanel.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

it('shows what was missing, what was up at the pull and what was used during the fight', () => {
  render(ConsumablesPanel, { consumables: breakdownFixture().consumables, hasCharacter: true });

  expect(
    within(screen.getByRole('list', { name: 'Missing consumables' })).getByText(
      'No food buff at the pull'
    )
  ).toBeInTheDocument();
  const pull = screen.getByRole('region', { name: 'At the pull' });
  expect(within(pull).getByText('Elixir of the Mongoose').nextElementSibling).toHaveTextContent(
    'Elixir'
  );
  const enhancement = within(pull).getByText('Weapon enhancement on main hand');
  expect(enhancement.nextElementSibling).toHaveTextContent('Brilliant Mana Oil');
  expect(enhancement.previousElementSibling).toHaveAttribute(
    'src',
    expect.stringContaining('inv_potion_100')
  );
  const fight = screen.getByRole('region', { name: 'During the fight' });
  expect(within(fight).getByText('Major Mana Potion ×1').nextElementSibling).toHaveTextContent(
    'Potion · Restore Mana · 1:00'
  );
});

it('shows icons where the log has them', () => {
  const { container } = render(ConsumablesPanel, {
    consumables: {
      prepull: [{ ability: 'Well Fed', spellId: 1, icon: null, category: 'Food', useSeconds: [] }],
      inFight: [
        {
          ability: 'Dark Rune',
          spellId: 2,
          icon: 'inv_misc_rune_04.jpg',
          category: 'Rune',
          useSeconds: [30]
        }
      ],
      weaponEnhancements: [{ slotName: 'Main hand', enchantId: 2625 }],
      missing: [],
      potionsUsed: 1,
      potionsPossible: 2
    },
    hasCharacter: true
  });
  expect(container.querySelectorAll('img')).toHaveLength(1);
  expect(screen.getByText('Enchant 2625')).toBeInTheDocument();
  expect(screen.getByText('Rune · 0:30')).toBeInTheDocument();
  expect(screen.getByText(/Potions: 1 of 2 possible/)).toBeInTheDocument();
  expect(screen.getByText('Dark Rune ×1').previousElementSibling).toHaveAttribute(
    'src',
    expect.stringContaining('inv_misc_rune_04')
  );
});

it('explains empty sections, with or without pull information', async () => {
  const empty = {
    prepull: [],
    inFight: [],
    weaponEnhancements: [],
    missing: [],
    potionsUsed: 0,
    potionsPossible: null
  };
  const { rerender } = render(ConsumablesPanel, { consumables: empty, hasCharacter: true });
  expect(screen.getByText('None found.')).toBeInTheDocument();
  expect(screen.getByText('None used.')).toBeInTheDocument();
  expect(screen.queryByText(/Potions:/)).not.toBeInTheDocument();
  expect(screen.queryByRole('list', { name: 'Missing consumables' })).not.toBeInTheDocument();

  await rerender({ consumables: empty, hasCharacter: false });
  expect(screen.getByText('This log has no pull information for the player.')).toBeInTheDocument();
});
