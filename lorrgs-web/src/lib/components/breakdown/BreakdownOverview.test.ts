import { render, screen } from '@testing-library/svelte';
import { beforeEach, expect, it, vi } from 'vitest';
import BreakdownOverview from './BreakdownOverview.svelte';
import { breakdownFixture } from '../../testing/breakdownFixture';
import { FakeChart } from '../../testing/chartMock';

vi.mock('chart.js', async () => (await import('../../testing/chartMock')).chartModuleMock);

beforeEach(() => {
  FakeChart.created = [];
});

const tile = (label: string) => screen.getByText(label).previousElementSibling?.textContent;

it('shows the headline figures, things to check and DPS with cooldowns and consumables marked', () => {
  render(BreakdownOverview, {
    breakdown: breakdownFixture(),
    duration: 10,
    parsePercentile: 95,
    healer: false
  });

  expect(tile('Damage')).toBe('5,000');
  expect(tile('DPS')).toBe('500');
  expect(tile('Parse')).toBe('95');
  expect(tile('Casts per minute')).toBe('15.0');
  expect(tile('Active time (estimate)')).toBe('59%');
  expect(tile('Item level')).toBe('61.2');
  expect(screen.getByText('Missing enchant: Shoulder')).toHaveClass('check-warn');
  expect(screen.getByText('Ended the fight with 10% mana')).toHaveClass('check-info');
  expect(
    screen.getByRole('img', { name: 'DPS in five-second slices across the fight' })
  ).toBeInTheDocument();
  expect(screen.getByText(/Shaded: Rapid Fire/)).toBeInTheDocument();
  expect(screen.getByText(/Dashed: Restore Mana at 1:00/)).toBeInTheDocument();

  const { data, plugins } = FakeChart.created[0].config;
  expect(data.datasets[0].data).toEqual([
    { x: 0, y: 400 },
    { x: 5, y: 600 }
  ]);
  expect(plugins).toHaveLength(1);
});

it('uses healing wording and leaves out what the log does not have', () => {
  render(BreakdownOverview, {
    breakdown: breakdownFixture({
      character: null,
      buffs: [],
      cooldowns: [],
      resources: [],
      activity: { casts: 30, castsPerMinute: 15, activeTimePercent: 95, downtimeSeconds: 3 },
      consumables: {
        prepull: [],
        inFight: [],
        weaponEnhancements: [],
        missing: [],
        potionsUsed: 0,
        potionsPossible: null
      }
    }),
    duration: 0,
    parsePercentile: null,
    healer: true
  });

  expect(tile('Healing')).toBe('5,000');
  expect(tile('HPS')).toBe('5,000');
  expect(screen.queryByText('Parse')).not.toBeInTheDocument();
  expect(screen.queryByText('Item level')).not.toBeInTheDocument();
  expect(screen.queryByText('Worth a look')).not.toBeInTheDocument();
  expect(screen.queryByText(/Shaded/)).not.toBeInTheDocument();
  expect(screen.queryByText(/Dashed/)).not.toBeInTheDocument();
});
