import { render, screen } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import type { RaidAuditRow } from '../../models/PlayerBreakdown';
import RaidAuditPanel from './RaidAuditPanel.svelte';

const row = (overrides: Partial<RaidAuditRow>): RaidAuditRow => ({
  sourceId: 1,
  name: 'Player',
  className: 'Paladin',
  averageItemLevel: 112.5,
  missingEnchantSlots: [],
  missingWeaponEnhancements: [],
  flasks: ['Flask of Supreme Power'],
  elixirs: [],
  food: ['Well Fed'],
  scrolls: [],
  runes: [],
  raidBuffs: 3,
  ...overrides
});

const line = (name: string) => screen.getByRole('rowheader', { name }).closest('tr')!;

it('marks each player’s gaps in preparation', () => {
  render(RaidAuditPanel, {
    edition: 'anniversary',
    rows: [
      row({ sourceId: 1, name: 'Ready', scrolls: ['Scroll of Agility'], runes: ['Demonic Rune'] }),
      row({
        sourceId: 2,
        name: 'Unready',
        className: 'Death Knight',
        missingEnchantSlots: ['Chest'],
        missingWeaponEnhancements: ['Main hand'],
        flasks: [],
        food: []
      }),
      row({
        sourceId: 3,
        name: 'Elixirs',
        className: null,
        flasks: [],
        elixirs: ['Greater Armor'],
        missingWeaponEnhancements: null
      })
    ]
  });
  expect(line('Ready')).toHaveTextContent('112.5');
  expect(line('Ready')).toHaveTextContent('Scroll of Agility');
  expect(line('Ready').querySelectorAll('.gap')).toHaveLength(0);
  expect(line('Unready').querySelectorAll('.gap')).toHaveLength(4);
  expect(line('Unready')).toHaveTextContent('Missing: Main hand');
  expect(screen.getByRole('rowheader', { name: 'Unready' })).toHaveClass(
    'class-name',
    'death-knight'
  );
  expect(line('Elixirs')).toHaveTextContent('Greater Armor');
  expect(screen.getByRole('columnheader', { name: 'Oil or stone' })).toBeInTheDocument();
});

it('leaves out the oil column where it isn’t checked, and explains an empty audit', () => {
  const { unmount } = render(RaidAuditPanel, {
    edition: 'anniversary',
    rows: [row({ missingWeaponEnhancements: null })]
  });
  expect(screen.queryByRole('columnheader', { name: 'Oil or stone' })).not.toBeInTheDocument();
  unmount();
  render(RaidAuditPanel, { edition: 'anniversary', rows: [] });
  expect(screen.getByText('This log has no pull information for the raid.')).toBeInTheDocument();
});

it('shows gems where sockets are checked, and scrolls only in editions that have them', () => {
  const { unmount } = render(RaidAuditPanel, {
    edition: 'retail',
    rows: [
      row({ name: 'Socketed', sourceId: 1, gems: 3, emptySocketSlots: ['Head', 'Ring 1'] }),
      row({ name: 'Full', sourceId: 2, gems: 2, emptySocketSlots: [] }),
      row({ name: 'Unknown', sourceId: 3, emptySocketSlots: null })
    ]
  });
  const gems = (name: string) => line(name).querySelectorAll('td')[3]!;
  expect(screen.getByRole('columnheader', { name: 'Gems' })).toBeInTheDocument();
  expect(gems('Socketed')).toHaveTextContent('3 · empty: Head, Ring 1');
  expect(gems('Socketed')).toHaveClass('gap');
  expect(gems('Full')).toHaveTextContent('2');
  expect(gems('Unknown')).toHaveTextContent('0');
  expect(screen.queryByRole('columnheader', { name: 'Scrolls' })).not.toBeInTheDocument();
  unmount();
  render(RaidAuditPanel, {
    edition: 'retail',
    rows: [row({ runes: ['Augment Rune'], emptySocketSlots: null })]
  });
  expect(screen.getByRole('columnheader', { name: 'Runes' })).toBeInTheDocument();
  expect(screen.queryByRole('columnheader', { name: 'Gems' })).not.toBeInTheDocument();
});
