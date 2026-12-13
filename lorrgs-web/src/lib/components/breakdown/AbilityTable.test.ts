import { render, screen, within } from '@testing-library/svelte';
import { expect, it } from 'vitest';
import AbilityTable from './AbilityTable.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';

const cells = (name: string) =>
  within(screen.getByRole('rowheader', { name }).closest('tr')!)
    .getAllByRole('cell')
    .map((cell) => cell.textContent?.trim());

it('lists every ability with casts, gaps, share, crits and averages, linking to Wowhead', () => {
  render(AbilityTable, {
    abilities: breakdownFixture().abilities,
    edition: 'forever',
    healer: false
  });

  expect(screen.getByRole('columnheader', { name: 'Damage' })).toBeInTheDocument();
  expect(cells('Auto Shot')).toEqual([
    '20',
    '10.0',
    '1.5 s',
    '30.0k',
    '60.0%',
    '20',
    '22.3%',
    '1,500'
  ]);
  expect(cells('Aimed Shot')).toEqual(['5', '2.5', '–', '20.0k', '40.0%', '5', '–', '–']);
  expect(cells('Volley')).toEqual(['–', '–', '–', '–', '0.0%', '–', '–', '–']);
  expect(screen.getByRole('link', { name: 'Auto Shot' })).toHaveAttribute(
    'href',
    'https://www.wowhead.com/forever/spell=75'
  );
  expect(
    screen.getByRole('rowheader', { name: 'Auto Shot' }).closest('tr')!.querySelector('.bar')
  ).toHaveStyle({
    width: '100%'
  });
});

it('says healing for healers and copes with an empty list', () => {
  render(AbilityTable, { abilities: [], edition: 'retail', healer: true });
  expect(screen.getByRole('columnheader', { name: 'Healing' })).toBeInTheDocument();
  expect(screen.queryAllByRole('rowheader')).toHaveLength(0);
});
