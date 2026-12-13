import { fireEvent, render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import type { RaidEvent } from '../../raidReview';
import RaidTimelinePanel from './RaidTimelinePanel.svelte';

const events: RaidEvent[] = [
  { seconds: 5, player: 'Mage', className: 'Mage', category: 'potion', text: 'used Haste' },
  {
    seconds: 20,
    player: 'Mage',
    className: 'Mage',
    category: 'avoidable',
    text: 'hit by Fire (1,000)'
  },
  { seconds: 60, player: 'Priest', className: null, category: 'death', text: 'died' }
];

const items = () =>
  within(screen.getByRole('list', { name: 'Raid timeline' })).getAllByRole('listitem');

it('filters the raid timeline by category and player', async () => {
  render(RaidTimelinePanel, { props: { events } });
  expect(items().map((item) => item.textContent?.replace(/\s+/g, ' ').trim())).toEqual([
    '0:05 Mage used Haste',
    '0:20 Mage hit by Fire (1,000)',
    '1:00 Priest died'
  ]);
  expect(items()[1]).toHaveClass('avoidable');
  await fireEvent.click(screen.getByRole('checkbox', { name: 'Potions and runes (1)' }));
  expect(items()).toHaveLength(2);
  await fireEvent.change(screen.getByRole('combobox'), { target: { value: 'Priest' } });
  expect(items()).toHaveLength(1);
  await fireEvent.click(screen.getByRole('checkbox', { name: 'Deaths (1)' }));
  expect(screen.getByText('No events match these filters.')).toBeInTheDocument();
  await fireEvent.click(screen.getByRole('checkbox', { name: 'Deaths (1)' }));
  expect(items()).toHaveLength(1);
});
